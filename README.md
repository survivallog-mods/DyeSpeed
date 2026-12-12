# 染料桶加速 DyeSpeed（Survival Log MOD）

> 作者 Night · 抖音 166660371 · 免费分享 · 不改存档 / 不改游戏文件
> 版本以本仓 csproj 为准；适配游戏版本以仓库兼容说明为准。

## 一、这是干什么的

染料桶每染一桶默认要 72 游戏小时，桶与桶还是一个接一个来的。本 mod 让你把每桶的染色时长按官方的百分比调短，默认调到 50。

## 二、功能清单

- 染料桶每桶的染色时长可调，范围是官方的 1%–100%：100 是官方原样，数字越小越快，1 最快（一桶 1 游戏小时）
- 打开染料桶面板，「每桶」显示的就是实际会用的时间（50% 时显示「1天 12时」）
- 改了设置立刻生效，不用重启、不用重开界面；关掉总开关立刻回到官方时长
- 只影响之后新开的批次；正在染的那一批按开始时的时间走完

## 三、安全与还原

- 不改存档 / 不改游戏文件 / 删 dll 即还原
- 工作方式：只在游戏取「每桶时长」的地方把这个数按比例改小。染色、扣植物、出成品都是游戏原有流程，本 mod 不写任何游戏数据
- 成品还是要点「全部取出」才会进背包
- 1 游戏小时不是现实 1 小时：主章节原速下是 15 秒

## 四、安装与卸载

**前置**：Steam 正版《生存日志》（AppID 4164790）+ BepInEx 6（IL2CPP）注入链（套件基座）。
- 把 `SurvivalLog.DyeSpeed.dll` 放进 `<游戏目录>\BepInEx\plugins\`，重启游戏。

**卸载** = 删掉该 dll，存档不受影响。卸载时还在染的那一批，会按它开始时的时间走完。游戏更新后失效属正常，等适配新版即可；本 mod 不改任何游戏文件。

## 五、配置说明

配置文件：`BepInEx\config\com.local.survivallog.dyespeed.cfg`，首次启动游戏时自动生成。也可以在「MOD 管理中心」的「染料桶加速」页改。用记事本可改。

| 节.键 | 默认 | 说明（人话） |
|---|---|---|
| General.Enabled | true | 总开关（关闭 = 每桶时长回到官方值，运行中即时生效）。 |
| Dye.TimePercent | 50 | 每桶染色时长占官方的百分比（1–100）。100 = 官方原样，越小越快，1 最快。只影响之后新开的批次。 |

## 六、English

**Dye Speed** — Shortens the dye vat's per-bucket dyeing time to anywhere from 1% to 100% of the official duration.

**Features**
- One setting picks the per-bucket time as a percentage of the official 72 in-game hours: 100 is vanilla, smaller is faster, 1 is the fastest (one in-game hour per bucket)
- The dye vat panel shows the time that will actually be used
- Changes apply immediately; the master switch returns everything to the official duration
- Only affects batches started after the change; a batch already dyeing keeps the time it started with

**Requirements / Install / Uninstall**
Survival Log (Steam AppID 4164790) + BepInEx 6 IL2CPP. Drop `SurvivalLog.DyeSpeed.dll` into `BepInEx\plugins\` and restart the game. Uninstall = delete the DLL; saves are not affected.

**Configuration**
Config file: `BepInEx\config\com.local.survivallog.dyespeed.cfg` (created on first launch). `General.Enabled` is the master switch; `Dye.TimePercent` (1–100) is the per-bucket time as a percentage of the official duration.

**Credits**
By Night (Douyin 166660371). Free for personal use. Do NOT re-upload or redistribute anywhere without permission.
