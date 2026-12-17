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

// 气势：技能（普通）。耗 0 能量。获得 2 点临时敏捷。升级后额外获得 1 辉星。
// 词条：**奇巧**（Sly）。
// 历史：2026-10-20 追加「打出后获得 1 辉星」；2026-12-09 削弱为 1（0）费、临时敏捷固定 2。
// 【2026-12-15 平衡（1.4.24）】改回 0 费（升级不再降费）；辉星改为**仅升级获得 1 点**
//   （未升级：0 费 / 2 临时敏捷；升级：0 费 / 2 临时敏捷 / 获得 1 辉星）。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class Boost : ModCardTemplate
{
    private const int BaseEnergyCost = 0;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Common;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Red;

    // 悬浮释义：临时敏捷。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<GaoshouTemporaryDexterityPower>(),
    ];

    // 奇巧（Sly）：只追加这个词条（行为由原版引擎处理，这里不用写任何逻辑）。
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Sly,
    ];

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/Boost.png");

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Int("TemporaryDexterity", 2),
        ModCardVars.Stars("Stars", 1),   // 升级后获得的 1 辉星（未升级不获得，卡面用 IfUpgraded 条件显示）
    ];

    public Boost() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GaoshouTemporaryDexterityPower.GrantAsync(choiceContext, Owner.Creature,
            DynamicVars.GetRequired<IntVar>("TemporaryDexterity").BaseValue, Owner.Creature, this);

        // 仅升级后：获得 1 辉星（固定值）。
        if (IsUpgraded)
            await PlayerCmd.GainStars(DynamicVars.GetRequired<StarsVar>("Stars").BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        // 升级效果 = 追加「获得 1 辉星」（见 OnPlay）；费用保持 0、临时敏捷保持 2。
    }
}
