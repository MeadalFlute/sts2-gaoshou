using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

/// <summary>
/// 卡牌悬浮释义**末尾**追加一条「风味描述」。
/// <para>
/// 数据放在已有的 <c>cards</c> 表里，不新增本地化表（避免额外的表注册）：
/// 每张卡的正文 = <c>{ENTRY}.style</c>。没有该键的卡**不会**多出一条空提示。
/// </para>
/// <para>
/// **无标题**：用 <c>HoverTip(LocString description, Texture2D icon)</c> 这个两参构造，
/// 它把 <c>Title</c> 置 null、只填 <c>Description</c>，所以卡面只会多出一段正文，
/// 不会出现「风格 / Style」这样的标题行。
/// </para>
/// <para>
/// **只在战斗外显示**：<c>CombatState == null</c> 时（图鉴、牌组、火堆、商店……）才追加。
/// 局内战斗的悬浮释义面板空间有限，风味描述会挤掉关键词/卡牌预览这类有用条目。
/// </para>
/// <para>
/// 为什么挂 <see cref="CardModel.HoverTips"/> 而不是 <c>ModCardTemplate.AdditionalHoverTips</c>：
/// <c>AdditionalHoverTips</c> 的结果排在原版词条**之前**，只有给 <c>HoverTips</c> 加 postfix
/// 才能稳定落在最后一条。0.114 起该属性非虚，但 postfix 对所有卡都生效，用 Entry 前缀过滤即可。
/// </para>
/// </summary>
public class CardStyleHoverPatch : IPatchMethod
{
    public static string PatchId => "gaoshou_card_style_hover";
    public static string Description => "append the per-card flavor line as the last card hover tip (out of combat only)";
    public static bool IsCritical => false;

    private static readonly ConcurrentDictionary<string, bool> _hasStyle = new();

    private static bool _errorWarned;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(CardModel), nameof(CardModel.HoverTips), HarmonyLib.MethodType.Getter),
    ];

    public static IEnumerable<IHoverTip> Postfix(IEnumerable<IHoverTip> __result, AbstractModel __instance)
    {
        // 悬浮提示构建期间绝不能抛：异常会让原版提示链/布局整体失效（见 ManaColorHoverPatch 的教训）。
        try
        {
            if (__instance is ModCardTemplate card
                && card.CombatState == null
                && card.Id?.Entry is { } entry
                && entry.StartsWith("GAOSHOU_CARD", StringComparison.Ordinal)
                && HasStyle(entry))
            {
                // 就地物化：既保证追加顺序，也让延迟枚举里的异常落在这个 try 里。
                var tips = (__result ?? Enumerable.Empty<IHoverTip>()).ToList();
                tips.Add(new HoverTip(
                    new LocString("cards", entry + ".style"),
                    (Texture2D)null!));
                return tips;
            }
        }
        catch (Exception e)
        {
            if (!_errorWarned)
            {
                _errorWarned = true;
                Entry.Logger.Warn($"[CardStyle] style tip skipped after an error: {e.Message}");
            }
        }

        return __result ?? Enumerable.Empty<IHoverTip>();
    }

    private static bool HasStyle(string entry) =>
        _hasStyle.GetOrAdd(entry, static e => new LocString("cards", e + ".style").Exists());
}
