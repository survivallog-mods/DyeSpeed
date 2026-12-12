# 染料桶加速 DyeSpeed — 设计文档

> 版本：2026-12-12 v1（初稿）→ 2026-12-12 v1.1（作者裁定不做 0% 立即完成，下限定为 1%；mod 收缩为单个钩子）→ v1.2（时间流速由推断改为代码核实；记录「不做分钟级」）
> 取证基线：gamekb `2026-12-05_27111138`（GameAssembly.dll buildid 27111138）。RVA 均来自该基线的 il2cpp dump + capstone 反汇编；表数据来自同一快照的 `tables/`；mod 编译面对的程序集（本机 `BepInEx\interop\HotUpdate.dll`）用 Mono.Cecil 核对过类型可见性和方法签名。
> 状态：**设计已批准**（作者 2026-12-12：「行吧，就这样吧，出实施计划」）。此前经过两轮裁定：不做 0% 立即完成、下限 1%；不做分钟级。
> 实机：2026-12-12 作者按 §7 测试通过。日志能佐证第 1、3、4、5、8 条，其余以作者报告为准，记录见 `SurvivalLog.DyeSpeed\VERIFY.md`。
> 复核：v1 由一个独立子代理以「要排实施计划的工程师」视角复核过一轮，事实抽查出的 4 处错误已更正。v1.1 只在 v1 上做减法，没有新增机制，没有再复核。v1.2 只更新了时间流速的取证和一处问答记录。
> 关联决策：ADR-0001 时长倍率只挂在 `GetHoursPerBucket` 一个出口（`docs/adr/0001-scale-hours-at-single-source.md`）；ADR-0002 不做 0% 立即完成，下限定为 1%（`docs/adr/0002-no-instant-finish-floor-at-one-percent.md`）。
> 标注口径：**【作者要求】** = 作者原话或直接指示；**【实现裁定】** = 助手定的，作者可以改。

## 1. 意图（为什么做）

染料桶每染一桶要 72 游戏小时，桶与桶串行。想给家具备齐几种颜色的染料，光等染色就是现实里几十分钟到几小时。有染色装修需求的玩家被这段等待卡住。【作者要求】

本 mod 让玩家把每桶时长调到官方的 1%–100%。只动时长这一件事；染料的产出、颜色、消耗都照官方。

## 2. 目标 / 非目标 / 反目标

**目标**

- 每桶时长可调，范围 1–100%（占官方时长的百分比）。100% 与官方完全一致；1% 最快，一桶 1 游戏小时。【作者要求。最初是 0%–100% 且 0% 立即完成，2026-12-12 改为下限 1%】
- 面板预览显示的时长和实际开染用的时长一致。
- 改了设置立刻生效，不用重启、不用重开界面；关掉总开关立刻回到官方值。
- 不写存档、不改配置表、不改物品、不改游戏状态。

**非目标**

- 不做 0% 立即完成（ADR-0002）。
- 不改每桶需要的色素点数、货架容量、颜色数量、解锁规则。
- 不自动取出染料。
- 不管给家具「上色」（装修面板）和工作台做染色家具：这两件事没有计时。
- 不追溯已经在染的批次。

**反目标**

- 绝不让每桶时长变成 0。官方把 ≤0 当成「还没完成」，所以换算结果的下限钉在 1 游戏小时。
- 不绕过官方的完成流程去扣植物、发成品。
- 不改存档结构、不写游戏文件（套件红线）。

## 3. 游戏机制取证（事实，结论长期有效）

