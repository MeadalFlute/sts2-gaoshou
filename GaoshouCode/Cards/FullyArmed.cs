using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using Gaoshou.Powers;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Cards.FreePlay;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 全副武装：技能（稀有）。耗 0 能量 2 辉星（升级后 1 辉星）。
// 附赠 1（抽到时额外抽 1 张）；你可以保留最多 10 点格挡至下一回合，并将一张本牌复制品加入抽牌堆。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class FullyArmed : ModCardTemplate
{
    private const int BaseEnergyCost = 0;
    private const CardType CardKind = CardType.Power;
    private const CardRarity CardRarityValue = CardRarity.Rare;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Blue;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/FullyArmed.png");

    // 悬浮释义：全副武装（至多保留格挡）。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<GaoshouRetainBlockPower>(),
    ];

    // 词条：附赠（抽到这张牌时额外抽 n 张，n = 动态变量 Bonus）。
    // 机制**不在本文件**：由词条规则 Keywords\BonusDrawRule.cs 统一驱动（2026-10-06 整理为关键词）。
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        GaoshouKeyword.Bonus,
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Int("Blur", 10),
        ModCardVars.Int("Bonus", 1),   // 附赠 1：抽到时额外抽 1 张
    ];

    public override int CanonicalStarCost => 2;

    public FullyArmed() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 获得 10 层"全副武装"：下次回合开始最多保留等量格挡。
        await PowerCmd.Apply<GaoshouRetainBlockPower>(choiceContext, Owner.Creature,
            DynamicVars.GetRequired<IntVar>("Blur").BaseValue, Owner.Creature, this);

        // 复制品加入**抽牌堆**（随机位置；用 PreviewCardPileAdd 让玩家看到它进了哪个牌堆）。
        var copy = CreateClone();
        InheritFreePlay(copy);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Draw, Owner, CardPilePosition.Random));
    }

    /// <summary>
    /// 让复制品继承本体的"免费打出"状态（只看**卡本身**的费用，不看这一次出牌是否被自动打出）。
    ///
    /// 为什么克隆不够：免费在本作里有两种落法，都会在"时间"上掉链子 ——
    /// 1. 费用被压到 0（<c>SetToFreeThisTurn()</c> / <c>SetUntilPlayed(0)</c>）：
    ///    克隆确实复制到了费用修正，但"本回合"那种在回合末就被 <c>EndOfTurnCleanup</c> 清掉，
    ///    复制品在抽牌堆里躺到下回合抽到就已经不免费了（玩家实测："有时"继承、"有时"不继承）。
    /// 2. 次级资源（辉星）免费标记：<c>MarkCardFreeNextPlay</c> 只是 RitsuLib 的注册表标记，
    ///    **不改能量费用**（见下），克隆虽会带走它，但同样只有"本回合"有效期。
    ///
    /// ⚠️ 自动打出（十三幺等）**故意不继承**：那是"这一次出牌"的免费，不是这张牌的状态；
    /// 复制品是一张新牌，没理由跟着免一次。
    ///
    /// 所以这里按卡实例的状态补成"**直到打出**免费"：复制品进抽牌堆后，无论本回合还是以后抽到都能免费打出。
    /// </summary>
    private void InheritFreePlay(CardModel copy)
    {
        // 能量费用被压到 0（Canonical > 0 排除"本来就不要能量"的牌，免得白加修正）。
        var freeEnergy = EnergyCost.GetWithModifiers(CostModifiers.Local) == 0 && EnergyCost.Canonical > 0;
        // 辉星费用被压到 0（BaseStarCost > 0 同理）。
        var freeStars = CurrentStarCost == 0 && BaseStarCost > 0;
        // RitsuLib 的"下一次打出免费"标记（只作用于次级资源结算，见 MarkCardFreeNextPlay 说明）。
        var freeByBinding = FreePlayBindingRegistry.IsCardFreeForUpcomingPlay(this);

        if (!freeEnergy && !freeStars && !freeByBinding)
            return;

        if (freeEnergy || freeByBinding)
            copy.EnergyCost.SetUntilPlayed(0);

        if (freeStars || freeByBinding)
            copy.SetStarCostUntilPlayed(0);

        if (freeByBinding)
            FreePlayBindingRegistry.MarkCardFreeNextPlay(copy);
    }

    protected override void OnUpgrade()
    {
        UpgradeStarCostBy(-1);   // 辉星 2 -> 1；保留格挡不变
    }
}
