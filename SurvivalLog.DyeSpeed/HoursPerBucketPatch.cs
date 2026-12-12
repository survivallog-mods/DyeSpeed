using System;
using System.Reflection;
using GameCore.HotUpdate.Battle.Logic;
using HarmonyLib;

namespace SurvivalLog.DyeSpeed;

[HarmonyPatch]
internal static class HoursPerBucketPatch
{
    private static bool _warned;
    private static bool _traced;
    private static int _lastNative;
    private static int _lastScaled;

    private static MethodBase TargetMethod() =>
        AccessTools.Method(typeof(DyeConfig), nameof(DyeConfig.GetHoursPerBucket));

    private static void Postfix(ref int __result)
    {
        try
        {
            var pct = EffectivePercent();
            var native = __result;
            __result = Scale(native, pct);
            Trace(native, pct, __result);
        }
        catch (Exception e)
        {
            if (_warned) return;
            _warned = true;
            try
            {
                DyeSpeedPlugin.Log.LogWarning("[DyeSpeed] 钩子异常（后续静默）：" + e.Message);
            }
            catch { }
        }
    }

    internal static int EffectivePercent()
    {
        if (!DyeSpeedPlugin.Enabled.Value) return 100;
        return Math.Clamp(DyeSpeedPlugin.TimePercent.Value, 1, 100);
    }

    internal static int Scale(int nativeHours, int percent)
    {
        if (nativeHours <= 0 || percent >= 100) return nativeHours;
        return (int)Math.Max(1L, ((long)nativeHours * percent + 50) / 100);
    }

    private static void Trace(int native, int pct, int scaled)
    {
        if (_traced && native == _lastNative && scaled == _lastScaled) return;
        _traced = true;
        _lastNative = native;
        _lastScaled = scaled;
        var log = DyeSpeedPlugin.Log;
        if (pct == 100)
            log.LogInfo("[DyeSpeed] 每桶时长：官方 " + native + " 时（未缩放）");
        else
            log.LogInfo("[DyeSpeed] 每桶时长：官方 " + native + " 时 × " + pct + "% = " + scaled + " 时");
    }

    internal static void Install()
    {
        try
        {
            new Harmony(DyeSpeedPlugin.Guid).PatchAll();
            var target = AccessTools.Method(typeof(DyeConfig), nameof(DyeConfig.GetHoursPerBucket));
            var info = target == null ? null : Harmony.GetPatchInfo(target);
            var byRef = false;
            var postfix = AccessTools.DeclaredMethod(typeof(HoursPerBucketPatch), nameof(Postfix));
            if (postfix != null)
            {
                foreach (var p in postfix.GetParameters())
                {
                    if (p.Name == "__result" && p.ParameterType.IsByRef) { byRef = true; break; }
                }
            }
            if (info == null || info.Postfixes.Count == 0 || !byRef)
            {
                DyeSpeedPlugin.Log.LogError("[DyeSpeed] 钩子未生效（没挂上，或 __result 不是 ref）——本会话按官方时长");
                return;
            }
            DyeSpeedPlugin.Log.LogInfo("[DyeSpeed] 钩子已挂上：DyeConfig.GetHoursPerBucket postfix");
        }
        catch (Exception e)
        {
            DyeSpeedPlugin.Log.LogError("[DyeSpeed] 钩子未生效（没挂上，或 __result 不是 ref）——本会话按官方时长：" + e.Message);
        }
    }
}