| 事实 | 出处 |
|---|---|
| 染料桶只有一种家具：66196，功能号 80045（`DyeConfig.FuncDye`），按钮名「染色」。带 `DyeComponent` 的家具就是染料桶 | `tables/Config_Furniture.json` 行 66196；`Furniture.IsDyeFurniture` 0x3168B20、`IsDyeVat` 0x3168F40 |
| **每桶时长只有一个出口**：`DyeConfig.GetHoursPerBucket()` 读全局设置 `Dye_HoursPerBucket`，表值 >0 就用表值，否则返回写死的 72。整条链路上没有天赋、buff 参与 | 0x30E6C50 反汇编；dump.cs:380293 |
| **`GetHoursPerBucket` 的调用方只有两处**：开染 `Furniture.OnDyeStart`、空闲时的面板预览 `Furniture.BuildDyePanelData` | 调用与尾跳扫描（E8/E9）：0x316E90E、0x315926F |
| 植物的色素点数决定桶数：主色点数 ÷ `Dye_PointsPerBucket`（默认 36）向下取整，余数不计。桶数 ≥ 1 才算「可以开始」。例：雏菊·白每株 18 点，两株 = 1 桶 | `Furniture.EvaluateDye` 0x3163233–0x3163263；`tables/Config_PlantPigment.json` |
| **开染时把时长快照进组件**：`OnDyeStart` → `DyeComponent.Begin(现在的小时, 每桶小时数, 成品, 桶数, 解锁掩码, 色素点数表)`。`OnDyeStart` 是 `Begin` 的唯一调用方 | 0x316E760 反汇编；`Begin` 的调用扫描只有 0x316E962 |
| **`Begin` 把每桶时长 ≤0 钳成 1** | 0x30E63D0–0x30E63D3（`cmovle`） |
| **完成按整点小时、整数除法判定**：`GetDoneCount(现在的小时) = min((现在 − 起始) ÷ 每桶小时, 桶数)`。每桶小时 ≤0 时直接返回 0，不完成，也不除零 | `DyeComponent.GetDoneCount` 0x30E64D0、`GetAvailableCount` 0x30E6410、`IsAllBucketsExpired` 0x30E6520 |
| **完成检查在两处跑**：每个游戏小时一次（`OnHourUpdate` → `TryFinishDye`），取出时一次（`OnDyeTake` → `TryFinishDye`） | 0x317216D、0x316EAB2 |
| **每染完一桶就能先取**：`OnDyeTake` 按已到期的桶数把成品放进背包，放不下的留在成品架上，全部取完后组件回到空闲。植物要到整批完成才扣 | 0x316EA00 反汇编 |
| **面板读数分两路**：空闲时「每桶 / 预计用时」读 `GetHoursPerBucket()` × 预估桶数；在染、已完成时读组件里的快照 | 0x3158B60 反汇编（空闲分支 0x315926F 起；在染分支 0x3158E9D 起） |
| **界面怎么显示时长**：`fmtH` 先向上取整，再按「X天Y时」显示 | `webui/UI/DyePanel/DyePanel.html` 436–441 行 |
| **官方用词**：开始按钮「开始染色」，染色中「染色中」，取出按钮「全部取出 N」（没有可取出的桶时只显示「全部取出」），成品架取空后才能开始下一批 | 同上文件 392–395、861 行 |
| **在染批次会进存档**：`SaveGame` 存状态、起始小时、每桶小时、成品、桶数、已取数等；`LoadGame` 原样恢复，每桶小时再次钳到 ≥1 | 0x30E67E0、0x30E6560 反汇编 |
| **时间流速**：进档时 `Toolset.TimeScale = 章节 TimeScale`（主章节 240，灾前章节 5，序章家 120）。游戏时钟内部按真实秒累计（每帧加上 `Time.deltaTime`），一天的现实时长 = 86400 ÷ `TimeScale` 秒。速度档改的是 Unity 的 `Time.timeScale`（主章节 ×1 / ×2 / ×4，灾前 ×1 / ×2 / ×32）。所以 1 游戏小时 = 3600 ÷（`TimeScale` × 速度档）真实秒：主章节原速 15 秒，×2 档 7.5 秒，×4 档约 3.75 秒；灾前原速 12 分钟，×32 档约 22.5 秒。**游戏小时不等于现实小时** | `BattleMain.<StartGuide>` 0x3000354（写 `Toolset.TimeScale`）；`CountUpTimer.Initialize` 0x27608F9（`MaxTime` = 一天秒数 ÷ `TimeScale`）；`CountUpTimer.Update` 0x27613E8（累加 `deltaTime`）；`GameTimeManager.ChangeGameSpeed` 0x276A6C0 → `TimeManager.SetBattleTimeScale` 0x620FE0（`Time.timeScale` = 速度档）；`tables/Config_Chapter.json` |
| （旁证）`RobotSpeed` DESIGN 记录过实测：TimeScale=120 时 300 游戏秒 = 2.5 真实秒，与上行的换算一致。染料桶计时本身没有实测，§7 实机第 2 条顺带核对 | `RobotSpeed/SurvivalLog.RobotSpeed/DESIGN.md` |
| **官方每桶时长实测是 72，全局设置表没有覆盖**（2026-12-12 实机日志）。快照里 `Config_GlobalSetting` 只记了行数（1152 行），没有行数据（非 int 键表只存行数），所以这一点靠实机确认 | 实机日志 `每桶时长：官方 72 时 × 50% = 36 时`；`tables/Config_GlobalSetting.json` |
| **mod 侧签名**：`DyeConfig` 是公开类型，`GetHoursPerBucket()` 是公开静态方法，没有参数，返回 int | Mono.Cecil 读 `BepInEx\interop\HotUpdate.dll` |

