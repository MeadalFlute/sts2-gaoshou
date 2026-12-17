using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using Gaoshou.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 百货战神：能力（稀有）。耗 3 能量。
// 你在本场战斗中生成卡牌时，生成的卡牌获得 1 层【重放】。能力可叠加：层数 = 此后生成的每张牌获得的重放层数。
// 升级：打出时，另给当前所有「没有牌组母本」（DeckVersion == null，即局内生成）的牌各添加 1 层重放。
//
// 【2026-12-10 重做】费用 2 能量 2 辉星 -> 3 能量（无辉星）；
//   效果由「每回合前 N 次废品牌 → 力敏」改为「生成牌获得重放」；升级由「次数 1->2」改为「补一次存量」。
// 【2026-12-16 调整】Buff 由单层改为可叠加（每打出一次 +1 层），生成牌获得「层数」层重放（见 DepartmentStoreGodPower）。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class StoreFighter : ModCardTemplate
{
    private const int BaseEnergyCost = 3;
    private const CardType CardKind = CardType.Power;
    private const CardRarity CardRarityValue = CardRarity.Rare;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.BluePurple;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/StoreFighter.png");

    // 悬浮释义：重放（原版静态词条）。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.Static(MegaCrit.Sts2.Core.HoverTips.StaticHoverTip.ReplayStatic),
    ];

    public StoreFighter() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 施加能力：此后你生成的每张牌都获得等同于本能力层数的重放（可叠加，每次打出 +1 层）。
        await PowerCmd.Apply<DepartmentStoreGodPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        if (!IsUpgraded)
            return;

        // 升级追加：打出时把「存量」补上 —— 当前所有局内生成（无牌组母本）的牌各 +1 层重放。
        foreach (var pileType in UpgradeReplayPiles)
        {
            foreach (var card in pileType.GetPile(Owner).Cards)
            {
                if (card.DeckVersion == null)
                    card.BaseReplayCount += 1;
            }
        }
    }

    private static readonly PileType[] UpgradeReplayPiles =
    [
        PileType.Hand,
        PileType.Draw,
        PileType.Discard,
    ];

    protected override void OnUpgrade()
    {
        // 升级效果写在 OnPlay 里（打出时补存量），这里不需要额外数值。
    }
}
