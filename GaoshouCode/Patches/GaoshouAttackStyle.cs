using System.Runtime.CompilerServices;
using Gaoshou.Cards;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using STS2RitsuLib.Patching.Models;

namespace Gaoshou.Patches;

public static class GaoshouAttackStyle
{
    // ExecuteInternal computes the hit count inside its own async flow, before
    // the first TriggerAnim. Nested attacks get their own context, not a timer.
    internal sealed class Playback(AttackCommand command, int count)
    {
        public readonly AttackCommand Command = command;
        public readonly int Count = Math.Max(1, count);
        public bool IsAoe => Command.IsMultiTargeted && !Command.IsRandomlyTargeted;
        public bool IsDualSmg { get; init; }
        public bool SoundPlayed;
        public int Settled;
        public int Shown;
        public Action<Playback>? OnSettled;
    }

    private static readonly AsyncLocal<Playback?> Flow = new();
    internal static Playback? CurrentPlayback => Flow.Value;
    public static bool IsAoe => CurrentPlayback?.IsAoe == true;
    public static bool IsDualSmg => CurrentPlayback?.IsDualSmg == true;

    // 东尼高手 0.7.6 的 Harmony Postfix 按名称访问这两个字段，为逐敌攻击指定双枪。
    // 只在同步调用 Enter 时临时交换标记，跨 await 的状态仍然只属于 Playback。
    [ThreadStatic] private static AttackCommand? _session;
    [ThreadStatic] private static bool _dualSmg;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Enter(AttackCommand command)
    {
        _session = command;
        _dualSmg = command.CardPlay?.Card is DualSMG;
    }

    /// <summary>由 <see cref="RecordAttackHitSettledPatch" /> 在每段伤害结算完成时调用。</summary>
    public static void NotifyHitSettled(AttackCommand command)
    {
        // 订阅方（状态机）抛异常不能影响游戏结算 ⇒ 这里兜住。
        try
        {
            if (Flow.Value is { } play && ReferenceEquals(play.Command, command))
            {
                play.Settled++;
                play.OnSettled?.Invoke(play);
            }
        }
        catch (Exception e)
        {
            Entry.Logger.Error($"[Gaoshou] 命中动画回调异常（已忽略）: {e.Message}");
        }
    }

    public static void RecordHitCount(AttackCommand command, int result)
    {
        try
        {
            Flow.Value = null;
            if (command.Attacker is not { IsPlayer: true })
                return;

            Enter(command);
            Flow.Value = new Playback(command, result)
            {
                IsDualSmg = ReferenceEquals(_session, command) && _dualSmg
            };
        }
        catch (Exception e)
        {
            Entry.Logger.Warn($"[Gaoshou] GaoshouAttackStyle.RecordHitCount 异常（已忽略，避免中断攻击结算）: {e}");
        }
        finally
        {
            _session = null;
            _dualSmg = false;
        }
    }
}

public sealed class RecordAttackHitCountPatch : IPatchMethod
{
    public static string PatchId => "gaoshou_record_attack_hit_count";

    public static string Description =>
        "record the effective attack hit count so the state machine can tell multihit (combo) attacks apart";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(Hook), nameof(Hook.ModifyAttackHitCount)),
    ];

    public static void Postfix(AttackCommand attackCommand, decimal __result) =>
        GaoshouAttackStyle.RecordHitCount(attackCommand, (int)__result);
}

public sealed class RecordAttackHitSettledPatch : IPatchMethod
{
    public static string PatchId => "gaoshou_record_attack_hit_settled";

    public static string Description =>
        "confirm each hit and supply missing animation triggers for multi-hit attacks";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        // ⚠️ 显式写全参数类型：只挂在 `AddResultsInternal(IEnumerable<DamageResult>)` 上。
        //    本机 sts2.dll（0.1.0+41cef1ea / 2026-08-29）里它是 **1 个参数** ✓
        //    （更新的 betaTest 源码里是 2 个参数，带 cardPlay；将来游戏更新要跟着改这里）。
        PatchTarget.Method(
            typeof(AttackCommand),
            nameof(AttackCommand.AddResultsInternal),
            typeof(IEnumerable<DamageResult>)),
    ];

    public static void Postfix(AttackCommand __instance)
    {
        // 只认玩家自己发起的攻击：敌人打人 / 反伤 / 亡语不该影响玩家的连击收拳计时 ✓。
        if (__instance.Attacker is not { IsPlayer: true })
            return;

        GaoshouAttackStyle.NotifyHitSettled(__instance);
    }
}
