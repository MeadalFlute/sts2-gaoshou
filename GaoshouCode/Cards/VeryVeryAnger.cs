using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Keywords;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 生气气：技能（罕见）。耗 2 能量 0 辉星（升级只加回复量，不降价）。
// 回复 3(5) 点生命，获得 1 层力量（普通力量，非临时）。词条：风暴。消耗。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class VeryVeryAnger : ModCardTemplate
{
    private const int BaseEnergyCost = 2;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Uncommon;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Red;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/VeryVeryAnger.png");

    // 悬浮释义：力量（原生能力）—— 本卡实际给的是普通力量，不是临时力量。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
    ];

    // 词条：风暴（自定义，可悬停显示释义）+ 消耗（游戏原生词条）。
    // 泛光：风暴条件可触发（扣除本卡费用后）。
    protected override bool ShouldGlowGoldInternal =>
        StormGlow.Ready(this, (int)DynamicVars.GetRequired<EnergyVar>("EnergyStorm").BaseValue, 0);

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        GaoshouKeyword.Storm,
        CardKeyword.Exhaust,
    ];

    // 风暴条件图标变量（能量≥2：两个能量图标）、换取的力量层数（原生 StrengthPower 变量）。
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Int("HealGain", 3),
        ModCardVars.Energy("EnergyStorm", 2),
        ModCardVars.Power<StrengthPower>(1),
    ];

    public VeryVeryAnger() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
        // 0 辉星：不覆写 CanonicalStarCost，保持默认“无辉星费用”。
    }

    // 风暴：重放 1。用 OnPlay 内部执行两次代替 BaseReplayCount——
    // 后者依赖 AfterCreated 设置，多人远端克隆不会执行会导致状态分歧。
    // 【2026-12-16 修复】风暴额外那一次必须先播重放动画（PlayReplayAnimAsync）再结算——
    //   此前这里直接内联重写了一遍效果，漏掉了 ReplayWithAnimAsync，导致本卡是唯一
    //   触发风暴时没有重放动画的风暴牌（DualSMG / Impatient / FistOfStupid / Tornado 都走了助手）。
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayOnceAsync(choiceContext);

        // 风暴（红红）：当前能量>=EnergyStorm 才重放（带重放演出）。
        if (Owner.PlayerCombatState!.Energy >= (int)DynamicVars.GetRequired<EnergyVar>("EnergyStorm").BaseValue)
            await this.ReplayWithAnimAsync(choiceContext, ctx => PlayOnceAsync(ctx));
    }

    // 单次打出效果：回复 3(5) 点生命 + 获得 1 层力量（普通力量，非临时；层数由 StrengthPower 变量驱动）。
    private async Task PlayOnceAsync(PlayerChoiceContext choiceContext)
    {
        await CreatureCmd.Heal(Owner.Creature, DynamicVars.GetRequired<IntVar>("HealGain").BaseValue);
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature,
            DynamicVars["StrengthPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.GetRequired<IntVar>("HealGain").UpgradeValueBy(2);   // 回复 3 -> 5
        // 费用保持 2。
    }
}
