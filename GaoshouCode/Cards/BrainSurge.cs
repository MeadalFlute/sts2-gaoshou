using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 脑力激荡（普通）：1 能量 0 星辉。
// 丢弃 1 张牌，从弃牌堆选择 2 张牌加入手牌。
// 词条：幻影1、限制、消耗 —— 限制/消耗由 CanonicalKeywords 声明后自动追加词条行；幻影数量用 PhantomCount 写进描述。
// 升级：费用 1 -> 0。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class BrainSurge : ModCardTemplate
{
    private const int BaseEnergyCost = 1;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Common;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Red;

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/{GetType().Name}.png");

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        GaoshouKeyword.Phantom,
        GaoshouKeyword.Limited,
        CardKeyword.Exhaust,
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Int("DiscardCount", 1),   // 先弃几张
        ModCardVars.Int("PickCount", 2),      // 再从弃牌堆取几张
        ModCardVars.Int("PhantomCount", 1),   // 幻影n：数量内联写进卡面描述
    ];

    public BrainSurge() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
        // 0 辉星：不覆写 CanonicalStarCost。
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var player = Owner!;

        // 1) 先丢弃 1 张手牌。走 CardCmd.Discard（而非直接搬牌堆），这样"被丢弃时"的效果（Sly 等）照常触发。
        var discardCount = DynamicVars.GetRequired<IntVar>("DiscardCount").IntValue;
        if (discardCount > 0 && PileType.Hand.GetPile(player).Cards.Count != 0)
        {
            var discardPrefs = new CardSelectorPrefs(
                new LocString("cards", "GAOSHOU_BRAIN_SURGE_DISCARD_PROMPT"), discardCount, discardCount);
            // 【2026-10-15 BUG 修复】原来用的是通用的 `CardSelectCmd.FromHand` ⇒ 它**不会**设置
            //   `prefs.ShouldGlowGold`，于是选牌界面上「奇巧（Sly）」牌（如醉拳）的**金色高光指示器不亮** ✗。
            //   原版只有 `CardSelectCmd.FromHandForDiscard` 会注入那条谓词（CardSelectCmd.cs:883-896：
            //   `ShouldGlowGold = c => c.IsSlyThisTurn && (可打出 || 只差资源)）⇒ 改用原版这个弃牌专用入口 ✓
            //   与「增幅」的修法完全一致（见 Keywords/GaoshouKeywordMechanics.cs:62-70 的踩坑记录：
            //   绝不自己注入 glow 委托 —— 那会被 MonoMod JIT hook 拒绝）。
            var toDiscard = (await CardSelectCmd.FromHandForDiscard(choiceContext, player, discardPrefs, null, this)).ToList();
            // 弃置：去重 + 只弃置**此刻仍在手牌里**的牌（与增幅的实现同款防御：返回异常时不会重复弃置造成"卡牌复制"假象）
            foreach (var card in toDiscard.Distinct())
            {
                if (card.Pile?.Type != PileType.Hand)
                    continue;

                await CardCmd.Discard(choiceContext, card);
            }
        }

        // 2) 从弃牌堆选择**最多** 2 张牌加入手牌（刚弃掉的那张此时也在弃牌堆里，可以被选回）。
        var discardPile = PileType.Discard.GetPile(player);
        var available = discardPile.Cards.Count;
        if (available == 0)
            return;

        // "最多 N 张" → min=0 / max=N：引擎在 min != max 时要求手动确认，选够就能确认，一张不拿也算确认。
        var pickCount = System.Math.Min(DynamicVars.GetRequired<IntVar>("PickCount").IntValue, available);
        var pickPrefs = new CardSelectorPrefs(
            new LocString("cards", "GAOSHOU_BRAIN_SURGE_PICK_PROMPT"), 0, pickCount);
        // [2026-09-30 双版本兼容] 原本这里传显式 null 过滤器（5 参重载）。当前安装的 0.111.0 里
        // 该 5 参重载参数可空、内部判空（null = 整堆不过滤）；但另一个要兼容的版本分支里它
        // 参数不可空、直接 pile.Cards.Where(filter)（CardSelectCmd.cs:380/390），
        // 在那个版本上会抛 ArgumentNullException 导致选牌失败。
        // 改用 4 参重载：它在两棵树里都存在，实现都是 FromCombatPile(..., (CardModel _) => true)，
        // 语义与原先传 null 完全相同（原版 Graveblast.cs:31 也是用 4 参这个形态）。
        var picked = (await CardSelectCmd.FromCombatPile(choiceContext, discardPile, player, pickPrefs)).ToList();
        if (picked.Count != 0)
            await CardPileCmd.Add(picked, PileType.Hand);
    }

    /// <summary>升级：费用 1 -> 0。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }

    /* ===== 历史实现（保留备查）=====
     * 2026-09-18 版：抽 2 张牌，然后选择 1 张手牌放回抽牌堆顶部（升级：移除「消耗」）。
     *     await CardPileCmd.Draw(choiceContext, drawCount, player);
     *     var prefs = new CardSelectorPrefs(prompt, 1, 1);
     *     var chosen = await CardSelectCmd.FromHand(choiceContext, player, prefs, null, this);
     *     foreach (var card in chosen)
     *         await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top);
     *
     * 更早版本：查看抽牌堆顶部 2 张，选择 1 张加入手牌，其余丢弃
     *     （ModCardVars.Int("LookCount", 2) / ModCardVars.Int("PickCount", 1)，
     *       FromCombatPile + top.Contains 过滤，选中入手、其余弃置）。
     */
}
