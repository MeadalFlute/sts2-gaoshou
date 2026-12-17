using System;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using STS2RitsuLib.Patching.Models;

namespace Gaoshou.Patches;

/// <summary>
/// 悬浮提示过多时的布局修复。
/// 原版 <see cref="NHoverTipSet" /> 会把过高的提示折成多列，并按未缩放的容器尺寸纠正位置。
/// 缩成单列后，每帧按提示实际尺寸和卡牌边界定位，右侧放不下时才换到左侧。
/// </summary>
public sealed class HoverTipOverflowPatch : IPatchMethod
{
    public static string PatchId => "gaoshou_hovertip_overflow_fit";

    public static string Description =>
        "fix overflowing card hover tips wrapping into columns off the left edge (scale to fit instead)";

    public static bool IsCritical => false;

    private const float TipColumnWidth = 360f;
    private const float ViewportBottomMargin = 50f;
    private const float ScreenMargin = 8f;

    private sealed class State
    {
        public VFlowContainer? Text;
        public NHoverTipCardContainer? Cards;
        public bool Checked;
        public Vector2 ColumnSize;
    }

    private static readonly ConditionalWeakTable<NHoverTipSet, State> States = new();

    private static bool _warned;

    public static ModPatchTarget[] GetTargets() =>
    [
        PatchTarget.Method(typeof(NHoverTipSet), "_Process", typeof(double)),
    ];

    public static void Postfix(NHoverTipSet __instance, Control? ____owner)
    {
        // 这是共享悬浮窗的原版 _Process：任何异常都会影响所有提示，必须整体吞掉。
        try
        {
            if (!GodotObject.IsInstanceValid(__instance) || !__instance.IsInsideTree())
                return;

            var state = States.GetOrCreateValue(__instance);
            if (state.Text == null || !GodotObject.IsInstanceValid(state.Text))
            {
                state.Text = __instance.GetNodeOrNull<VFlowContainer>("textHoverTipContainer");
                state.Cards = __instance.GetNodeOrNull<NHoverTipCardContainer>("cardHoverTipContainer");
                if (state.Text == null)
                    return;
            }

            if (!state.Checked)
            {
                state.Checked = true;
                // 只有 Init 的溢出分支会设置 Alignment=Center（或把容器撑宽成多列）。
                if (state.Text.Alignment == FlowContainer.AlignmentMode.Center
                    || state.Text.Size.X > TipColumnWidth + 0.5f)
                {
                    state.ColumnSize = Compact(state.Text);
                }
            }

            if (state.ColumnSize == Vector2.Zero)
                return;

            Place(__instance, state, ____owner);
        }
        catch (Exception e)
        {
            if (_warned)
                return;
            _warned = true;
            Entry.Logger.Warn($"[HoverTipOverflow] fit skipped after an error: {e.Message}");
        }
    }

    /// <summary>
    /// 把被折成多列的提示列压回单列，并按视口可用高度等比缩放。
    /// </summary>
    private static Vector2 Compact(VFlowContainer text)
    {
        int count = 0;
        float naturalHeight = 0f;
        float naturalWidth = 0f;
        foreach (var child in text.GetChildren())
        {
            if (child is not Control control || control.IsQueuedForDeletion())
                continue;
            Vector2 size = control.Size.Max(control.GetCombinedMinimumSize());
            naturalHeight += size.Y;
            naturalWidth = Mathf.Max(naturalWidth, size.X);
            count++;
        }

        if (count == 0)
            return Vector2.Zero;

        int vSeparation = text.GetThemeConstant("v_separation");
        naturalHeight += vSeparation * (count - 1);
        naturalHeight = Mathf.Max(naturalHeight, 1f);
        naturalWidth = Mathf.Max(naturalWidth, TipColumnWidth);

        // 容器可能仍缓存折列时的宽度。摆放用子提示测得的尺寸，不依赖容器何时更新。
        float currentWidth = Mathf.Max(text.Size.X, naturalWidth);
        text.ReverseFill = false;
        text.Alignment = FlowContainer.AlignmentMode.Begin;
        text.Size = new Vector2(currentWidth, naturalHeight);
        text.Alignment = FlowContainer.AlignmentMode.Center;
        text.Alignment = FlowContainer.AlignmentMode.Begin;
        text.Size = new Vector2(naturalWidth, naturalHeight);

        text.PivotOffset = Vector2.Zero;
        return new Vector2(naturalWidth, naturalHeight);
    }

    /// <summary>
    /// 按（缩放后的）实际渲染尺寸把提示列摆到卡牌旁边；每帧重新算，跟着卡牌走。
    /// </summary>
    private static void Place(NHoverTipSet set, State state, Control? owner)
    {
        var text = state.Text!;
        Vector2 viewport = set.GetViewportRect().Size;
        if (viewport.X <= 0f || viewport.Y <= 0f)
            return;

        float availableHeight = Mathf.Max(1f, viewport.Y - ViewportBottomMargin);
        float availableWidth = Mathf.Max(1f, viewport.X - 2f * ScreenMargin);
        float scale = Mathf.Min(1f, Mathf.Min(availableHeight / state.ColumnSize.Y, availableWidth / state.ColumnSize.X));
        text.Scale = new Vector2(scale, scale);
        Vector2 renderedSize = (text.GetGlobalTransform() * new Rect2(Vector2.Zero, state.ColumnSize)).Size;
        float width = renderedSize.X;
        float height = renderedSize.Y;
        float maxX = Mathf.Max(ScreenMargin, viewport.X - ScreenMargin - width);
        float maxY = Mathf.Max(ScreenMargin, viewport.Y - ScreenMargin - height);

        float x;
        float y;
        if (owner is NCardHolder holder
            && GodotObject.IsInstanceValid(holder)
            && GodotObject.IsInstanceValid(holder.Hitbox))
        {
            Control hitbox = holder.Hitbox;
            Rect2 cardBounds = hitbox.GetGlobalTransform() * new Rect2(Vector2.Zero, hitbox.Size);
            x = cardBounds.End.X + 10f;
            if (x > maxX)
            {
                float leftEdge = cardBounds.Position.X;
                if (state.Cards is { } previews && GodotObject.IsInstanceValid(previews)
                    && previews.GetChildCount() > 0 && previews.GlobalPosition.X < leftEdge)
                    leftEdge = previews.GlobalPosition.X;
                x = leftEdge - 10f - width;
            }

            y = cardBounds.Position.Y;
        }
        else
        {
            // 非卡牌归属（如查看卡牌界面）：保留原版算出的位置，只夹回视口内。
            Vector2 pos = text.GlobalPosition;
            x = pos.X;
            y = pos.Y;
        }

        x = Mathf.Clamp(x, ScreenMargin, maxX);
        y = Mathf.Clamp(y, ScreenMargin, maxY);
        text.GlobalPosition = new Vector2(x, y);
    }
}
