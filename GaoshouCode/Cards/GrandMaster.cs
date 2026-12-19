using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using Gaoshou.Powers;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 武学宗师：能力（罕见）。紫色。耗 2（升级 1）能量（无辉星费用）。
// 你每回合打出的第 1 张【流转】或【奇迹】牌固定触发其流转/奇迹效果，且打出后回到手牌。
// 叠加：能力可叠加，层数 N = 每回合前 N 张【流转】/【奇迹】牌都获得此效果。
// 【2026-12-19 重做（1.4.28）】原效果「每当你触发流转后获得 1（2）层临时力量」整体替换；
//   颜色 红 -> 紫；费用 1 能量 1 辉星 -> 2（1）能量。
// 【2026-12-19 调整（1.4.29）】计数口径从「前 N 张任意牌」改为「前 N 张【流转】/【奇迹】牌」
//   （见 Keywords/GrandMasterTracker.cs；能力图标计数器显示 剩余/层数）。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class GrandMaster : ModCardTemplate
{
    private const int BaseEnergyCost = 2;
    private const CardType CardKind = CardType.Power;
    private const CardRarity CardRarityValue = CardRarity.Uncommon;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Purple;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/{GetType().Name}.png");

    // 悬浮释义：流转、奇迹（词条）、武学宗师（本卡施加的能力）。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromKeyword(GaoshouKeyword.Flow),
        HoverTipFactory.FromKeyword(GaoshouKeyword.Miracle),
        HoverTipFactory.FromPower<GrandMasterPower>(),
    ];

    public GrandMaster() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    // 每回合前 N 张【流转】/【奇迹】牌（N = 能力层数；卡面显示 1）。
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Power<GrandMasterPower>(1m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 施加能力：每回合前 N 张【流转】/【奇迹】牌固定触发流转/奇迹，且打出后放回手牌。
        await PowerCmd.Apply<GrandMasterPower>(choiceContext, Owner.Creature,
            DynamicVars["GrandMasterPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);   // 2 -> 1
    }
}
