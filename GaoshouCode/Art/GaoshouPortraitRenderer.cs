using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Gaoshou.Keywords;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace Gaoshou.Art;

public enum PortraitLayout { Normal, Ancient }

/// <summary>Shared renderer for native cards, generated cards and previews. Call on the Godot UI thread.</summary>
public static class GaoshouPortraitRenderer
{
    private const string Root = Entry.ResPath + "/images/portrait_layers";
    private static readonly Color Paper = Color.FromHtml("ebceb0");
    internal const float ArtworkScale = .9f;
    internal const float DualPaperTint = .09f;

    /// <summary>
    /// 素材级版面微调：纵向位移，单位 = 卡面高度的比例（负数 = 上移）。
    ///
    /// ⚠️ 键是 **art id（素材身份）**，不是卡牌类型 —— 东尼算法会打乱"卡牌 ↔ 素材"的对应关系，
    /// 任何位置调整都必须挂在素材上，才会跟着素材走（挂在卡牌上就会跟着卡走，被打乱后错位）。
    /// 运行时按卡牌实际属性（颜色 / 稀有度布局）合成，所以偏移在合成阶段施加，而不是改成品 PNG。
    /// </summary>
    private static readonly Dictionary<string, float> ArtShift = new(StringComparer.Ordinal)
    {
        ["sword_dance"] = -.15f,   // 剑舞：核心素材上移 15% 卡牌高度
    };

    internal static float ShiftFor(string artId) =>
        ArtShift.TryGetValue(artId, out var shift) ? shift : 0f;