## 4. 方案取舍

两处关键取舍各有独立的决策记录：

- **时长从哪里改**：挂 `GetHoursPerBucket` 的 Harmony postfix，不改配置表、不打字节补丁（ADR-0001）。
- **做不做 0% 立即完成**：不做，下限定为 1%（ADR-0002）。

## 5. 设计

### 5.1 配置项（cfg `com.local.survivallog.dyespeed.cfg`）【实现裁定】

| 键 | 类型 / 默认 | 说明 |
|---|---|---|
| `General:Enabled` | bool / `true` | 总开关，ModCenter 启停位。关闭 = 时长回到官方值。 |
| `Dye:TimePercent` | int / `50`，范围 1–100 | 每桶时长占官方的百分比。100 = 官方原样，越小越快，1 = 最快（一桶 1 游戏小时）。 |

「速度的 %」按「时长占官方的百分比」理解：100% = 原样，数字越小越快。作者原话用的是「速度」，但只有按时长算才和数字越小越快对得上。下限是 1 不是 0，原因见 ADR-0002。默认值 50 是助手定的（装上就有加速感，又不至于跳过玩法）。

### 5.2 时长换算（纯函数，整数运算）

有效百分比 = `Enabled` 打开时取 `TimePercent`（夹到 1–100），关闭时取 100。

| 情况 | 每桶小时数返回值 |
|---|---|
| 官方值 ≤ 0（不应出现） | 原样返回，不动 |
| 有效百分比 = 100 | 官方值 |
| 其他 | max(1, (官方值 × 百分比 + 50) ÷ 100) |

效果（按官方值 72 计算；官方表若覆盖了这个值，各档按比例跟着变）：

| 设置 | 每桶时长 | 主章节原速下真实耗时 |
|---|---|---|
| 100% | 72 时（3 天） | 18 分钟 |
| 50% | 36 时 | 9 分钟 |
| 10% | 7 时 | 1 分 45 秒 |
| 1%–2% | 1 时 | 最多 15 秒 |

真实耗时一列按 §3 的时间流速换算，没有实测。精度是 1 游戏小时，由官方的判定方式决定，换任何挂法都一样：1% 和 2% 都落在 1 小时，这已经是官方计时方式下能达到的最快。

分钟级（比如每桶 10 游戏分钟）做不到。官方只在整点判定完成，起始小时和每桶小时都是整数，比「到下一个整点」更细的档位表达不出来。要更细，就得 mod 自己计时、不断改写批次的起始小时、自己触发官方完成流程，属于 ADR-0002 里搁置的那一类做法。何况 1 游戏小时不是现实 1 小时：主章节原速下，「到下一个整点」最多等 15 真实秒。

