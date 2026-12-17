using System.Linq;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using Gaoshou.Powers;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 囤积：技能（普通）。耗 1 能量。保留。
// 获得 3 层囤积（回合结束保留）；奇迹（进入手牌的方式非回合开始时抽牌）：获得 4(6) 层覆甲。
// 【2026-10-05 条件收益】奇迹格挡 3(5) → 5(8)：提高条件满足时的兑现（不改变囤积层数，也不加无条件底板）。
// 【2026-12-10 重做】未升级也获得「保留」；奇迹收益由 5(8) 点格挡改为 4(6) 层覆甲。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class Stockpile : ModCardTemplate
{
    public GaoshouCardColor CardColor => GaoshouCardColor.Blue;

    private const int BaseEnergyCost = 1;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Common;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Retain,
        GaoshouKeyword.Miracle,
    ];

public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/Stockpile.png");

    // 奇迹就绪（进入手牌的方式非"回合开始时抽牌"）时泛橙光。
    protected override bool ShouldGlowGoldInternal => MiracleCounter.IsMiracleGlowReady(this);

    // 悬浮释义：囤积、奇迹（自定义词条，仅释义，不上卡面词条行避免与描述重复）、覆甲（游戏能力）。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromKeyword(GaoshouKeyword.Hoard),
        HoverTipFactory.FromKeyword(GaoshouKeyword.Miracle),
        HoverTipFactory.FromPower<PlatingPower>(),
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Int("Armor", 4),
        ModCardVars.Int("Hoard", 3),
    ];

    public Stockpile() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 获得 3 层囤积（回合结束时保留最多 3 张牌，层数按实际保留数减少）。
        await PowerCmd.Apply<GaoshouHoardPower>(choiceContext, Owner.Creature,
            DynamicVars.GetRequired<IntVar>("Hoard").BaseValue, Owner.Creature, this);

        // 奇迹：非回合开始时抽牌进入手牌才触发 → 获得 4(6) 层覆甲。
        if (MiracleCounter.IsMiracleReady(this))
        {
            await PowerCmd.Apply<PlatingPower>(choiceContext, Owner.Creature,
                DynamicVars.GetRequired<IntVar>("Armor").BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        // 【2026-12-10 重做】保留已改为常驻；升级只提升奇迹收益 4 -> 6。
        DynamicVars.GetRequired<IntVar>("Armor").UpgradeValueBy(2);   // 4 -> 6
    }
}
