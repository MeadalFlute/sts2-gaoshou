using Gaoshou.Art;
using Gaoshou.Keywords;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Patching.Models;

namespace Gaoshou.Patches;

public sealed class RuntimePortraitPatch : IPatchMethod
{
    public static string PatchId => "gaoshou_runtime_portrait";
    public static string Description => "compose migrated Gaoshou card art using its displayed color and layout";
    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(CardModel), nameof(CardModel.Portrait), MethodType.Getter),
        new(typeof(CardModel), nameof(CardModel.BigPortrait), MethodType.Getter),
    ];

    public static void Postfix(CardModel __instance, ref Texture2D __result)
    {
        if (!GaoshouPortraitRenderer.TryGetArtId(__instance, out var artId) ||
            !GaoshouPortraitRenderer.TryGetPortrait(artId, GaoshouFlowTracker.GetColor(__instance),
                GaoshouPortraitRenderer.LayoutFor(__instance), out var texture))
            return;
        __result = texture;
    }
}
