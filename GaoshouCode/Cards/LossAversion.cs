using System.Linq;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using Gaoshou.Powers;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 损失规避：技能（稀有）。耗 2 能量（0 辉星）。消耗。
// 获得 1(3) 层临时敏捷；选择任意张手牌，变化为硬纸板（**恒定非升级版**，与本牌是否升级无关）。
// 【2026-12-09 重做】升级由「费用 2 -> 0」改为「临时敏捷 1 -> 3」；变化结果由硬纸板+ 改为硬纸板。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class LossAversion : ModCardTemplate
{
    private const int BaseEnergyCost = 2;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Rare;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Blue;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/LossAversion.png");

    // 悬浮释义：临时敏捷（自定义）、硬纸板（变化）。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<GaoshouTemporaryDexterityPower>(),
        HoverTipFactory.FromCard<Cardboard>(),
        HoverTipFactory.Static(MegaCrit.Sts2.Core.HoverTips.StaticHoverTip.Transform),
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Int("TempDex", 1),
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Exhaust,
    ];

    public LossAversion() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 先获得 1(3) 层临时敏捷（即使手牌为空也照常结算）。
        await GaoshouTemporaryDexterityPower.GrantAsync(choiceContext, Owner.Creature,
            DynamicVars.GetRequired<IntVar>("TempDex").BaseValue, Owner.Creature, this);

        // 选择任意张手牌（0 ~ 手牌数）。
        var hand = PileType.Hand.GetPile(Owner)?.Cards.ToList() ?? [];
        if (hand.Count == 0)
            return;
        var chosen = await CardSelectCmd.FromHand(choiceContext, Owner,
            new CardSelectorPrefs(new LocString("cards", "GAOSHOU_LOSS_AVERSION_PROMPT"), 0, hand.Count),
            null, this);
        foreach (var card in chosen)
        {
            var cardboard = Owner.Creature.CombatState?.CreateCard(ModelDb.Card<Cardboard>(), Owner);
            if (cardboard == null)
                continue;
            // 恒定为普通「硬纸板」（不升级），与本牌是否升级无关。
            await CardCmd.Transform(card, cardboard);
        }
    }

    protected override void OnUpgrade()
    {
        // 升级：临时敏捷 1 -> 3（费用保持 2，变化结果不随升级变化）。
        DynamicVars.GetRequired<IntVar>("TempDex").UpgradeValueBy(2);
    }
}