using System.Collections.Concurrent;
using System.Reflection;
using MegaCrit.Sts2.Core.Models;

namespace Gaoshou.Keywords;

/// <summary>Cards with an instance or run dependent color can implement this directly.</summary>
public interface IGaoshouCardColorSource
{
    GaoshouCardColor CardColor { get; }
}

public static class GaoshouCardColors
{
    // Cache the accessor only. Even the same model object can resolve a different color in a new run.
    private static readonly ConcurrentDictionary<Type, PropertyInfo?> Accessors = new();

    public static bool TryGet(CardModel card, out GaoshouCardColor color)
    {
        if (PhantomColorRegistry.TryGet(card, out color))
            return true;
        if (card is IGaoshouCardColorSource source)
        {
            color = source.CardColor;
            return true;
        }
        var accessor = Accessors.GetOrAdd(card.GetType(), static type =>
        {
            var p = type.GetProperty("CardColor", BindingFlags.Public | BindingFlags.Instance);
            return p?.PropertyType == typeof(GaoshouCardColor) && p.GetMethod != null &&
                p.GetIndexParameters().Length == 0 ? p : null;
        });
        if (accessor?.GetValue(card) is not GaoshouCardColor value)
            return false;
        color = value;
        return true;
    }
}
