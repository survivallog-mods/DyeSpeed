# SurvivalLog.DyeSpeed 设计文档

> 染料桶加速：染料桶每桶的染色时长可调为官方的 1%–100%，改完立刻生效，预览显示和实际计时一致。
> 决策记录与全部实证依据见 `docs/superpowers/specs/2026-12-12-dyespeed-design.md` 和 `docs/adr/`（唯一来源，冲突以 spec 为准）。
> 本文档随源码存放；每次迭代改动必须同步更新。

## 1. 功能定位

把染料桶「每桶要染多久」按比例缩短（默认 50%：72 游戏小时 → 36）。只改时长这一个数，染料的产出、颜色、消耗都照官方。范围 1%–100%，不做 0%（ADR-0002）。

## 2. 实现原理（原生机制实证，gamekb `2026-12-05_27111138`）

| 事实 | 出处 |
|---|---|
| 每桶时长只有一个出口：`DyeConfig.GetHoursPerBucket()` 读全局设置 `Dye_HoursPerBucket`，表值 >0 就用表值，否则返回写死的 72。没有天赋、buff 参与 | 0x30E6C50 反汇编 |
| 官方每桶时长实测是 72，全局设置表没有覆盖 | 2026-12-12 实机日志 `每桶时长：官方 72 时 × 50% = 36 时` |
| `GetHoursPerBucket` 的调用方只有两处：开染 `Furniture.OnDyeStart`、空闲预览 `Furniture.BuildDyePanelData` | 调用与尾跳扫描：0x316E90E、0x315926F |
| 开染时把值快照进组件：`OnDyeStart` → `DyeComponent.Begin`，之后的计时都读快照 | 0x316E760、0x30E63C0 反汇编 |
| 完成按整点小时、整数除法判定；每桶小时 ≤0 时返回「没完成」；`Begin` 把 ≤0 钳成 1 | 0x30E64D0、0x30E6520、0x30E63D0 |
| 面板读数分两路：空闲时读 `GetHoursPerBucket()`，在染、已完成时读组件快照 | 0x3158B60 反汇编 |
| 在染批次会进存档，读档原样恢复（每桶小时再钳到 ≥1） | 0x30E67E0、0x30E6560 反汇编 |
| 时间流速：进档时 `Toolset.TimeScale` 取章节的 `TimeScale`（主章节 240）。主章节原速下 1 游戏小时 = 15 真实秒 | 0x3000354、0x27608F9、0x27613E8 |

**做法**：Harmony postfix 挂 `DyeConfig.GetHoursPerBucket()`，把返回值改写成「官方值 × 百分比」。预览和开染读的是同一个函数，所以界面显示和实际计时一致；官方在开染时做了快照，所以在染的批次不受改设置影响。不写游戏状态，不触发任何官方流程。详见 ADR-0001。

**换算规则**（整数运算，`HoursPerBucketPatch.Scale`）：

| 情况 | 返回 |
|---|---|
| 官方值 ≤0（不应出现） | 原样返回 |
| 有效百分比 = 100（含总开关关闭） | 官方值 |
| 其他 | max(1, (官方值 × 百分比 + 50) ÷ 100)，乘法用 long |

有效百分比 = 总开关关闭时取 100，否则取 `Dye.TimePercent` 夹到 1–100。

**为什么下限是 1**：官方计时只认整点小时，`Begin` 又把 ≤0 钳成 1，计时函数遇到 0 只返回「没完成」。所以 0% 做不出「立即完成」；下限钉在 1 游戏小时。详见 ADR-0002。

## 3. 代码结构

| 文件 | 职责 |
|---|---|
| `DyeSpeedPlugin.cs` | 入口：GUID、两个 cfg 键、挂钩、防盗署名气泡 |
| `HoursPerBucketPatch.cs` | 唯一的钩子：`GetHoursPerBucket` postfix、时长换算 `Scale`、挂载自检、打点 |
| `ModShared\WelcomeTip.cs` | 共享源码（编译进本 dll）：进档欢迎气泡 |

## 4. 配置项（com.local.survivallog.dyespeed.cfg）

| 键 | 默认 | 说明 |
|---|---|---|
| General.Enabled | true | 总开关（ModCenter 启停位）：关闭 = 每桶时长回到官方值，运行中即时生效 |
| Dye.TimePercent | 50（1–100） | 每桶染色时长占官方的百分比。100 = 官方原样，越小越快，1 = 最快 |

## 5. 已知边界

- 精度是 1 游戏小时：官方时长 72 时，1% 和 2% 都是 1 小时，到下一个整点完成。分钟级做不到（ADR-0002）。
- 不追溯在染批次：改设置只影响之后新开的批次；面板的「本桶剩余 / 全部完成还需」读的是开染时的快照。
- 卸载 mod 时还有在染批次：官方代码读快照，这一批按快照时长走完。缩短后的时长会随官方存档流程进存档，属于无害残留，不需要清理。
- 钩子没挂上，或 `__result` 没声明成 ref：启动日志打一行 Error，本会话按官方时长，不影响游戏。

## 6. 迭代维护清单（改本 mod 时同步更新）

- 改挂钩点（Harmony 目标）→ 同步 `suite/tools/gamekb/moddeps.json` 的 `DyeSpeed` 条目，以及本文 §2、§3。
- 改换算规则或配置项 → 本文 §2、§4，并同步 spec §5。
- 游戏更新后：`node suite/tools/gamekb/modcompat_check.js gamekb/<版本>`，看本 mod 有没有红灯。
- 每次发版在本目录 CHANGELOG.md 补一节。
- 实机校准点有结论后，写进本文 §5 和 VERIFY.md。

## 7. 防盗署名气泡（套件统一）

- `Load()` 末尾调用 `SurvivalLog.ModShared.WelcomeTip.Install(Log)`（共享源 `ModShared/WelcomeTip.cs`，csproj 已链入）。
- 行为：进档后主角头顶显示欢迎文字（约 3 秒）。每次进档一次，回主菜单再进再弹。
- 靠 `GameObject.Find("SurvivalLog.WelcomeTip")` 去重：装多个套件 mod 只弹一条。无 cfg 开关（防盗署名为内置行为）。
- 文案单源 `WelcomeTip.Text`（作者 Night · 抖音号 166660371）；改文案后全部套件 mod 需重编。
