using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 伺机待发：技能（罕见）。耗 1 能量。下回合开始时获得 1(2) 能量、1(2) 辉星、抽 2(3) 张牌。限制、消耗。
//
// 【2026-12-13 重做】升级效果由「移除消耗」改为「移除限制」：
//   * 限制（LimitedPlayRule）现在改成**每回合全局 1 张**，升级后不受门控才有价值；
//   * 消耗保留 ⇒ 升级版仍是"一次性爆发"，但不再占用当回合的限制额度；
//   * 升级同时把三项数值各 +1（能量 1→2、辉星 1→2、抽牌 2→3），与卡面 1(2)/1(2)/2(3) 对齐。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class WaitingforChance : ModCardTemplate
{
    private const int BaseEnergyCost = 1;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Uncommon;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Blue;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/WaitingforChance.png");

    // 能量/辉星图标变量（描述用 {Energy:energyIcons()}、{Stars:starIcons()}）。
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Int("Cards", 2),
        ModCardVars.Energy("Energy", 1),
        ModCardVars.Stars("Stars", 1),
    ];

    // 限制 + 消耗：升级后**移除限制**（消耗保留）。
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Exhaust,
        GaoshouKeyword.Limited,
    ];

    public WaitingforChance() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 下回合效果与卡面共用变量，全部使用游戏原生能力。
        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature,
            DynamicVars.GetRequired<EnergyVar>("Energy").BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<StarNextTurnPower>(choiceContext, Owner.Creature,
            DynamicVars.GetRequired<StarsVar>("Stars").BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<DrawCardsNextTurnPower>(choiceContext, Owner.Creature,
            DynamicVars.GetRequired<IntVar>("Cards").BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        // 【2026-12-13 重做】升级改为移除「限制」（消耗保留），并把三项数值各 +1。
        RemoveKeyword(GaoshouKeyword.Limited);
        DynamicVars.GetRequired<EnergyVar>("Energy").UpgradeValueBy(1);    // 1 -> 2
        DynamicVars.GetRequired<StarsVar>("Stars").UpgradeValueBy(1);      // 1 -> 2
        DynamicVars.GetRequired<IntVar>("Cards").UpgradeValueBy(1);        // 2 -> 3
    }
}