    private static readonly Lazy<Dictionary<string, string>> NativeArt = new(ReadCatalog);
    private static readonly Lazy<HashSet<string>> ArtIds = new(() => new(NativeArt.Value.Values, StringComparer.Ordinal));
    private static readonly Lazy<Dictionary<string, string>> NativeIds = new(() =>
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var card in ModelDb.AllCards)
            if (TryGetArtId(card, out var artId))
                ids[card.Id.ToString()] = artId;
        return ids;
    });
    private static readonly TextureCache<(string, GaoshouCardColor, PortraitLayout)> Cache = new(48);
    private static readonly TextureCache<(Texture2D, PortraitLayout)> Adapted = new(24);
    private static readonly HashSet<string> Unavailable = new(StringComparer.Ordinal);

    private sealed class TextureCache<TKey>(int capacity) where TKey : notnull
    {
        private readonly Dictionary<TKey, LinkedListNode<(TKey Key, Texture2D Texture)>> entries = new();
        private readonly LinkedList<(TKey Key, Texture2D Texture)> recent = new();

        public bool TryGet(TKey key, [NotNullWhen(true)] out Texture2D? texture)
        {
            if (entries.TryGetValue(key, out var node))
            {
                recent.Remove(node);
                recent.AddFirst(node);
                texture = node.Value.Texture;
                return true;
            }
            texture = null;
            return false;
        }

        public void Store(TKey key, Texture2D texture)
        {
            entries.Add(key, recent.AddFirst((key, texture)));
            if (recent.Count <= capacity) return;
            entries.Remove(recent.Last!.Value.Key);
            recent.RemoveLast();
        }
    }

    public static PortraitLayout LayoutFor(CardModel card) =>
        card.Rarity == CardRarity.Ancient ? PortraitLayout.Ancient : PortraitLayout.Normal;

    private static Dictionary<string, string> ReadCatalog()
    {
        var catalog = new Dictionary<string, string>(StringComparer.Ordinal);
        var path = Root + "/catalog.tsv.bytes";
        if (!Godot.FileAccess.FileExists(path)) return catalog;
        foreach (var entry in Godot.FileAccess.GetFileAsString(path).Split('\n'))
        {
            var columns = entry.TrimEnd('\r').Split('\t');
            if (columns.Length == 2 && columns[0].Length != 0 && columns[1].Length != 0)
                catalog.TryAdd(columns[0], columns[1]);
        }
        return catalog;
    }

    public static bool TryGetArtId(string? originalCardId, [NotNullWhen(true)] out string? artId)
    {
        artId = null;
        return !string.IsNullOrEmpty(originalCardId) && NativeIds.Value.TryGetValue(originalCardId, out artId);
    }

    public static bool TryGetArtId(CardModel card, [NotNullWhen(true)] out string? artId)
    {
        artId = null;
        var type = card.GetType();
        return type.Assembly == typeof(GaoshouPortraitRenderer).Assembly && type.Namespace == "Gaoshou.Cards" &&
            NativeArt.Value.TryGetValue(type.Name, out artId);
    }

    public static bool TryGetPortrait(string artId, GaoshouCardColor color, PortraitLayout layout,
        [NotNullWhen(true)] out Texture2D? texture)
    {
        texture = null;
        if (!ArtIds.Value.Contains(artId) || Unavailable.Contains(artId)) return false;
        var key = (artId, color, layout);
        if (Cache.TryGet(key, out texture)) return true;

        using var art = ReadImage($"{Root}/{artId}.webp.bytes", webp: true);
        using var mask = ReadImage($"{Root}/{artId}_mask.png.bytes", webp: false);
        if (art == null || mask == null || art.GetSize() != mask.GetSize())
        {
            Unavailable.Add(artId);
            Entry.Logger.Warn($"[Portrait] Layers unavailable for {artId} (art {art?.GetSize()}, mask {mask?.GetSize()}); using legacy art.");
            return false;
        }

        var (first, second) = Palette(color);
        var pigment = second != null ? PortraitColorMotion.GetLayer(artId, layout, art, mask) : null;
        Recolor(art, mask, color);
        var paper = second is { } hue ? Paper.Lerp(first.Lerp(hue, .5f), DualPaperTint) : Paper;
        using var composed = FitImage(art, layout, scale: ArtworkScale, background: paper, shift: ShiftFor(artId));
        texture = ImageTexture.CreateFromImage(composed);
        if (pigment != null && second is { } alternate)
            PortraitColorMotion.Register(texture, pigment, first, alternate);
        Cache.Store(key, texture);
        return true;
    }

    /// <summary>Fits third-party art without changing its colors.</summary>
    public static Texture2D FitUncolored(Texture2D source, PortraitLayout layout)
    {
        var key = (source, layout);
        if (Adapted.TryGet(key, out var texture)) return texture;
        using var image = source.GetImage();
        if (!Prepare(image)) return source;
        using var fitted = FitImage(image, layout);
        texture = ImageTexture.CreateFromImage(fitted);
        Adapted.Store(key, texture);
        return texture;
    }

    // Store the compressed bytes as-is in the PCK. In particular, the PNG
    // mask channels are data and must not be transformed by texture import.
    private static Image? ReadImage(string path, bool webp)
    {
        if (!Godot.FileAccess.FileExists(path)) return null;
        var data = Godot.FileAccess.GetFileAsBytes(path);
        var image = new Image();
        if ((webp ? image.LoadWebpFromBuffer(data) : image.LoadPngFromBuffer(data)) == Error.Ok && Prepare(image))
            return image;
        image.Dispose();
        return null;
    }

    private static bool Prepare([NotNullWhen(true)] Image? image)
    {
        if (image == null || image.IsEmpty() || image.IsCompressed() && image.Decompress() != Error.Ok)
            return false;
        image.ClearMipmaps();
        image.Convert(Image.Format.Rgba8);
        return true;
    }

    internal static (Vector2I Canvas, Rect2I Artwork) FitGeometry(Vector2I source, PortraitLayout layout, float scale,
        float shift = 0f)
    {
        int width = layout == PortraitLayout.Ancient ? 760 : 1000;
        int height = layout == PortraitLayout.Ancient ? 1000 : 760;
        float ratio = Math.Min(width / (float)source.X, height / (float)source.Y) * scale;
        var size = new Vector2I(Math.Clamp((int)Math.Round(ratio * source.X), 1, width),
            Math.Clamp((int)Math.Round(ratio * source.Y), 1, height));
        // shift 是卡面高度的比例：上移后允许顶部越界，由 BlitClipped 裁掉越界部分。
        int dy = (int)Math.Round(height * shift);
        return (new Vector2I(width, height),
            new Rect2I(new Vector2I((width - size.X) / 2, (height - size.Y) / 2 + dy), size));
    }

    /// <summary>把已缩放到 artwork.Size 的图层贴到画布，自动裁掉越界部分（shift 可能让 artwork 顶部为负）。</summary>
    internal static void BlitClipped(Image target, Image source, Rect2I artwork, bool blend)
    {
        var src = new Rect2I(Vector2I.Zero, artwork.Size);
        var dst = artwork.Position;
        if (dst.Y < 0)
        {
            src.Position = new Vector2I(src.Position.X, -dst.Y);
            src.Size = new Vector2I(src.Size.X, src.Size.Y + dst.Y);
            dst = new Vector2I(dst.X, 0);
        }
        if (dst.Y + src.Size.Y > target.GetHeight())
            src.Size = new Vector2I(src.Size.X, target.GetHeight() - dst.Y);
        if (src.Size.X <= 0 || src.Size.Y <= 0) return;
        if (blend) target.BlendRect(source, src, dst);
        else target.BlitRect(source, src, dst);
    }

    private static Image FitImage(Image image, PortraitLayout layout, float scale = 1f, Color? background = null,
        float shift = 0f)
    {
        var (canvas, artwork) = FitGeometry(image.GetSize(), layout, scale, shift);
        if (image.GetSize() != artwork.Size)
            image.Resize(artwork.Size.X, artwork.Size.Y, Image.Interpolation.Lanczos);
        var result = Image.CreateEmpty(canvas.X, canvas.Y, false, Image.Format.Rgba8);
        result.Fill(background ?? Paper);
        BlitClipped(result, image, artwork, blend: true);
        return result;
    }

    private static void Recolor(Image image, Image mask, GaoshouCardColor color)
    {
        var pixels = image.GetData();
        var weights = mask.GetData();
        var (first, second) = Palette(color);
        var alternate = second ?? first;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int r = weights[i], g = weights[i + 1], sum = r + g;
            if (sum == 0 || pixels[i + 3] == 0) continue;
            float coverage = Math.Min(sum, 255) / 255f;
            var tint = first.Lerp(alternate, g / (float)sum);
            float value = Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2])) / 255f;
            pixels[i] = Mix(pixels[i], tint.R, value, coverage);
            pixels[i + 1] = Mix(pixels[i + 1], tint.G, value, coverage);
            pixels[i + 2] = Mix(pixels[i + 2], tint.B, value, coverage);
        }
        image.SetData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, pixels);
    }

    private static byte Mix(byte original, float tint, float value, float weight) =>
        (byte)Math.Round(original * (1 - weight) + 255 * tint * value * weight);

    private static readonly Color Red = Color.FromHtml("de3860"), Blue = Color.FromHtml("2879d5"),
        Green = Color.FromHtml("257449"), Purple = Color.FromHtml("9343c9"),
        Gray = Color.FromHtml("9c9382"), Black = Color.FromHtml("27242a");

    public static (Color First, Color? Second) Palette(GaoshouCardColor color) => color switch
    {
        GaoshouCardColor.Red => (Red, null), GaoshouCardColor.Blue => (Blue, null),
        GaoshouCardColor.Green => (Green, null), GaoshouCardColor.Purple => (Purple, null),
        GaoshouCardColor.Black => (Black, null), GaoshouCardColor.RedBlue => (Red, Blue),
        GaoshouCardColor.RedPurple => (Red, Purple), GaoshouCardColor.BluePurple => (Blue, Purple),
        GaoshouCardColor.RedGreen => (Red, Green), GaoshouCardColor.BlueGreen => (Blue, Green),
        GaoshouCardColor.ColorlessPurple => (Gray, Purple), GaoshouCardColor.ColorlessBlack => (Gray, Black),
        _ => (Gray, null)
    };
}
