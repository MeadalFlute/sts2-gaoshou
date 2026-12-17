using System;
using System.Collections.Generic;
using Godot;
using Gaoshou.Cards;
using Gaoshou.Characters;
using Gaoshou.Patches;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace Gaoshou.Audio;

/// <summary>
/// 高手攻击音效（素材来自《骰子浪游者 Diceomancer》的 FMOD 音效库，已转成 Ogg）。
///
/// 资源形态：<c>res://Gaoshou/audio/sfx/{类别}_{序号}.ogg.bytes</c> —— 与卡图分层一样**以 .bytes 原样进 PCK**，
/// 运行时用 <see cref="AudioStreamOggVorbis.LoadFromBuffer" /> 解码（不走 Godot 的音频导入管线，
/// 也就不需要 .import 文件）。<c>export_presets.cfg</c> 的 include_filter 里必须带上这个目录，否则不会被打包。
///
/// 【2026-12-11 第二次改架构：从「一张牌一声」改成「一段命中一声 + 与动画同风格」】
/// <list type="number">
///   <item><b>挂点</b>：从 <c>CardModel.OnPlayWrapper</c>（一次出牌只响一次）挪到
///     <c>CreatureCmd.TriggerAnim</c> —— 游戏在 <c>AttackCommand.Execute</c> 的命中循环里
///     **每段命中**都会 <c>await TriggerAnim(attacker, "Attack", delay)</c>，而这正是原版播角色攻击音效的地方。
///     于是音效与**攻击动画同刻**，且**每段一声**（多段牌 / AoE 都是每段一次）。</item>
///   <item><b>类别</b>：不再按卡牌逐张映射，而是**跟着动画风格走**
///     （<see cref="GaoshouAttackStyle" /> 已经在算这件事）：双持冲锋枪 → <c>auto</c>（连续射击）、
///     AoE → <c>slash</c>（挥刀横扫）、其余单体 → <c>punch</c>（出拳）。
///     这样「听到的声音」与「看到的动作」永远是一回事，不会出现"挥刀却响枪声"。</item>
/// </list>
///
/// 播放方式：每次命中临时建一个 <see cref="AudioStreamPlayer" /> 挂到场景根，播完自毁；
/// 音高做 ±6% 的随机微调，避免连续命中时听起来像复读机。
///
/// ⚠️ 这里是**纯表现层**：任何异常都只记一次日志并降级为静音，绝不向外抛 —— 音效绝不该影响战斗结算。
/// </summary>
public static class GaoshouAttackSfx
{
    private const string Root = "res://Gaoshou/audio/sfx";
    private const int MaxPerCategory = 32;

    /// <summary>出拳（单体攻击）。池内全部是"打到东西"的实音，不含打空的 whiff（<c>Hit_Miss</c> 是未命中声，不能用）。</summary>
    private const string Punch = "punch";

    /// <summary>挥刀（AoE 横扫）。</summary>
    private const string Slash = "slash";

    /// <summary>连续射击（双持冲锋枪）。**一梭子一声**，不是每段一声（见 <see cref="PlayForVolley" />）。</summary>
    private const string Auto = "auto";

    private static readonly Dictionary<string, AudioStream[]> Pools = new(StringComparer.Ordinal);

    private static int _failures;

    /// <summary>每次开游戏最多逐条记录多少次命中（够核对绑定关系，又不至于把日志刷爆）。</summary>
    private const int MaxPlayLogLines = 200;

    private static int _playLogLines;

    private static bool _poolLogged;

    /// <summary>
    /// 游戏每段命中都会 <c>TriggerAnim(creature, "Attack", …)</c>（见 <c>AttackCommand.Execute</c> 的命中循环），
    /// 这里就播一声。只认「玩家 + 高手角色 + Attack」—— 与 <see cref="GaoshouVanillaSfxGate" /> 静音原版的条件一致。
    ///
    /// 「双持冲锋枪」不走这条路（<see cref="PlayForVolley" /> 一梭子一声），否则 4 段会叠 4 声枪响。
    /// </summary>
    public static void PlayForTrigger(Creature? creature, string? triggerName)
    {
        if (creature is not { IsPlayer: true })
            return;
        if (!string.Equals(triggerName, "Attack", StringComparison.Ordinal))
            return;
        if (creature.Player?.Character is not GaoshouCharacter)
            return;
        if (GaoshouAttackStyle.IsDualSmg)
            return;   // 连发枪械按"一梭子"播，见 PlayForVolley

        Play(CategoryForCurrentAttack());
    }

