using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Powers;

// 临时缓冲（盾斧专用）：本回合内抵消等量次数的生命损失，回合开始时自动移除（不跨回合）。
//
// 为什么不直接给原生 BufferPower + 一个计数器：
//   「计数器」需要随缓冲消耗同步 -1，而原生缓冲的消耗发生在 BufferPower 自己的
//   AfterModifyingHpLostAfterOsty 里，外部无法可靠地知道"这一次消耗的是不是我给的那层"
//   （与其它缓冲来源混在一起时尤其如此）。两套状态一旦不同步，回合开始就会多扣/少扣缓冲。
//   ⇒ 本能力**自身就是缓冲计数器**：层数 = 剩余可抵消次数，被消耗时 -1，回合开始移除自己。
//     行为与"临时获得 N 层缓冲、回合开始清掉剩余"完全等价，且只有一份状态（联机两端一致）。
[RegisterPower]
public sealed class GaoshouTemporaryBufferPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    // Icon 暂用角色头像（用户口径 2026-12-04）。
    public override PowerAssetProfile AssetProfile => new(
        IconPath: $"{Entry.ResPath}/images/characters/Gaoshou_character_icon.png",
        BigIconPath: $"{Entry.ResPath}/images/characters/Gaoshou_character_icon.png");

    /// <summary>与原生缓冲一致的多人缩放（每多一名玩家 +2 层）。</summary>
    public override decimal GetScaledAmountForMultiplayer(ICombatState combatState, Creature? applier,
        decimal amount, Creature target, CardModel? cardSource)
    {
        return ((combatState.Players.Count - 1) * 2 + 1) * amount;
    }

    /// <summary>抵消生命损失（与 BufferPower 同一条 Late 钩子，让其它减伤效果先结算）。</summary>
    /// <remarks>
    /// 【2026-12-11 游戏 0.115.0】钩子签名多了一个 <see cref="DamagePreviewTiming" />（伤害预览时机）。
    /// 不跟着改的话，这个 override 匹配不上基类 ⇒ 编译报 CS0115；更阴的是**旧 DLL 在 0.115 上不会报错**，
    /// 只是这个重写永远不会被调用（临时缓冲静默失效）。缓冲对"预览"与"实结算"的答案相同（都是 0），
    /// 所以忽略该参数。
    /// </remarks>
    public override decimal ModifyHpLostAfterOstyLate(Creature target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing)
    {
        return target == Owner ? 0m : amount;
    }

    /// <summary>只有真正抵消了一次生命损失时才会被调用（见 Hook.ModifyHpLost 的 modifiers 收集规则）。</summary>
    public override async Task AfterModifyingHpLostAfterOsty()
    {
        await PowerCmd.Decrement(this);
    }

    /// <summary>持有者回合开始时移除自己：剩余层数不再保留到下一回合。</summary>
    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        try
        {
            if (side != Owner.Side) return;
            if (!ContainsParticipant(participants, Owner)) return;

            await PowerCmd.Remove(this);
        }
        catch (System.Exception e)
        {
            Entry.WarnHookOnce(ref _turnStartWarned, "[TempBuffer] AfterSideTurnStart skipped after an error", e);
        }
    }

    private static bool _turnStartWarned;

    /// <summary>参与列表里是否有这个 Creature（显式循环：不用 LINQ/闭包，避免 MonoMod JIT hook 编译失败）。</summary>
    private static bool ContainsParticipant(IEnumerable<Creature> participants, Creature owner)
    {
        foreach (var creature in participants)
        {
            if (ReferenceEquals(creature, owner))
                return true;
        }

        return false;
    }
}
