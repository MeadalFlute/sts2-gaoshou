using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.CardPools;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 新视野：1 能量、0 辉星。升级后可以改为交换手牌和弃牌堆。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class NewPerspective : ModCardTemplate
{
    private const int BaseEnergyCost = 1;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Rare;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Blue;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/{GetType().Name}.png");

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Exhaust,
        GaoshouKeyword.Limited,
    ];

    public NewPerspective() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var source = PileType.Draw;
        if (IsUpgraded)
        {
            // Knowledge Demon uses this same chooser. The list order is also the multiplayer choice index.
            var combat = Owner.Creature.CombatState;
            if (combat == null) return;
            var draw = combat.CreateCard<PerspectiveDrawOption>(Owner);
            var discard = combat.CreateCard<PerspectiveDiscardOption>(Owner);
            var picked = await CardSelectCmd.FromChooseACardScreen(choiceContext, [draw, discard], Owner);
            if (picked == discard) source = PileType.Discard;
            else if (picked != draw) return;
        }

        var hand = PileType.Hand.GetPile(Owner).Cards.Where(card => card != this).ToArray();
        // Keep excess cards in their original pile. CardPileCmd would otherwise send them to discard.
        var incoming = source.GetPile(Owner).Cards.Take(CardPile.MaxCardsInHand).ToArray();
        if (hand.Length > 0) await CardPileCmd.Add(hand, source, CardPilePosition.Bottom);
        if (incoming.Length > 0) await CardPileCmd.Add(incoming, PileType.Hand, CardPilePosition.Bottom);
    }
}

public abstract class PerspectiveOption() : ModCardTemplate(-1, CardType.Skill, CardRarity.Token, TargetType.None, false)
{
    public override bool CanBeGeneratedInCombat => false;
    public override int MaxUpgradeLevel => 0;
    public override CardAssetProfile AssetProfile => new(PortraitPath: $"{Entry.ResPath}/images/cards/NewPerspective.png");
}

[RegisterCard(typeof(TokenCardPool))]
public sealed class PerspectiveDrawOption : PerspectiveOption;

[RegisterCard(typeof(TokenCardPool))]
public sealed class PerspectiveDiscardOption : PerspectiveOption;