### 5.3 唯一的钩子

**`DyeConfig.GetHoursPerBucket()` 的 Harmony postfix（改返回值）**

- `__result` 必须声明成 `ref`，否则写回无效。`EndlessGuard/ArrowTowerModel.cs` 有过这条教训，还留了启动自检。
- 每次调用现读 cfg，不缓存，所以改设置立刻生效。
- 预览和开染都经过这里，界面显示和实际计时因此一致。
- mod 代码包 try/catch：异常只告警一次，不往外抛，不能让游戏因为 mod 的补丁出错。

mod 不碰其他任何游戏方法：不改 `DyeComponent`、不改 `Furniture`，不写任何游戏状态。钩子挂载失败 = mod 不生效，官方值原样，告警一次。

### 5.4 生效时机与边界

| 场景 | 行为 |
|---|---|
| 改 `TimePercent` | 空闲面板的预览立刻变；下一次开染用新值 |
| 设为 1% | 每桶 1 游戏小时，到下一个整点就完成。主章节原速下最多等 15 秒真实时间，×2 档 7.5 秒；灾前章节原速下最长 12 分钟，×32 档约 22.5 秒 |
| 正在染的批次 | 不受影响。它用的是开染时快照的时长，面板的「本桶剩余 / 全部完成还需」读的也是快照 |
| 读档 | 官方按存档里的快照恢复，剩余时间接着算，不会被重置成官方时长 |
| 关 `General:Enabled` | 等同 100%：预览立刻回官方值，之后新开的批次用官方时长；在染批次不变 |
| 卸载 mod 时还有在染批次 | 官方代码读快照，这一批按快照时长走完，没有需要清理的东西 |

### 5.5 玩家看到的

- 空闲预览：「每桶 X」「预计用时 Y」按换算后的时长显示，格式是官方的 `fmtH`（72 → `3天`，36 → `1天 12时`，7 → `7时`，1 → `1时`）。
- 最快一档显示「每桶 1时」。
- 在染中：「本桶剩余」「全部完成还需」按快照显示。

### 5.6 日志（自证）

- 启动一行：钩子的挂载结果。
- 第一次换算时打一行：官方每桶小时、百分比、换算结果。之后只在换算结果变了的时候再打（面板每次打开都会调这个函数，不能每次都打）。
- 异常：只告警一次。
- 前缀用 `[DyeSpeed]`，与套件其他 mod 的写法一致。

### 5.7 工程结构与身份

身份信息【实现裁定，作者可改】：仓名和 mod 标识 `DyeSpeed`，GUID `com.local.survivallog.dyespeed`，显示名「染料桶加速」，工程目录 `SurvivalLog.DyeSpeed\`。

版本号由作者在 csproj 的 `<Version>` 里定（套件硬规则 1）。首次提交先放占位号，作者定号时另起提交改（TrapPickup、DailySurprise 的做法）。

```
DyeSpeed/                         本仓
  .gitignore                      bin/ obj/ release/，另加 build.log
  LICENSE                         套件自定义许可，同兄弟仓
  README.md  ReleaseREADME.md
  release.ps1                     单发流水线，照兄弟仓模板
  ModShared/                      共享源码镜像
  SurvivalLog.DyeSpeed/
    SurvivalLog.DyeSpeed.csproj   net6.0，引用同 FridgeChill，另加 0Harmony（照 PreDisasterSpeed）
    DyeSpeedPlugin.cs             入口：GUID、cfg、挂钩、WelcomeTip.Install(Log)
    HoursPerBucketPatch.cs        钩子 + 时长换算
    modcenter.json                ModCenter 清单（mcSpec 3）
    DESIGN.md  CHANGELOG.md  VERIFY.md（装机验证清单，作者执行）
  docs/
    superpowers/specs/2026-12-12-dyespeed-design.md
    adr/0001-…  0002-…
