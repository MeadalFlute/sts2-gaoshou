using Gaoshou.Audio;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using STS2RitsuLib.Patching.Models;

namespace Gaoshou.Patches;

/// <summary>
/// 攻击音效的**唯一挂点**：<c>CreatureCmd.TriggerAnim</c>。
/// 游戏在 <c>AttackCommand.Execute</c> 的命中循环里每段命中都会
/// <c>await TriggerAnim(attacker, "Attack", delay)</c>，而这正是原版播角色攻击音效的地方 ——
/// 所以在这里一次做两件事：**播我们的骰子音效** + **把原版那一声标记为静音**。
/// 只读参数、不改返回值：动画照常触发。
/// </summary>
public sealed class VanillaAttackSfxGatePatch : IPatchMethod
{
    public static string PatchId => "gaoshou_vanilla_attack_sfx_gate";

    public static string Description =>
        "per-hit attack trigger: play the Gaoshou dice SFX and mute the vanilla character attack SFX";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        PatchTarget.Method(
            typeof(CreatureCmd),
            nameof(CreatureCmd.TriggerAnim),
            typeof(Creature),
            typeof(string),
            typeof(float)),
    ];

    public static void Prefix(Creature creature, string triggerName)
    {
        // 每段命中都会走到这里（AttackCommand.Execute 的命中循环）⇒ 两个动作都挂在这一个时刻：
        //   1) 判定「玩家是不是高手角色」并刷新静音开关（原版那一声由 VanillaAttackSfxMutePatch 吞掉）；
        //   2) 播我们自己的骰子音效 —— 与攻击动画同刻、每段一声。
        GaoshouVanillaSfxGate.ArmIfPlayerAttack(creature, triggerName);
        GaoshouAttackSfx.PlayForTrigger(creature, triggerName);
    }
}

/// <summary>
/// 吞掉高手的原版角色攻击音效 <c>event:/sfx/characters/*/*_attack</c>（返回 false = 跳过原方法）。
/// 只影响 SfxCmd.Play(string, float) 这一个重载；开关由 <see cref="VanillaAttackSfxGatePatch" />
/// 按「玩家是不是高手角色」刷新（详见 <see cref="GaoshouVanillaSfxGate" />）。
/// 因为不再依赖时间窗 / 一次性标记，多段攻击、AoE、嵌套打牌都不会漏。
/// </summary>
public sealed class VanillaAttackSfxMutePatch : IPatchMethod
{
    public static string PatchId => "gaoshou_vanilla_attack_sfx_mute";

    public static string Description => "skip the vanilla character attack SFX flagged by the gate patch";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        PatchTarget.Method(
            typeof(SfxCmd),
            nameof(SfxCmd.Play),
            typeof(string),
            typeof(float)),
    ];

    public static bool Prefix(string sfx)
    {
        var mute = GaoshouVanillaSfxGate.ShouldMute(sfx);
        GaoshouVanillaSfxGate.LogPlay(sfx, mute);
        return !mute;
    }
}
