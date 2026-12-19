using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using Gaoshou.Powers;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 架势：技能（罕见）。耗 1 能量。获得 2 点临时敏捷；获得 2 辉星；下回合获得 2(3) 辉星。
// 历史：2026-12-04 辉星由「下回合获得」改为「立即获得」；2026-12-09 / 12-10 调整过升级增量。
// 【2026-12-15 平衡（1.4.24）】改为「立即 2 辉星 + 下回合 2(3) 辉星」：
//   * 立即获得的辉星固定 2（不再随升级变化）；
//   * 下回合的辉星走原版 StarNextTurnPower，基础 2、升级 +1 -> 3；
//   * 临时敏捷保持 2、费用保持 1。
// 【2026-12-18 平衡（1.4.27）】
//   * 立即获得的辉星 2 -> 1
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class Stance : ModCardTemplate
{
    private const int BaseEnergyCost = 1;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Uncommon;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Blue;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/{GetType().Name}.png");

    // 悬浮释义：临时敏捷（自定义）。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<GaoshouTemporaryDexterityPower>(),
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Stars("Stars", 1),               // 立即获得的 1 辉星（固定值，不随升级变化）
        ModCardVars.Power<StarNextTurnPower>(2m),    // 下回合获得的 2(3) 辉星
        ModCardVars.Int("TempDexterity", 2),
    ];

    public Stance() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 获得 2 层临时敏捷（同步敏捷）。
        await GaoshouTemporaryDexterityPower.GrantAsync(choiceContext, Owner.Creature,
            DynamicVars.GetRequired<IntVar>("TempDexterity").BaseValue, Owner.Creature, this);

        // 立即获得 2 辉星。
        await PlayerCmd.GainStars(DynamicVars.GetRequired<StarsVar>("Stars").BaseValue, Owner);

        // 下回合开始获得 2(3) 辉星（原版能力）。
        await PowerCmd.Apply<StarNextTurnPower>(choiceContext, Owner.Creature,
            DynamicVars["StarNextTurnPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["StarNextTurnPower"].UpgradeValueBy(1m);   // 下回合辉星 2 -> 3
    }
}