```

- `.gitignore`：多数兄弟仓只有前三项；`build.log` 只有 CookQueue 带了。这里带上它，因为套件硬规则 8 的构建日志落在仓根。
- `ModShared/`：首次镜像直接从 `suite\ModShared\` 复制（TrapPickup、PreDisasterLoot 的首次提交都是这样带进来的；那时本仓还不在套件名单里，`push_modshared.ps1` 不会管它）。本仓进了名单之后由该脚本接管下发，之后不要手改。
- 插件骨架照 `FridgeChill`：`BasePlugin`、`[BepInPlugin(Guid, Name, Version)]`、`Harmony` 实例用 GUID 当标识。
- `Load()` 末尾一行 `SurvivalLog.ModShared.WelcomeTip.Install(Log);`，csproj 链入 `..\ModShared\WelcomeTip.cs`。这是套件发版强制校验项（suite `docs/00` 规则 4）。
- 两个 .cs 是建议的拆法，总量很小，都远在 500 行上限内。

### 5.8 ModCenter 清单（mcSpec 3）

- 文件 UTF-8 无 BOM，csproj 里作为内嵌资源。
- 顶层只写 `mcSpec` / `display` / `summary` / `usage` / `groups`，不写 `id`、`en`、`suite`、`enabled`。
- 一个分组「染色」，一项：`key = "Dye:TimePercent"`，`label = "染色时长（官方的 %）"`，`badge = "now"`，`min 1` / `max 100` / `step 1`。`note` 写明：100 = 官方原样，越小越快；只影响之后新开的批次。
- 启停键按约定是 `General:Enabled`，与 5.1 一致。
- `usage` 两段。「怎么用」：改百分比即可，改完立刻生效；1 最快。「提示」：不追溯在染的批次；成品仍要手动点「全部取出」；本 mod 不写存档。
- 玩家说明里用官方的词：按钮叫「开始染色」「全部取出」，不叫「收取」。
- 格式细节以 `survivallog-skills/survivallog-manifest/SKILL.md` 和 suite `docs/modcenter-integration-guide.md` §十为准。

### 5.9 套件登记（改的是 suite 中枢仓）

单 mod 可以独立构建和实机验证；套件登记在实机验证通过后做。以 `FridgeChill` 为样本在 suite 仓全局检索，逐处补 `DyeSpeed`。已知登记点：

| 文件 | 要补的内容 |
|---|---|
| `tools/gamekb/moddeps.json` | `DyeSpeed` 条目。`harmony` 一项：`GameCore.HotUpdate.Battle.Logic.DyeConfig` / `GetHoursPerBucket` / 0 参。`configFields`、`nativeSigs` 留空 |
| `tools/get_mod_versions.ps1` | `Get-SuiteModList` 加 `'DyeSpeed'`。`push_modshared.ps1`、`publish.ps1`、安装器都从这份名单取 mod |
| `installer/installer.iss` | 四处：`#define VerDyeSpeed "x.y.z"`、`[Components]` 组件项、`[InstallDelete]` 卸载清理、`[Files]` 的 dll 和 README（→ `MOD说明`）。**cfg 不预置**，首跑按代码默认生成【实现裁定，照最近入套的几个 mod】 |
| `tools/install_notes.tpl.txt`、`README.md`、`CHANGELOG.md`、`version.json`、`docs/00-目录说明.md` | 清单和说明文字 |

登记时要作者定的两件事：正式版本号；进不进安装器的「推荐安装」默认勾选（`[Components]` 的 `Types` 和 `[Types]` 的描述文字）。

这些改动要走套件线发版（`tools\publish.ps1`），单 mod 线带不出去。新建 GitHub 远端仓、推送、上架 N 网都由作者本人触发。

## 6. 约束

