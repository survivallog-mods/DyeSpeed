using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SurvivalLog.ModShared;

namespace SurvivalLog.DyeSpeed;

[BepInPlugin(Guid, Name, Version)]
public sealed class DyeSpeedPlugin : BasePlugin
{
    public const string Guid = "com.local.survivallog.dyespeed";
    public const string Name = "DyeSpeed";
    public const string Version = "0.1.0";
    internal static new ManualLogSource Log;
    internal static ConfigEntry<bool> Enabled;
    internal static ConfigEntry<int> TimePercent;

    public override void Load()
    {
        Log = base.Log;
        Enabled = Config.Bind("General", "Enabled", true, "染料桶加速总开关（关闭=每桶时长回到官方值，运行中即时生效）。");
        TimePercent = Config.Bind("Dye", "TimePercent", 50, new ConfigDescription("每桶染色时长占官方的百分比。100 = 官方原样，越小越快，1 = 最快（一桶 1 游戏小时）。只影响之后新开的批次。", new AcceptableValueRange<int>(1, 100)));
        Log.LogInfo("[DyeSpeed] loaded（Enabled=" + Enabled.Value + "，TimePercent=" + TimePercent.Value + "）");
        HoursPerBucketPatch.Install();
        WelcomeTip.Install(Log);
    }
}
