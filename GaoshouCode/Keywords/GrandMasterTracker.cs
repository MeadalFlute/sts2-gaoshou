using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using Gaoshou.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Models;

namespace Gaoshou.Keywords;

// 武学宗师（能力）的强制触发登记表。
//
// 规则（2026-12-19 重做，1.4.28；同日 1.4.29 调整计数口径）：
//   持有者每回合打出的前 N 张【流转】或【奇迹】牌（N = 能力层数）固定触发其流转/奇迹效果；
//   这些牌打出后放回手牌（去向由 GrandMasterPower.ModifyCardPlayResultLocation 改成 Hand）。
//
// 计数口径（1.4.29）：只统计「带【流转】或【奇迹】词条的牌」——不带这两个词条的牌不占名额。
//   例：N=1 时，本回合先打出一张普通攻击，再打出一张流转牌 ⇒ 这张流转牌仍然固定触发并回手。
//   统计来源仍是原版战斗历史 CardPlaysStarted，且只数 PlayIndex == 0：
//   重放 / 分裂双身对同一张牌的多次结算只算「打出 1 张牌」。
//
// 【为什么是「登记表 + 战斗历史」而不是自己按回合计数】
//   * IsFlowReady / IsMiracleReady 是静态方法，卡牌 OnPlay 与各种 AfterCardPlayed 能力（枪斗术/剑舞/奇迹计数…）
//     都直接调它们 ⇒ 需要一份「当前这张牌被强制触发」的共享标记（_forcedCards）。
//   * 「本回合已打出几张流转/奇迹牌」直接读原版战斗历史 CardPlaysStarted（与 NostalgiaPower 同款）：
//       - ModifyCardPlayResultLocation 在所有 BeforeCardPlayed 之前、且早于本张牌的 CardPlayStarted 写入，
//         所以这里数到的正好是「本张牌之前打出的流转/奇迹牌数」；不需要维护计数器，也不会因为能力中途才打出而漏算本回合之前的牌；
//       - 只数 PlayIndex == 0 的条目：重放 / 分裂双身对同一张牌的多次结算只算「打出 1 张牌」。
//   * 标记生命周期：ModifyCardPlayResultLocation 登记 → 整段出牌（BeforeCardPlayed / OnPlay / AfterCardPlayed）
//     都能读到 → AfterCardPlayedLate（所有 AfterCardPlayed 之后）且是本次出牌序列最后一次时移除；
//     回合结束 / 战斗开始再兜底清一次（防中途异常退出残留）。
//   * 图标计数器的「剩余/层数」显示（GrandMasterPower.DisplayAmount + Patches/PowerAmountFractionPatch）
//     复用同一个 CountFlowOrMiraclePlayedThisTurn：剩余 = 层数 - 本回合已打出的流转/奇迹牌数。
[RegisterSingleton]
public sealed class GrandMasterTracker : HookedSingletonModel
{
    public override bool ShouldReceiveCombatHooks => true;

    // 当前正在被打出、且被武学宗师强制触发流转/奇迹的牌。
    // static：IsForced 是静态查询（从 IsFlowReady / IsMiracleReady 调用），按卡牌实例区分玩家。
    private static readonly HashSet<CardModel> _forcedCards = new();

    public GrandMasterTracker() : base(HookedSingletonModel.HookType.Combat)
    {
    }

    public override Task BeforeCombatStart()
    {
        _forcedCards.Clear();
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        _forcedCards.Clear();
        return Task.CompletedTask;
    }

