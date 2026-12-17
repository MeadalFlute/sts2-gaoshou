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
using STS2RitsuLib.Keywords;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 寸劲：技能（罕见）。耗 2 能量（无升级费用变化）。
// 获得 2 点临时力量；流转：获得 3 能量。消耗（升级后移除消耗）。
//
// 【2026-12-14 重做（1.4.22）】按用户口径重做：
//   * 流转能量维持 3（用户先误写成 2，随后更正为 3）；
//   * 升级效果改为「移除消耗」（1.4.20 的升级是临时力量 2 -> 4）；
//   * 未升级版本保留「消耗」，临时力量固定 2 点、不再随升级增加。
//   改前版本整份备份：backups/code-before-1.4.22-20261214/OneinchPunch.cs.txt
//   （要回退就把那份 `.txt` 覆盖回本文件并去掉 `.txt` 后缀，再把 OnUpgrade 换回 TemporaryStrength +2。）
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class OneinchPunch : ModCardTemplate
{
    private const int BaseEnergyCost = 2;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Uncommon;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Red;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/OneinchPunch.png");

    // 流转就绪（颜色与上一张牌完全不同）时泛橙光。
    protected override bool ShouldGlowGoldInternal => GaoshouFlowTracker.IsFlowGlowReady(this);

    // 悬浮释义：临时力量（能力）。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<GaoshouTemporaryStrengthPower>(),
    ];

    // 词条：流转 + 消耗（升级后移除消耗，见 OnUpgrade）。
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        GaoshouKeyword.Flow,
        CardKeyword.Exhaust,
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Int("TemporaryStrength", 2),
        ModCardVars.Energy("Energy", 3),
    ];

    public OneinchPunch() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GaoshouTemporaryStrengthPower.GrantAsync(choiceContext, Owner.Creature,
            DynamicVars.GetRequired<IntVar>("TemporaryStrength").BaseValue, Owner.Creature, this);

        // 流转（颜色与上一张牌完全不同时触发）：获得 3 能量。
        if (GaoshouFlowTracker.IsFlowReady(this))
            await PlayerCmd.GainEnergy(DynamicVars.GetRequired<EnergyVar>("Energy").BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        // 【2026-12-14 重做】升级只移除「消耗」；临时力量不再随升级增加（固定 2 点）。
        RemoveKeyword(CardKeyword.Exhaust);
    }
}
