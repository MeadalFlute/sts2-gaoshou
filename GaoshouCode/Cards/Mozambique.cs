using System.Linq;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 莫桑比克：攻击（罕见）。耗 2 能量。
// 若目标有易伤：造成 15 点伤害，**该敌人身上每有 1 层易伤再额外造成 1 点**。然后施加 1 层易伤。幻影 1(2) 次。
// 【2026-12-13 增强】伤害由固定 15 改成 15 + 目标当前易伤层数 × PerVulnerable（=1）。
//   层数取**打出前**的值：判定 → 算伤害 → 打伤害 → 才施加这 1 层，所以本次自己给的易伤不算进本次伤害。
//   所有数字都走变量（Damage / PerVulnerable / VulnerablePower / PhantomCount），便于 Loadout 调试。
// 【2026-12-09 重做 v2】判定与施加解耦：无论目标是否已有易伤都会施加 1 层（升级只加幻影次数）。
//   本体负责铺易伤，幻影复制品（费用-1）负责收割。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class Mozambique : ModCardTemplate
{
    private const int BaseEnergyCost = 2;
    private const CardType CardKind = CardType.Attack;
    private const CardRarity CardRarityValue = CardRarity.Uncommon;
    private const TargetType CardTarget = TargetType.AnyEnemy;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.RedPurple;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/{GetType().Name}.png");

    // 悬浮释义：幻影（自定义词条）、易伤（游戏能力）。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromKeyword(GaoshouKeyword.Phantom),
        HoverTipFactory.FromPower<VulnerablePower>(),
    ];

    // 幻影（数量由 PhantomCount 内联写进描述；幻影复制品把它归零后该行自动隐藏）。
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        GaoshouKeyword.Phantom,
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(15m, ValueProp.Move),
        // 每 1 层易伤额外造成的伤害（2026-12-13 增强）。
        ModCardVars.Int("PerVulnerable", 1),
        ModCardVars.Power<VulnerablePower>(1),
        ModCardVars.Int("PhantomCount", 1),
    ];

    public Mozambique() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var enemy = cardPlay.Target;

        // 先按打出前的状态判定：目标已有易伤才造成伤害。
        // 判定必须早于下面的施加，否则自己刚给的易伤会让自己必定触发。
        var vulnerable = enemy.Powers.OfType<VulnerablePower>().Sum(p => p.Amount);
        if (vulnerable > 0)
        {
            // 伤害 = 基础伤害 + 当前易伤层数 × 每层加成（层数取打出前的值）。
            var per = DynamicVars.GetRequired<IntVar>("PerVulnerable").BaseValue;
            var damage = DynamicVars.Damage.BaseValue + vulnerable * per;

            await DamageCmd.Attack(damage)
                .FromCard(this, cardPlay)
                .Targeting(enemy)
                .Execute(choiceContext);
        }

        // 无论是否造成伤害，都施加 1 层易伤（为后续牌/幻影复制品铺路）。
        await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy,
            DynamicVars.GetRequired<PowerVar<VulnerablePower>>("VulnerablePower").BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        // 升级：伤害与易伤层数不变，只把幻影次数 1 -> 2（多一张费用-1 的复制品）。
        DynamicVars.GetRequired<IntVar>("PhantomCount").UpgradeValueBy(1);
    }
}