using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 偏斜（交换后）：技能（罕见）。耗 0 能量 1 辉星。
// 获得 1(2) 层残影（本回合结束时，你的格挡不会被移除）。
// 奇迹（非回合开始抽牌进入手牌）：额外结算 1 次。
// 【2026-12-04 平衡】残影 1 -> 1(2)；奇迹由「额外打出 1(2) 次」改为「额外结算 1 次」。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class Deflection : ModCardTemplate
{
    private const int BaseEnergyCost = 0;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Uncommon;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Blue;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/Deflection.png");

    // 悬浮释义：残影（格挡保留至下回合）。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<BlurPower>(),
        HoverTipFactory.Static(MegaCrit.Sts2.Core.HoverTips.StaticHoverTip.Block),
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        GaoshouKeyword.Miracle,
    ];

    // 奇迹就绪（进入手牌的方式非"回合开始时抽牌"）时泛橙光。
    protected override bool ShouldGlowGoldInternal => MiracleCounter.IsMiracleGlowReady(this);

    public override int CanonicalStarCost => 1;

    // 残影 1(2) 层；奇迹额外结算 1 次（固定，不随升级变化）。
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Power<BlurPower>(1m),
    ];

    public Deflection() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 本体 1(2) 层；奇迹（非回合开始抽牌进手）额外结算 1 次。
        var layers = DynamicVars["BlurPower"].BaseValue;
        await PowerCmd.Apply<BlurPower>(choiceContext, Owner.Creature, layers, Owner.Creature, this);

        if (MiracleCounter.IsMiracleReady(this))
            await PowerCmd.Apply<BlurPower>(choiceContext, Owner.Creature, layers, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        // 升级：残影 1 -> 2 层。
        DynamicVars["BlurPower"].UpgradeValueBy(1);
    }
}