    // 战斗结束兜底：多段出牌在第一段就把战斗打完时，原版会跳过后续段，最后一次 AfterCardPlayedLate 不会执行，
    // 静态表会残留旧牌实例直到下一场战斗。这里在战斗结束时立刻清掉。
    public override Task AfterCombatEnd(CombatRoom room)
    {
        _forcedCards.Clear();
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayedLate(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 多段结算（重放/分裂双身）时 PlayIndex 0..PlayCount-1 都会走 AfterCardPlayedLate；
        // 只在最后一次移除标记，保证中间每次结算都还能读到「强制触发」。
        // 若本次出牌已把战斗打完（IsOverOrEnding），后续段会被原版跳过，这里也一并移除。
        if (cardPlay.IsLastInSeries || CombatManager.Instance?.IsOverOrEnding == true)
            _forcedCards.Remove(cardPlay.Card);
        return Task.CompletedTask;
    }

    /// <summary>这张牌本次打出是否正被武学宗师强制触发【流转】/【奇迹】。</summary>
    public static bool IsForced(CardModel? card)
    {
        return card != null && _forcedCards.Contains(card);
    }

    /// <summary>这张牌是否带【流转】或【奇迹】词条（武学宗师只对这类牌计数并强制触发）。</summary>
    public static bool IsFlowOrMiracleCard(CardModel? card)
    {
        return card != null
            && (card.Keywords.Contains(GaoshouKeyword.Flow) || card.Keywords.Contains(GaoshouKeyword.Miracle));
    }

    /// <summary>
    /// 本回合（截至当前时刻）该玩家已打出的【流转】/【奇迹】牌数量。
    ///   * 只数 PlayIndex == 0 的条目：重放 / 分裂双身对同一张牌的多次结算只算「打出 1 张牌」。
    ///   * CardPlayStarted 在 BeforeCardPlayed 之后、OnPlay 之前写入：
    ///       - 在 ModifyCardPlayResultLocation（TryForceTrigger）里调用时**不含**当前这张；
    ///       - 在 AfterCardPlayed 及之后调用时**已含**当前这张。
    /// </summary>
    public static int CountFlowOrMiraclePlayedThisTurn(Player? player)
    {
        var combatState = player?.Creature?.CombatState;
        if (player == null || combatState == null)
            return 0;
        var history = CombatManager.Instance?.History;
        if (history == null)
            return 0;
        return history.CardPlaysStarted.Count(e =>
            e.HappenedThisTurn(combatState)
            && e.CardPlay.Player == player
            && e.CardPlay.PlayIndex == 0
            && IsFlowOrMiracleCard(e.CardPlay.Card));
    }

    /// <summary>
    /// 打出结算前调用（见 GrandMasterPower.ModifyCardPlayResultLocation）：
    /// 若这是持有者本回合打出的前 stacks 张【流转】/【奇迹】牌之一，
    /// 则登记为强制触发牌并返回 true（返回 false 时既不登记也不改去向）。
    /// 注意：不带这两个词条的牌不占名额，也不会被登记（它本来就无法触发流转/奇迹）。
    /// </summary>
    public static bool TryForceTrigger(CardModel? card, int stacks)
    {
        if (card == null || stacks <= 0)
            return false;
        if (!IsFlowOrMiracleCard(card))
            return false;

        var owner = card.Owner;
        if (owner == null)
            return false;

        if (CountFlowOrMiraclePlayedThisTurn(owner) >= stacks)
            return false;

        _forcedCards.Add(card);
        return true;
    }

    /// <summary>
    /// 手牌预览：这张牌此刻若被打出，是否会被武学宗师强制触发【流转】/【奇迹】（并回手）。
    /// 条件：带流转/奇迹词条 + 持有者身上有武学宗师能力 + 本回合剩余名额 > 0（与 TryForceTrigger 判定一致）。
    /// 用于手牌黄色高光与右上角武学宗师图标（见 Patches/GrandMasterGlowGatePatch、GrandMasterHandBadgePatch）。
    /// </summary>
    public static bool WouldForceInHand(CardModel? card)
    {
        if (!IsFlowOrMiracleCard(card))
            return false;
        var owner = card!.Owner;
        if (owner == null)
            return false;
        var power = owner.Creature.Powers.OfType<GrandMasterPower>().FirstOrDefault();
        return power != null && power.RemainingThisTurn > 0;
    }

    /// <summary>
    /// 手牌 UI 的统一判定：这张手牌此刻应显示「武学宗师强制就绪」的黄色高光 + 右上角武学宗师图标。
    /// 与流转/奇迹手牌高光同口径：在手牌中、不在选牌/覆盖界面、战斗进行中、可打出、处于己方出牌阶段。
    /// </summary>
    public static bool IsHandForcedReady(CardModel? card)
    {
        if (card == null || card.Pile?.Type != PileType.Hand)
            return false;
        if (!WouldForceInHand(card))
            return false;
        if (!GaoshouKeywordMechanics.IsHandGlowAllowed())
            return false;
        if (CombatManager.Instance == null || !CombatManager.Instance.IsInProgress)
            return false;
        if (!card.CanPlay())
            return false;
        return card.Owner?.PlayerCombatState?.Phase == PlayerTurnPhase.Play;
    }
}
