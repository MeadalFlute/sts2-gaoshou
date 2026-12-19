using Gaoshou.Keywords;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using STS2RitsuLib.Patching.Models;

namespace Gaoshou.Patches;

/// <summary>
/// 武学宗师强制就绪的手牌：让原版 <c>NHandCardHolder.ShouldGlowGold</c> 判定返回 true。
/// 原版 <c>UpdateCard</c> 随后会自己 <c>AnimShow()</c> 高光并走金色分支，再由
/// <see cref="GaoshouGlowColorPatch" /> 把颜色定成黄色（<see cref="GaoshouGlowColorPatch.GrandMasterColor" />）。
///
/// 与 <see cref="BreathDiscardGlowPatch" /> 同款做法：只补 getter 的返回值，不碰渲染流程。
/// 纯观感：该 getter 只被 <c>NHandCardHolder.UpdateCard</c> / <c>Flash</c> 使用，不参与玩法判定。
/// </summary>
public sealed class GrandMasterGlowGatePatch : IPatchMethod
{
    public static string PatchId => "gaoshou_grandmaster_glow_gate";

    public static string Description => "hand cards force-triggered by GrandMaster glow yellow like Sly";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        // 私有属性 getter ⇒ 按名定位（Krafs.Publicizer 已把 sts2 的私有成员公开化）
        PatchTarget.Getter(typeof(NHandCardHolder), "ShouldGlowGold"),
    ];

    public static void Postfix(NHandCardHolder __instance, ref bool __result)
    {
        if (__result)
            return;   // 原版 / Breath 等已判为金色 ⇒ 不覆盖

        try
        {
            if (GrandMasterTracker.IsHandForcedReady(__instance.CardNode?.Model))
                __result = true;
        }
        catch (System.Exception e)
        {
            if (_warned)
                return;
            _warned = true;
            Entry.Logger.Warn($"[GrandMasterGlow] skipped after an error: {e.Message}");
        }
    }

    private static bool _warned;
}
