using System.Collections.Generic;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using Gaoshou.Powers;
using STS2RitsuLib.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using MegaCrit.Sts2.Core.Combat;

namespace Gaoshou.Keywords;

/// <summary>
/// 「限制」词条的规则：**每回合每名玩家只能打出 1 张带该词条的牌**（所有限制牌**共用**这一个额度）。
///
/// 【2026-12-13 实验性回调：回到全局门控】
///   上一版（2026-10-05 起）是「**按卡牌 ID 分名计数**」——同名的第 2 张才被挡，不同名的互不影响。
///   现在按用户要求回调成**全局共用门控**：手里同时有两张不同的限制牌时，打出其中一张就锁死另一张。
///   ⚠️ 用户明确说了这是**实验性**改动、"不排除回退"，所以上一版代码整份备份在：
///      backups/code-before-1.4.20-20261213/LimitedPlayRule.cs.txt
///   回退方法：把那份 `.txt` 覆盖回本文件（去掉 .txt 后缀）即可，数据结构与注释都完整保留。
///
///   注意这**不是**简单地把旧代码搬回来：旧版按 ID 记账的写法（<c>HashSet&lt;string&gt;</c>）
///   现在退化成"只记一张牌"，所以这里直接换成 <c>bool</c>，语义更清楚、也不会留下
///   "集合里为什么只有一条"的误导。备份保留的是**上一版（按名计数）**，不是更早的全局版。
///
/// 实现：**每回合一个标记**——玩家 NetId → (写入时的回合号, 本回合是否已打出过限制牌)。
///   * 只是查一次字典，O(1)；
///   * 只在真的打出限制牌时写入（<see cref="BeforeCardPlayed" />，战斗钩子全网同步执行）；
///   * 回合号变了就视为新回合（标记整体失效），因此**不需要额外的回合开始钩子**。
/// 「累坏了」提示 buff 仍然是**停用**状态（<see cref="AfterSideTurnStart" /> 里的移除保留，
/// 用来清理旧存档遗留的实例）—— 恢复全局门控后它其实"又说对了"，但要不要重新挂上属于表现层决定，
/// 这次没动；想启用就在 <see cref="BeforeCardPlayed" /> 里 <c>PowerCmd.Apply&lt;TiredOutPower&gt;</c>。
/// </summary>
[RegisterSingleton]
public sealed class LimitedPlayRule : HookedSingletonModel
{
    /// <summary>
    /// 玩家 NetId → (写入时的回合号, 该回合是否已打出过限制牌)。
    /// 用 **NetId** 而不是 Player 模型对象取键：联机下更稳（免疫模型实例重建/克隆这类边界），
    /// 也与本模组既有约定一致（GaoshouFlowTracker 就是按 Owner.NetId 分键）。
    /// </summary>
    private static readonly Dictionary<ulong, (int TurnNumber, bool Used)> State = new();

    public LimitedPlayRule() : base(HookedSingletonModel.HookType.Combat)
    {
        // 0.113：注册的单例由 RitsuLib 在每局克隆后挂进 RunState.RunModels，
        // 原生 Run/Combat 钩子都能到达实例本身 —— 不再需要早先手动的 ModHelper 订阅
        // （那套订阅是静态表、只认第一次构造出来的实例，跨局会指向过期对象）。
    }

    public override bool ShouldReceiveCombatHooks => true;

    /// <summary>战斗开始清空标记（新战斗不允许沿用上一场的"已用掉"）。</summary>
    public override Task BeforeCombatStart()
    {
        State.Clear();
        return Task.CompletedTask;
    }

    /// <summary>
    /// 打出带「限制」的牌时：把**本回合**标记为"已打出过限制牌"。
    /// （全局共用额度 ⇒ 不再区分是哪一张牌。）
    /// </summary>
    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        var card = cardPlay?.Card;
        var player = cardPlay?.Player;
        if (card == null || player == null)
            return Task.CompletedTask;

        if (!card.Keywords.Contains(GaoshouKeyword.Limited))
            return Task.CompletedTask;

        // 换新回合 / 本场还没记过 ⇒ 直接覆盖成"本回合已用"。
        State[Key(player)] = (CurrentTurn(player), true);

        return Task.CompletedTask;
    }

    /// <summary>
    /// 你的下个回合开始时移除「累坏了」：与额度重置同一时机
    /// （额度是按"回合号变了就算重置"判定的，见 <see cref="ShouldPlay" />）。
    /// </summary>
    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        foreach (var creature in participants)
        {
            if (creature.IsPlayer)
                await PowerCmd.Remove<TiredOutPower>(creature);
        }
    }

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        // 绝大多数牌没有「限制」词条：第一句就返回，等于零开销。
        if (!card.Keywords.Contains(GaoshouKeyword.Limited))
            return true;

        var player = card.Owner;
        if (player == null)
            return true;

        // 没记录 / 回合号不同 → 视为新回合（额度已重置）→ 允许打出。
        if (!State.TryGetValue(Key(player), out var state) || state.TurnNumber != CurrentTurn(player))
            return true;

        // 全局共用额度：本回合**已经打出过任意一张**限制牌就挡 ✓
        return !state.Used;
    }

    /// <summary>玩家分键（用 NetId，联机安全）。</summary>
    private static ulong Key(Player player) => player.NetId;

    private static int CurrentTurn(Player player) => player.PlayerCombatState?.TurnNumber ?? -1;
}