- 套件硬规则：不写存档、不改物品数据；`.ps1` 只用 ASCII；构建判退出码，不用管道接 `tail`；改挂钩点必须同步 `moddeps.json`；版本号作者定。
- 作者正在玩游戏时不部署 dll、不杀进程（套件硬规则 3）。游戏开着会锁 dll 文件。
- 只挂这一个公开方法，不用反射找私有成员。
- 本 mod 没有需要每帧跑的东西：不注入类、不建 MonoBehaviour、不做轮询。
- 单个 .cs 不超过 500 行。

## 7. 验证

**结果（2026-12-12）**：作者实机通过。官方每桶时长实测为 72；时间流速（真实耗时）没有记录到数值，§3 的换算仍以代码依据为准。

**构建与静态核对**

1. `sdk\dotnet\dotnet.exe build SurvivalLog.DyeSpeed\SurvivalLog.DyeSpeed.csproj -c Release > build.log 2>&1; echo $?` 输出 0。
2. `node suite/tools/gamekb/modcompat_check.js gamekb/2026-12-05_27111138` 里 `DyeSpeed` 没有红灯。

**实机**

- 前置：存档里已放好染料桶，至少解锁一种颜色，桶里放着含色素的植物（比如两株雏菊，正好一桶）。
- 执行：代理只在游戏没运行时部署 dll。实机操作由作者做，代理按自证日志和作者的反馈核对。
- 下面的预期值按「官方每桶 72 时、官方表没有覆盖」写。如果官方表覆盖了这个值，预期按「官方值 × 百分比」换算。

用例：

1. 100%：空闲面板显示「每桶 3天」；开染后与官方一致。
2. 50%：预览「每桶 1天 12时」；开染后「本桶剩余」从 1天 12时 附近开始倒数。顺带记下一桶实际用了多少真实时间，核对 §3 的时间流速。
3. 1%：预览「每桶 1时」；开染后到下一个整点完成，植物已扣；点「全部取出」后染料进背包，染料桶回到空闲。
4. 在染时把百分比从 50 改到 10：在染批次的剩余时间不变，下一批用 10%。
5. 在 ModCenter 关掉开关：预览立刻回到「每桶 3天」。
6. 50% 开染 → 存档 → 读档：剩余时间按快照继续。
7. 日志出现 5.6 的自证行，没有异常告警。

## 8. 留给 builder 的事

- 两个 .cs 的具体写法；补丁用特性声明还是手动挂载都可以，只有一个钩子。
- `modcenter.json` 的 `summary` 和 `usage` 文案；`README.md`、`ReleaseREADME.md`、`CHANGELOG.md` 文案；`release.ps1` 从兄弟仓复制后改名。
- 「真实耗时」只出现在说明文字里，代码不读 `Config_Chapter`。
- 测试：按作者的全局约定，没有要求就不写测试，验证以 §7 为准。
- 实机 7 条跑完后，把结果和任何偏差回写到本文档和 `SurvivalLog.DyeSpeed\DESIGN.md`。

## 附录：作者要求与实现裁定清单

| 项 | 来源 |
|---|---|
| 做染料桶染色加速，面向有染色装修需求的玩家 | 作者要求 |
| 可调范围 1%–100%，不做 0% 立即完成 | 作者要求（2026-12-12；最初是 0%–100% 且 0% 立即完成） |
| 新建 git 项目，项目内出 spec 与 ADR | 作者要求 |
| 「速度的 %」按「时长占官方的百分比」理解 | 实现裁定 |
| 时长倍率挂在 `GetHoursPerBucket`，不改表、不打字节补丁 | 实现裁定（对话中展示过） |
| 不追溯在染批次 | 实现裁定 |
| 默认 50% | 实现裁定 |
| 名字 `DyeSpeed`、显示名「染料桶加速」、GUID | 实现裁定 |
| 安装器不预置 cfg | 实现裁定（照最近入套的几个 mod） |
| 首次提交用占位版本号；ModShared 首次镜像从 `suite\ModShared\` 复制 | 实现裁定（照兄弟仓先例） |
