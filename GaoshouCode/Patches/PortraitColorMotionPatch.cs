using System;
using Gaoshou.Art;
using Gaoshou.Keywords;
using Godot;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Nodes.Cards;
using STS2RitsuLib.Patching.Models;

namespace Gaoshou.Patches;

public sealed class PortraitColorMotionPatch : IPatchMethod
{
    public static string PatchId => "gaoshou_portrait_color_motion";
    public static string Description => "synchronize visible card portraits and outer frames";
    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(NCard), "UpdatePortrait"),
        new(typeof(NCard), nameof(NCard.SetPortraitTexture)),
        new(typeof(NCard), "Reload"),
    ];

    // Inspect and external direct replacements can swap the texture after UpdatePortrait.
    // Use the texture on the node so a replacement cannot inherit the previous card's mask.
    public static void Postfix(NCard __instance, TextureRect ____portrait, TextureRect ____ancientPortrait,
        TextureRect ____frame, TextureRect ____ancientBorder)
    {
        if (!__instance.IsNodeReady()) return;
        bool visible = __instance.Visibility == ModelVisibility.Visible && __instance.Model != null;
        var ancient = visible && GaoshouPortraitRenderer.LayoutFor(__instance.Model!) == PortraitLayout.Ancient;
        GaoshouCardColor? color = visible && GaoshouCardColors.TryGet(__instance.Model!, out var actual) ? actual : null;
        PortraitColorMotion.Apply(____portrait, ____frame, visible && !ancient);
        PortraitColorMotion.Apply(____ancientPortrait, ____ancientBorder, ancient);
        // 设置里关掉「边框跟随卡牌颜色」后，本模组卡牌的边框统一用主题金（原版卡仍然不碰）。
        var gold = !GaoshouVisualSettings.CardFrameColorEnabled;
        PortraitColorMotion.ApplyOuterFrame(____frame, ancient ? null : color, ancient: false, gold);
        PortraitColorMotion.ApplyOuterFrame(____ancientBorder, ancient ? color : null, ancient: true, gold);
    }

    /// <summary>
    /// 设置里切换「边框跟随卡牌颜色」后，把**当前屏幕上已经画出来的**卡牌边框立刻重刷一遍。
    /// <para>
    /// 不这么做的话，开关只对"下一次 UpdatePortrait / Reload"生效：手牌、牌库网格里已经渲染好的卡
    /// 会一直保持旧颜色，玩家会以为开关没生效。这里只重写边框材质（不碰文字/立绘/动画），
    /// 且整段失败一律吞掉 —— 这是纯观感补丁，不能影响任何游戏流程。
    /// </para>
    /// </summary>
    public static void RefreshAllCardFrames()
    {
        try
        {
            if (Engine.GetMainLoop() is not SceneTree tree || tree.Root == null)
                return;
            Walk(tree.Root);
        }
        catch (Exception e)
        {
            if (_refreshWarned)
                return;
            _refreshWarned = true;
            Entry.Logger.Warn($"[PortraitColor] frame refresh skipped after an error: {e.Message}");
        }
    }

    private static bool _refreshWarned;

    private static void Walk(Node node)
    {
        if (node is NCard card)
            ApplyFrame(card);
        foreach (var child in node.GetChildren())
            Walk(child);
    }

    private static void ApplyFrame(NCard card)
    {
        if (!card.IsNodeReady() || card.Visibility != ModelVisibility.Visible)
            return;
        var model = card.Model;
        // 没有颜色属性的卡（原版卡）本来就不上色，这里也一律不动。
        if (model == null || !GaoshouCardColors.TryGet(model, out var color))
            return;

        var ancient = GaoshouPortraitRenderer.LayoutFor(model) == PortraitLayout.Ancient;
        var gold = !GaoshouVisualSettings.CardFrameColorEnabled;
        if (!ancient && card.GetNodeOrNull<TextureRect>("%Frame") is { } frame)
            PortraitColorMotion.ApplyOuterFrame(frame, color, ancient: false, gold);
        if (ancient && card.GetNodeOrNull<TextureRect>("%AncientBorder") is { } border)
            PortraitColorMotion.ApplyOuterFrame(border, color, ancient: true, gold);
    }
}
