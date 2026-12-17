using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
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
using STS2RitsuLib.Scaffolding.Content;

using Gaoshou.Powers;

namespace Gaoshou.Cards;

// 止水：技能（普通）。耗 0 能量 1 辉星（升级 0 能量 0 辉星）。
// 获得 1 点临时力量；增幅2(4)。
// 【2026-12-13 削弱】删掉「每回合首次打出时额外获得 1 点临时力量」。
//   连带把 FirstPlayBonus 变量与文案那一行一起移除（原来底板是 1+1=2，删掉之后回到 1；
//   增幅重放给的那 1 层不受影响）。
//   `IsFirstPlayThisTurn()` **留着没删**（暂时无调用点）——它是"本回合首次打出"的唯一可靠判定，
//   将来要回退这条削弱，把它加回 OnPlay 的 grant 即可，不用重写。
// 【2026-10-05 底板调整（已随本次削弱失效，留档）】底板曾由 1 提到 2（= 首次 1 + 额外 1），
//   **斜率保持每弃 1 张 1 层不变**；"第一次打出"的判定句式与状态来源照抄原版「取回 Fetch」。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class StillWater : ModCardTemplate
{
    public GaoshouCardColor CardColor => GaoshouCardColor.Blue;

    private const int BaseEnergyCost = 0;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Common;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/{GetType().Name}.png");

    // 悬浮释义：增幅（词条）、临时力量（能力）。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromKeyword(GaoshouKeyword.Amplify),
        HoverTipFactory.FromPower<GaoshouTemporaryStrengthPower>(),
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Int("AmplifyCount", 2),
        ModCardVars.Int("Strength", 1),
    ];

    public StillWater() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    // 0 能量 1 辉星（升级 0 能量 0 辉星）。
    public override int CanonicalStarCost => 1;

    // 主效果：授予 amount 层临时力量（同步等量力量）。
    private async Task GrantAsync(PlayerChoiceContext choiceContext, int amount)
    {
        if (amount <= 0)
            return;

        await GaoshouTemporaryStrengthPower.GrantAsync(choiceContext, Owner.Creature, amount, Owner.Creature, this);
    }

    // 增幅重放用的主体：固定只给底板 1 层（额外那 1 层只认"本回合第一次打出"）。
    private Task ReplayOnceAsync(PlayerChoiceContext choiceContext)
        => GrantAsync(choiceContext, (int)DynamicVars.GetRequired<IntVar>("Strength").BaseValue);

    /// <summary>
    /// 「本回合第一次打出」的判定（2026-12-13 削弱后**已不再使用**）。
    ///
    /// 留着是为了将来回退方便：判定口径与状态来源**照抄原版「取回 Fetch」**——扫一遍
    /// **本回合已结算**的出牌记录里有没有这张牌自己（实例比较）。战斗历史是全网同步的 ⇒
    /// 多人两端结论一致，不需要我们自建标记（也就没有分歧风险）。
    /// 要恢复"首次打出额外 +1"，只需在 <see cref="OnPlay" /> 里把它加回 <c>grant</c>。
    /// </summary>
    private bool IsFirstPlayThisTurn()
    {
        var history = CombatManager.Instance?.History;
        if (history == null)
            return true;

        foreach (var entry in history.CardPlaysFinished)
        {
            if (entry?.CardPlay == null)
                continue;

            if (!ReferenceEquals(entry.CardPlay.Card, this))
                continue;

            if (entry.HappenedThisTurn(CombatState))
                return false;
        }

        return true;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 【2026-12-13 削弱】不再判"本回合首次打出"，固定只给底板 1 层。
        var grant = (int)DynamicVars.GetRequired<IntVar>("Strength").BaseValue;
        await GrantAsync(choiceContext, grant);

        // 增幅2(4)：弃置最多 N 张牌，每弃 1 张重放一次主体（重放只给 1 层）。
        var amplifyCount = (int)DynamicVars.GetRequired<IntVar>("AmplifyCount").BaseValue;
        await this.AmplifyAsync(choiceContext, amplifyCount, ReplayOnceAsync);
    }

    protected override void OnUpgrade()
    {
        // 升级：辉星→0。
        DynamicVars.GetRequired<IntVar>("AmplifyCount").UpgradeValueBy(2);   // 2 -> 4
        // UpgradeStarCostBy(-1);
    }
}
