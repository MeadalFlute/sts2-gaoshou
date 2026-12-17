using Gaoshou.Characters;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace Gaoshou.Audio;

/// <summary>
/// 关掉「原版角色攻击音效」的那一声。
///
/// 背景：高手角色是储君换皮（<c>PlaceholderCharacterId = "regent"</c>），所以
/// <c>CharacterModel.AttackSfx</c> 会拼成 <c>event:/sfx/characters/regent/regent_attack</c>
/// （实际样本名 <c>sts2_sfx_regent_attack_magic_v2</c>）。原版卡在 OnPlay 里调
/// <c>DamageCmd.Attack(...).Execute()</c> 时，<c>AttackCommand.Execute</c> 的命中循环里
/// <c>CreatureCmd.TriggerAnim(attacker, "Attack", …)</c> 会先播这一声，再触发 Spine 攻击动画 ——
/// 于是和本模组自己的骰子音效叠在一起。
///
/// 做法：**只静音音效，不动动画**。
///
/// 【2026-12-11 第三次重写 —— 为什么前两版都会漏】
/// <list type="bullet">
///   <item><b>1.4.17</b>：用「1.5 秒内播过本模组音效」猜当前这张牌 ⇒ 牌与牌之间动画一慢就过期，
///     连续结算时原版音效漏出来。</item>
///   <item><b>1.4.18</b>：改成「牌级标记（<c>OnPlayWrapper</c> 记这张牌是不是我们的）+ 动画级窗口」⇒
///     仍然会漏，而且漏得更多。根因：<c>OnPlayWrapper</c> 是**所有**出牌路径的汇合点，
///     一张 AoE 牌打到一半把敌人打死（亡语/死亡效果打牌）、或者自动打牌类 mod 插进来打一张牌，
///     都会让标记被**改写成本模组之外的牌** ⇒ 后面几段命中直接不设防（用户实测：AoE 尤其明显）。</item>
///   <item><b>现在</b>：不再猜「哪张牌」，只认「**谁的**攻击动画」—— 每次玩家出拳时问一次
///     <c>creature.Player.Character is GaoshouCharacter</c>，是就长期静音，不是就长期放行。
///     高手的每一次玩家攻击动画都来自本模组的卡（本模组卡一定会自己播骰子音效），
///     所以「只要是高手角色的攻击音效就静音」与「本模组出牌音效替代原版」是同一件事，
///     不需要任何时间窗、也不需要一次性标记 ⇒ 多段 / AoE / 嵌套打牌 / 自动打牌都不会漏。</item>
/// </list>
///
/// 状态是**自我纠正**的：玩原版储君时，他第一次出拳就会把开关关掉（同一个 Prefix 里先判定再放行），
/// 所以从高手切回原版角色最多只影响「切换后第一次攻击」之外的东西 —— 实际上连那一次也不会漏，
/// 因为判定发生在播放之前。
///
/// 玩原版储君时 <c>Character is GaoshouCharacter</c> 为 false ⇒ 完全不受影响。
/// </summary>
public static class GaoshouVanillaSfxGate
{
    /// <summary>是否静音原版角色攻击音效（由「玩家是不是高手角色」决定，每次玩家出拳刷新）。</summary>
    private static bool _mute;

    /// <summary>日志只打状态翻转的那几次，别每段命中刷一行。</summary>
    private static bool _logged;

    /// <summary>TriggerAnim 命中「玩家 + Attack」时刷新开关。</summary>
    public static void ArmIfPlayerAttack(Creature? creature, string? triggerName)
    {
        if (creature is not { IsPlayer: true })
            return;
        if (!string.Equals(triggerName, "Attack", System.StringComparison.Ordinal))
            return;

        var mute = creature.Player?.Character is GaoshouCharacter;
        if (mute == _mute)
            return;

        _mute = mute;
        if (!_logged)
        {
            _logged = true;
            Entry.Logger.Info($"[Sfx] vanilla character attack sfx {(mute ? "muted" : "restored")} (Gaoshou character = {mute}).");
        }
    }

    /// <summary>SfxCmd.Play 处调用：返回 true 表示这一声要吞掉。</summary>
    public static bool ShouldMute(string? sfx)
        => _mute
           && !string.IsNullOrEmpty(sfx)
           // 只拦角色攻击音效（event:/sfx/characters/<id>/<id>_attack）；其它一律放行。
           && sfx.EndsWith("_attack", System.StringComparison.Ordinal)
           && sfx.Contains("/characters/", System.StringComparison.Ordinal);

    // ── 诊断日志 ────────────────────────────────────────────────────────────
    // 只在「角色攻击音效」这一小类上打，且上限 120 行 ⇒ 一次战斗足够核对
    // 「我们播了哪条骰子音效 / 原版那一声有没有被吞」，又不会把日志刷爆。

    private const int MaxLogLines = 120;

    private static int _logLines;

    /// <summary>记录一条角色攻击音效的处理结果（吞 / 放行）。</summary>
    public static void LogPlay(string? sfx, bool muted)
    {
        if (string.IsNullOrEmpty(sfx) || !sfx.Contains("/characters/", System.StringComparison.Ordinal))
            return;
        if (_logLines >= MaxLogLines)
            return;

        _logLines++;
        Entry.Logger.Info($"[Sfx] vanilla {(muted ? "MUTED " : "PLAYED")} {sfx}");
        if (_logLines == MaxLogLines)
            Entry.Logger.Info($"[Sfx] 原版音效日志已达 {MaxLogLines} 行，后续不再记录。");
    }
}
