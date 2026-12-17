using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Cards.DynamicVars;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using Gaoshou.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 遵循古道：能力（罕见）。耗 2 能量。固有。
// 每当你将要获得临时力量、临时敏捷时：改为获得 1 层力量、敏捷。
// 【2026-12-10 增强】不再消耗辉星（原「消耗 1 辉星」停用，代码在临时力/敏的 GrantAsync 里注释保留）。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class OldWay : ModCardTemplate
{
    private const int BaseEnergyCost = 2;
    private const CardType CardKind = CardType.Power;
    private const CardRarity CardRarityValue = CardRarity.Rare;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Purple;

        protected override IEnumerable<MegaCrit.Sts2.Core.Localization.DynamicVars.DynamicVar> CanonicalVars =>
    [
        // 【2026-12-10 停用】辉星消耗已取消；变量保留以便回调。
        // ModCardVars.Stars("Stars", 1),
        // 两条分支的数值恒等（OldWayPower.GainAmount），但描述里必须各引用自己的变量：
        // 敏捷那条早先借用 {StrengthPower}，一旦两者将来分开调整，卡面就会写错数字。
        ModCardVars.Power<StrengthPower>(1),
        ModCardVars.Power<DexterityPower>(1),
    ];

    // 悬浮释义：力量、敏捷（原版能力可达；临时力敏的模组类泛型在本文件解析失败，暂略）。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<GaoshouTemporaryStrengthPower>(),
        HoverTipFactory.FromPower<GaoshouTemporaryDexterityPower>(),
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>(),
    ];

public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/OldWay.png");

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
    ];

    public OldWay() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<OldWayPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);   // 升级后获得固有
    }
}
