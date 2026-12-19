using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using Gaoshou.Keywords;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Powers;

// 武学宗师（能力）：每回合前 Amount 张【流转】/【奇迹】牌固定触发流转/奇迹，且打出后放回手牌。
// 机制与计数见 Keywords/GrandMasterTracker.cs。
//
// 【2026-12-19 重做（1.4.28）】原效果「每当你触发流转后，获得 Amount 层临时力量」整体移除。
// 【2026-12-19 调整（1.4.29）】
//   * 计数口径改为只数【流转】/【奇迹】牌（见 GrandMasterTracker）；
//   * 图标计数器显示为「剩余/层数」：
//       - DisplayAmount 覆写为「本回合剩余名额」= max(0, Amount - 本回合已打出的流转/奇迹牌数)；
//       - 再由 Patches/PowerAmountFractionPatch.cs 把 NPower 的文本拼成 "{DisplayAmount}/{Amount}"。
//     「剩余」不另存状态：直接由战斗历史实时推算 ⇒ 回合中途才打出武学宗师、多张叠加、重放等都不会算错；
//     回合切换后历史 HappenedThisTurn 自动失效，剩余回到满额。
[RegisterPower]
public sealed class GrandMasterPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: $"{Entry.ResPath}/images/powers/grandmaster.png",
        BigIconPath: $"{Entry.ResPath}/images/powers/grandmaster.png");

    /// <summary>本回合剩余可强制触发（并回手）的【流转】/【奇迹】牌名额，最小为 0。</summary>
    public int RemainingThisTurn
    {
        get
        {
            var player = Owner?.Player;
            if (player == null)
                return Math.Max(0, (int)Amount);
            var used = GrandMasterTracker.CountFlowOrMiraclePlayedThisTurn(player);
            return Math.Max(0, (int)Amount - used);
        }
    }

    // 图标计数器：显示「剩余」（PowerAmountFractionPatch 再拼上 "/层数"）。
    public override int DisplayAmount => RemainingThisTurn;

    // 回合切换：本回合历史失效，剩余名额回到满额 → 刷新图标计数。
    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (participants.Contains(Owner))
            InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    // 打出一张【流转】/【奇迹】牌后刷新计数（此刻 CardPlayStarted 已写入历史，剩余已减 1）。
    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Player == Owner.Player && GrandMasterTracker.IsFlowOrMiracleCard(cardPlay.Card))
            InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    // 打出结算前（原版 NostalgiaPower 同款钩子；在所有 BeforeCardPlayed 之前调用，本张牌还没写入战斗历史）：
    //   * 是持有者本回合前 Amount 张【流转】/【奇迹】牌之一 → 登记强制触发（IsFlowReady/IsMiracleReady 返回 true）；
    //   * 同时把去向改成手牌。
    //   * PileType.None（能力牌、衍生复制品）不改去向，但强制触发标记照常登记。
    //   * 优先级的最终保证在 Patches/GrandMasterResultLocationPriorityPatch（在 Hook 前后置里先把去向设为手牌、
    //     最后再兜底为手牌），因此这里同时接受 Draw，确保即使补丁未生效、怀旧/弹回先执行也仍回手。
    public override CardLocation ModifyCardPlayResultLocation(CardModel card, bool isAutoPlay, ResourceInfo resources, CardLocation location)
    {
        if (card.Owner?.Creature != Owner)
            return location;
        if (!GrandMasterTracker.TryForceTrigger(card, (int)Amount))
            return location;
        if (location.pileType is PileType.Discard or PileType.Exhaust or PileType.Draw)
        {
            location.pileType = PileType.Hand;
            location.position = CardPilePosition.Top;
        }
        return location;
    }
}
