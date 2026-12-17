using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 三尖两刃枪：攻击（稀有）。耗 1 能量。对随机敌人造成 6(8) 点伤害；回响：打出后无条件回到手牌。词条：回响、幻影1。
// 【2026-12-04 平衡】单体随机 -> 全体（伤害数值不变）。
// 【2026-12-09 削弱】全体 -> 随机单体（回调）。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class TriPointDoubleEdgedSpear : ModCardTemplate
{
    public GaoshouCardColor CardColor => GaoshouCardColor.Colorless;

    private const int BaseEnergyCost = 1;
    private const CardType CardKind = CardType.Attack;
    private const CardRarity CardRarityValue = CardRarity.Rare;
    private const TargetType CardTarget = TargetType.RandomEnemy;
    private const bool ShowInCardLibrary = true;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/TriPointDoubleEdgedSpear.png");

    // 词条：回响（打出后无条件回到手牌）、幻影（加入一张费用-1消耗的复制品）。
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        GaoshouKeyword.Echo,
        GaoshouKeyword.Phantom,
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        ModCardVars.Int("PhantomCount", 1),   // 幻影n：数量内联写进卡面描述
    ];

    public TriPointDoubleEdgedSpear() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 对随机一名敌人造成伤害。RandomEnemy 目标由游戏选出并放入 cardPlay.Target。
        // ⚠️ 没有合法目标时**绝不能提前 return**：回响（回手）是"出牌后处理"，与是否打成伤害无关，
        //    提前 return 会让牌直接进弃牌堆而不回手（bug report 2026-09-25：无可打击敌人时打该牌不回手 ✗）。
        //    同族正确写法见 TachyonLance：只把"攻击"那一步放进 if，后续效果照常结算 ✓。
        var enemy = cardPlay.Target;
        if (enemy == null)
        {
            var enemies = this.CombatState?.HittableEnemies.ToList() ?? [];
            if (enemies.Count > 0)
                enemy = Owner.RunState.Rng.CombatTargets.NextItem(enemies)!;
        }

        if (enemy != null)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(enemy)
                .Execute(choiceContext);
        }

        // 回响：打出后无条件回到手牌（幻影复制品已移除该词条，故复制品不再回手）。
        // "无条件"= 打成伤害与否都回手（含没有合法目标的情况）。
        // 【2026-12-16 修复】本牌会被引擎连续打出多次（分裂双身「额外出牌」/ 原版「重放」/ 百货战神给生成牌的重放）
        //   时，OnPlay 会被逐次调用（cardPlay.PlayIndex 0..PlayCount-1）。原版在每次额外打出的**开头**先
        //   `NCard.FindOnTable(card)` 再播 `AnimMultiCardPlay()`；若第一次打出就把牌塞回手牌，牌节点已离开
        //   出牌区（被放进手牌 holder），第二次打出的重放动画就播在了手牌位置上（表现为"丢失重放动画"）。
        //   ⇒ 回响只在本次出牌序列的**最后一次**（PlayIndex == PlayCount-1）才回手：中间的每一次打出牌都留在
        //     出牌区，引擎照常找到节点播重放动画；单次打出（PlayCount==1）时行为与原来完全一致 ✓
        if (Keywords.Contains(GaoshouKeyword.Echo) && cardPlay.PlayIndex >= cardPlay.PlayCount - 1)
            await CardPileCmd.Add(this, PileType.Hand, CardPilePosition.Top, this, false);

        // 幻影：复制品由 PhantomSingleton（Keywords\Phantom.cs）统一生成，数量取自 PhantomCount，无需在此实现。
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2);   // 6 -> 8
    }
}
