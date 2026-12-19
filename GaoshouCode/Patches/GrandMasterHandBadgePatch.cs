using System;
using Gaoshou.Keywords;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using STS2RitsuLib.Patching.Models;

namespace Gaoshou.Patches;

/// <summary>
/// 武学宗师强制就绪的手牌：在卡牌右上角显示武学宗师 buff 图标（<c>images/powers/grandmaster.png</c>）。
///
/// 【与薄荷尖塔 Minty Spire 2 的遗物标记兼容（避免重叠）】
///   Minty Spire 2 在 <c>NHandCardHolder</c> 下挂子节点 <c>MintyThresholdRelicIcons</c>（锚在右上角），
///   其图标槽同样是 <c>TextureRect</c>（48×48，锚 right=1/top=0），从 <c>OffsetLeft=112</c> 起向左每格 32px 排开
///   （OffsetLeft = 112 - index*32，OffsetTop = -218）。
///   本图标沿用同一坐标系与尺寸：
///     * 没有 Minty 标记时放在 Minty 第一个槽位（112..160 × -218..-170），即卡牌右上角；
///     * 检测到 Minty 有可见标记时，摆到它们最左图标的左侧（留 6px 间隙），避免重叠。
///   只读取 Minty 的节点与 Offset，不修改它的任何节点。
///
/// 显示条件与黄色高光完全一致（<see cref="GrandMasterTracker.IsHandForcedReady" />）：
/// 在手牌中、不在选牌/覆盖界面、战斗进行中、可打出、己方出牌阶段、带流转/奇迹词条且本回合还有剩余名额。
/// 刷新时机：<c>NHandCardHolder.UpdateCard</c>（原版在每次 CombatStateChanged 时会对所有手牌调用）。
/// 纯本地 UI，不碰游戏状态。
/// </summary>
public sealed class GrandMasterHandBadgePatch : IPatchMethod
{
    public static string PatchId => "gaoshou_grandmaster_hand_badge";

    public static string Description =>
        "show GrandMaster buff icon at hand card top-right for force-triggered cards (avoids Minty Spire relic markers)";

    public static bool IsCritical => false;

    private const string BadgeNodeName = "GaoshouGrandMasterBadge";
    private const string MintyContainerNodeName = "MintyThresholdRelicIcons";

    private const float BadgeSize = 48f;
    private const float DefaultLeft = 112f;   // 与 Minty 第一个图标槽相同：卡牌右上角
    private const float DefaultTop = -218f;
    private const float MintyGap = 6f;

    private static Texture2D? _icon;
    private static bool _iconLoaded;
    private static bool _warned;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(NHandCardHolder), "UpdateCard"),
    ];

    public static void Postfix(NHandCardHolder __instance)
    {
        // 原版 UI 回调：抛异常会打断手牌渲染/布局 ⇒ 失败一律吞掉（与 GaoshouGlowColorPatch 同款处理）。
        try
        {
            Apply(__instance);
        }
        catch (Exception e)
        {
            if (_warned)
                return;
            _warned = true;
            Entry.Logger.Warn($"[GrandMasterBadge] skipped after an error: {e.Message}");
        }
    }

    private static void Apply(NHandCardHolder holder)
    {
        if (!GodotObject.IsInstanceValid(holder))
            return;

        var card = holder.CardNode?.Model;
        var existing = holder.GetNodeOrNull<TextureRect>(BadgeNodeName);

        if (card == null || !GrandMasterTracker.IsHandForcedReady(card))
        {
            if (existing != null && existing.Visible)
                existing.Visible = false;
            return;
        }

        var icon = LoadIcon();
        if (icon == null)
        {
            if (existing != null && existing.Visible)
                existing.Visible = false;
            return;
        }

        var badge = existing ?? CreateBadge(holder);
        if (badge == null)
            return;
        if (!ReferenceEquals(badge.Texture, icon))
            badge.Texture = icon;

        // 默认卡牌右上角；Minty Spire 有可见遗物标记时排到它们左侧。
        var left = DefaultLeft;
        var top = DefaultTop;
        if (TryGetMintyBounds(holder, out var mintyLeft, out var mintyTop))
        {
            left = mintyLeft - MintyGap - BadgeSize;
            top = mintyTop;
        }

        badge.OffsetLeft = left;
        badge.OffsetRight = left + BadgeSize;
        badge.OffsetTop = top;
        badge.OffsetBottom = top + BadgeSize;
        if (!badge.Visible)
            badge.Visible = true;
    }

    private static TextureRect CreateBadge(NHandCardHolder holder)
    {
        var badge = new TextureRect
        {
            Name = BadgeNodeName,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = DefaultLeft,
            OffsetRight = DefaultLeft + BadgeSize,
            OffsetTop = DefaultTop,
            OffsetBottom = DefaultTop + BadgeSize,
            Visible = false,
        };
        holder.AddChild(badge);
        return badge;
    }

    /// <summary>
    /// 读取 Minty Spire 当前可见遗物标记的最左边界（与我们的图标同一坐标系：持有者右上角为原点，
    /// 二者都锚 right=1/top=0 且父节点是持有者 / 零尺寸容器）。
    /// </summary>
    private static bool TryGetMintyBounds(NHandCardHolder holder, out float left, out float top)
    {
        left = 0f;
        top = 0f;

        var container = holder.GetNodeOrNull<Control>(MintyContainerNodeName);
        if (container == null || !container.Visible)
            return false;

        var found = false;
        var minLeft = float.MaxValue;
        var minTop = float.MaxValue;
        foreach (var child in container.GetChildren())
        {
            if (child is not TextureRect rect || !rect.Visible || rect.Texture == null)
                continue;
            if (rect.OffsetLeft < minLeft)
            {
                minLeft = rect.OffsetLeft;
                minTop = rect.OffsetTop;
            }
            found = true;
        }

        if (!found)
            return false;

        left = minLeft;
        top = minTop;
        return true;
    }

    private static Texture2D? LoadIcon()
    {
        if (_iconLoaded)
            return _icon;
        _iconLoaded = true;
        var path = $"{Entry.ResPath}/images/powers/grandmaster.png";
        try
        {
            _icon = ResourceLoader.Exists(path)
                ? ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse)
                : null;
            if (_icon == null)
                Entry.Logger.Warn($"[GrandMasterBadge] icon not found: {path}");
        }
        catch (Exception e)
        {
            Entry.Logger.Warn($"[GrandMasterBadge] load '{path}' failed: {e.Message}");
            _icon = null;
        }
        return _icon;
    }
}
