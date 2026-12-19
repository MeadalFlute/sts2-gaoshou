using System;
using System.Linq;
using Gaoshou.Keywords;
using Gaoshou.Powers;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Patching.Models;

namespace Gaoshou.Patches;

/// <summary>
/// 武学宗师强制触发的牌：最终去向固定为手牌，优先于原版 Nostalgia（怀旧）/ Rebound / Corruption 等其他去向修改，
/// 不随能力获得顺序变化。
///
/// 原版 <see cref="Hook.ModifyCardPlayResultLocation" /> 按 <c>creature.Powers</c> 的顺序依次调用各能力的
/// <c>ModifyCardPlayResultLocation</c>，后执行的能力会覆盖前面的结果：
///   * 怀旧 / 弹回：只在去向为 Discard 时改成 Draw。若它们先执行，武学宗师需要把 Draw 也改回 Hand；
///     若武学宗师先执行，它们看到 Hand 会直接跳过。
///   * 腐化：对技能牌无条件改成 Exhaust，哪怕武学宗师先改成 Hand 也会被它覆盖。
/// 因此这里在 Hook 前后各加一道：
///   * Prefix：在遍历监听者之前，若这张牌会被武学宗师强制触发，先把去向设为 Hand（能力牌 / 衍生复制品为 None 时不动），
///     这样怀旧 / 弹回等「只在 Discard 时生效」的能力会直接跳过，也不会误扣弹回的层数；
///   * Postfix：若后续仍有能力（如腐化）把最终去向改成别的堆，再兜底改回 Hand Top。
/// 补丁失败不阻塞出牌，降级为 <see cref="GrandMasterPower.ModifyCardPlayResultLocation" /> 自己的去向修改。
/// </summary>
public sealed class GrandMasterResultLocationPriorityPatch : IPatchMethod
{
    public static string PatchId => "gaoshou_grandmaster_result_location_priority";

    public static string Description =>
        "GrandMaster forced cards always return to hand regardless of power order";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(Hook), nameof(Hook.ModifyCardPlayResultLocation)),
    ];

    public static void Prefix(CardModel card, ref CardLocation cardLocation)
    {
        try
        {
            var power = card.Owner?.Creature?.Powers.OfType<GrandMasterPower>().FirstOrDefault();
            if (power == null)
                return;
            if (!GrandMasterTracker.TryForceTrigger(card, (int)power.Amount))
                return;
            if (cardLocation.pileType == PileType.None)
                return;   // 能力牌 / 衍生复制品：不改去向（与 GrandMasterPower 一致）

            cardLocation.pileType = PileType.Hand;
            cardLocation.position = CardPilePosition.Top;
        }
        catch (Exception e)
        {
            WarnOnce(e);
        }
    }

    public static void Postfix(CardModel card, ref CardLocation __result)
    {
        try
        {
            if (!GrandMasterTracker.IsForced(card))
                return;
            if (__result.pileType is PileType.None or PileType.Hand)
                return;

            __result.pileType = PileType.Hand;
            __result.position = CardPilePosition.Top;
        }
        catch (Exception e)
        {
            WarnOnce(e);
        }
    }

    private static bool _warned;

    private static void WarnOnce(Exception e)
    {
        if (_warned)
            return;
        _warned = true;
        Entry.Logger.Warn($"[GrandMasterResultLocation] skipped after an error: {e.Message}");
    }
}
