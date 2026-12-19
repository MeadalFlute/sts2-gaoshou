using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using Gaoshou.Powers;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 气势：技能（普通）。耗 1（升级 0）能量。获得 2 点临时敏捷。
// 词条：奇巧（Sly）、流转（Flow）。
// 流转：获得 1 辉星。
// 历史：2026-10-20 追加「打出后获得 1 辉星」；2026-12-09 削弱为 1（0）费、临时敏捷固定 2；
//   2026-12-15（1.4.24）改回 0 费、辉星仅升级获得。
// 【2026-12-19 平衡（1.4.27）】回调到 1（0）费版本（即 1.4.24 之前的效果）：
//   * 费用回到 1，升级降为 0；
//   * 辉星回到 1 点（不随升级变化），但加上「流转」条件（颜色与上一张牌完全不同时获得）。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class Boost : ModCardTemplate
{
    private const int BaseEnergyCost = 1;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Common;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Red;

    // 流转就绪（颜色与上一张牌完全不同）时泛橙光。
    protected override bool ShouldGlowGoldInternal => GaoshouFlowTracker.IsFlowGlowReady(this);

    // 悬浮释义：临时敏捷。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<GaoshouTemporaryDexterityPower>(),
    ];

    // 词条：奇巧（Sly，行为由原版引擎处理）+ 流转（Flow，供流转条件与流转系能力检测）。
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Sly,
        GaoshouKeyword.Flow,
    ];

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/Boost.png");

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Int("TemporaryDexterity", 2),
        ModCardVars.Stars("Stars", 1),   // 流转：获得 1 辉星（固定值，不随升级变化）
    ];

    public Boost() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GaoshouTemporaryDexterityPower.GrantAsync(choiceContext, Owner.Creature,
            DynamicVars.GetRequired<IntVar>("TemporaryDexterity").BaseValue, Owner.Creature, this);

        // 流转（颜色与上一张牌完全不同时触发）：获得 1 辉星（固定值，不随升级变化）。
        if (GaoshouFlowTracker.IsFlowReady(this))
            await PlayerCmd.GainStars(DynamicVars.GetRequired<StarsVar>("Stars").BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        // 升级：1 能量 -> 0（临时敏捷固定 2、流转辉星固定 1）。
        EnergyCost.UpgradeBy(-1);
    }
}
