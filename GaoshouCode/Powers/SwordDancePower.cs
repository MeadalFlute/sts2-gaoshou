using System.Collections.Generic;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using Gaoshou.Keywords;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Powers;

// 剑舞（能力）：每当你触发【流转】**或【奇迹】**时，抽 N 张牌，获得 1 能量。
// 触发判定：流转 = GaoshouFlowTracker.IsFlowReady(该卡)；奇迹 = MiracleCounter.IsMiracleReady(该卡)。
//
// 【2026-12-13 增强】加上「奇迹」分支。
//
// ⚠️【为什么奇迹判定要提前到 BeforeCardPlayed 快照，而不是在 AfterCardPlayed 里现算】
//   奇迹就绪 = 「这张牌不在本回合初抽牌池 `_turnStartDrawn` 里」。而 `MiracleCounter` 自己在
//   `AfterCardPlayed` 里会把这个池子条目**删掉**（打完就清理）。于是：
//     * 若 MiracleCounter 的 AfterCardPlayed 先跑 → 池子已清 → 我们再算就恒为"就绪"
//       ⇒ **回合初抽到手的奇迹牌也会被误判成触发** ✗；
//     * 两个 Power 的 AfterCardPlayed 顺序不受我们控制（按注册顺序派发），
//       写死"我后跑 / 我先跑"都是赌运气。
//   所以改在 `BeforeCardPlayed`（一定早于任何 AfterCardPlayed）把结论快照下来，
//   AfterCardPlayed 只读快照 —— 顺序无关、结果确定 ✓。
[RegisterPower]
public sealed class SwordDancePower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    // 能量图标变量（能力描述用 {Energy:energyIcons()}）。
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1),
    ];

    public override PowerAssetProfile AssetProfile => new(
        IconPath: $"{Entry.ResPath}/images/powers/sworddance.png",
        BigIconPath: $"{Entry.ResPath}/images/powers/sworddance.png");

    /// <summary>
    /// 「刚打出的这张牌在**打出前**是否处于奇迹就绪」的快照（见类注释的顺序陷阱）。
    /// null = 不是奇迹牌 / 不就绪。只活一次出牌的生命周期，AfterCardPlayed 读完即清。
    /// </summary>
    private CardModel? _miracleReadyCard;

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        _miracleReadyCard = null;

        var card = cardPlay?.Card;
        var player = cardPlay?.Player;
        // 只快照装备者自己的出牌（多人防串触发，与 AfterCardPlayed 的过滤保持一致）。
        if (card == null || player == null || player != Owner.Player)
            return Task.CompletedTask;

        if (card.Keywords.Contains(GaoshouKeyword.Miracle) && MiracleCounter.IsMiracleReady(card))
            _miracleReadyCard = card;

        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = cardPlay.Player;
        // 只响应装备者自己的打出（多人防串触发——否则主机打流转牌时客机的剑舞也会抽牌）。
        if (player == null || Amount <= 0 || player != Owner.Player)
            return;

        var card = cardPlay.Card;
        if (card == null)
            return;

        // 流转：带【流转】词条且颜色与上一张完全不同。
        var flow = card.Keywords.Contains(GaoshouKeyword.Flow) && GaoshouFlowTracker.IsFlowReady(card);
        // 奇迹：读 BeforeCardPlayed 的快照（顺序无关，见类注释）。
        var miracle = ReferenceEquals(_miracleReadyCard, card);
        _miracleReadyCard = null;

        if (!flow && !miracle)
            return;

        // 抽牌数取能力的 Amount（由 SwordDance 卡的 Draw 变量固化而来）。
        await CardPileCmd.Draw(choiceContext, Amount, player);
        await PlayerCmd.GainEnergy(1, player);
    }
}