    /// <summary>
    /// 「双持冲锋枪」的**一梭子**：每条 <c>AttackCommand</c>（= 对每个敌人一轮连射）响一次。
    ///
    /// 【为什么不是每段一声】库里没有能挂在每 hit 上的枪声 —— 468 / 347 是**多发连着的整段爆发**，
    /// 103 / 106 / 149 是单发但 1.1s 长尾的"大动静"。4 段各播一次只会糊成一片。
    /// 一梭子一声既保住了"连发"的手感，也不会互相盖住。
    ///
    /// 判据用 <c>CardPlay.Card is DualSMG</c> 而不是会话状态：嵌套命令（反伤 / 亡语打出来的攻击）
    /// 的 <c>CardPlay</c> 不是这张牌，自然不会误播。
    /// </summary>
    public static void PlayForVolley(AttackCommand? command)
    {
        if (command?.CardPlay?.Card is not DualSMG)
            return;
        if (command.Attacker is not { IsPlayer: true } attacker)
            return;
        if (attacker.Player?.Character is not GaoshouCharacter)
            return;

        Play(Auto);
    }

    /// <summary>
    /// 当前这一段的音效类别 —— **直接照抄动画风格**（<see cref="GaoshouAttackStyle" /> 在
    /// <c>AttackCommand.Execute</c> 的 Prefix 里就已经判定好了，命中循环内读到的一定是本次攻击的值）。
    /// </summary>
    private static string CategoryForCurrentAttack()
        => GaoshouAttackStyle.IsAoe ? Slash : Punch;

    private static void Play(string category)
    {
        try
        {
            var pool = GetPool(category);
            LogPoolStatusOnce();
            if (pool.Length == 0)
            {
                // 池子空 = 资源没打进 PCK（include_filter 漏了）或编号断档（加载器遇缺口即停）。
                if (_playLogLines < MaxPlayLogLines)
                {
                    _playLogLines++;
                    Entry.Logger.Warn($"[Sfx] {category}: pool is EMPTY (resource missing?)");
                }
                return;
            }

            if (Engine.GetMainLoop() is not SceneTree tree || tree.Root == null)
                return;

            var pick = Random.Shared.Next(pool.Length);
            var player = new AudioStreamPlayer
            {
                Stream = pool[pick],
                Bus = SfxBus(),
                VolumeDb = -7f,
                PitchScale = 0.94f + (float)Random.Shared.NextDouble() * 0.12f,
            };
            player.Finished += player.QueueFree;
            tree.Root.AddChild(player);
            player.Play();

            // 诊断日志：一行 = 一次命中，类别[第几条/共几条]。
            if (_playLogLines < MaxPlayLogLines)
            {
                _playLogLines++;
                Entry.Logger.Info($"[Sfx] hit -> {category}[{pick + 1}/{pool.Length}]");
                if (_playLogLines == MaxPlayLogLines)
                    Entry.Logger.Info($"[Sfx] 攻击音效日志已达 {MaxPlayLogLines} 行，后续不再逐条记录。");
            }
        }
        catch (Exception e)
        {
            // 连续失败说明环境不支持（例如无音频设备）⇒ 直接停用，别每次都刷日志。
            if (++_failures <= 3)
                Entry.Logger.Warn("[Sfx] attack sound skipped: " + e.Message);
        }
    }

    /// <summary>
    /// 首次命中时把每个类别实际加载到几条打一遍 —— 资源没打进 PCK / 编号断档都能一眼看出来。
    /// </summary>
    private static void LogPoolStatusOnce()
    {
        if (_poolLogged)
            return;
        _poolLogged = true;
        try
        {
            foreach (var category in new[] { Punch, Slash, Auto })
                Entry.Logger.Info($"[Sfx] pool {category,-6} {GetPool(category).Length} file(s)");
        }
        catch (Exception e)
        {
            Entry.Logger.Warn("[Sfx] pool status dump failed: " + e.Message);
        }
    }

    private static string SfxBus()
    {
        // 游戏若定义了独立的音效总线就跟着走（受玩家的音效音量滑条控制）；否则退回 Master。
        if (AudioServer.GetBusIndex("SFX") >= 0) return "SFX";
        if (AudioServer.GetBusIndex("Sfx") >= 0) return "Sfx";
        return "Master";
    }

    private static AudioStream[] GetPool(string category)
    {
        if (Pools.TryGetValue(category, out var cached))
            return cached;

        var list = new List<AudioStream>();
        for (var i = 1; i <= MaxPerCategory; i++)
        {
            var path = $"{Root}/{category}_{i:00}.ogg.bytes";
            if (!Godot.FileAccess.FileExists(path))
                break;
            var bytes = Godot.FileAccess.GetFileAsBytes(path);
            if (bytes is not { Length: > 0 })
                continue;
            var stream = AudioStreamOggVorbis.LoadFromBuffer(bytes);
            if (stream != null)
                list.Add(stream);
        }

        var pool = list.ToArray();
        Pools[category] = pool;
        return pool;
    }
}
