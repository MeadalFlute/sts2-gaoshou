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

// 气势：技能（普通）。耗 0 能量。获得 2(3) 点临时敏捷。
// 词条：**奇巧**（2026-10-12 平衡调整追加；效果数值不变）。
// 2026-10-20 平衡调整：追加「打出后获得 1 辉星」（固定值，不随升级变化）。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class Boost : ModCardTemplate
{
    private const int BaseEnergyCost = 0;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Common;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Red;

    // 悬浮释义：临时敏捷。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<GaoshouTemporaryDexterityPower>(),
    ];

    // 奇巧（Sly）：2026-10-12 平衡调整 —— **只追加这个词条**，
    // 0 费 / 获得 2(3) 点临时敏捷等其余效果一律不变 ✓（奇巧的行为由原版引擎处理，这里不用写任何逻辑）。
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Sly,
    ];

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/Boost.png");

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Int("TemporaryDexterity", 2),
        ModCardVars.Stars("Stars", 1),   // 2026-10-20：打出后获得 1 辉星（固定值，无升级项）
    ];

    public Boost() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GaoshouTemporaryDexterityPower.GrantAsync(choiceContext, Owner.Creature,
            DynamicVars.GetRequired<IntVar>("TemporaryDexterity").BaseValue, Owner.Creature, this);

        // 2026-10-20：追加获得 1 辉星（固定值，不随升级变化）。
        await PlayerCmd.GainStars(DynamicVars.GetRequired<StarsVar>("Stars").BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.GetRequired<IntVar>("TemporaryDexterity").UpgradeValueBy(1);   // 2 -> 3
    }
}