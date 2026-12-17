using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;
using Gaoshou.Keywords;

namespace Gaoshou.Art;

internal static class PortraitColorMotion
{
    private static readonly Dictionary<(string, PortraitLayout), Texture2D> Layers = new();
    private static readonly Queue<(string, PortraitLayout)> LayerOrder = new();
    private static readonly ConditionalWeakTable<Texture2D, ShaderMaterial> Materials = new();
    private static Shader? _shader;
    private static Shader? _frameShader;
    private static readonly ConditionalWeakTable<TextureRect, PortraitBinding> PortraitBindings = new();
    private static readonly ConditionalWeakTable<TextureRect, FrameBinding> FrameBindings = new();

    private sealed class PortraitBinding
    {
        public ShaderMaterial? Source, Material;
        public Transform2D Coordinates;
    }

    private sealed class FrameBinding
    {
        public Material? Original;
        public ShaderMaterial? Material;
        public GaoshouCardColor Color;
        public bool Gold;
        public Vector2 Size;
    }

    /// <summary>
    /// 主题金（= 游戏 <c>StsColors.gold</c>，也是卡面 [gold] 文字与高光的同一种金）。
    /// 设置里关掉「边框跟随卡牌颜色」后，所有本模组卡牌的边框都改成这个色，统一成主题色。
    /// </summary>
    private static readonly Color ThemeGold = Color.FromHtml("efc851");

    private const string SharedSweep = """
        float split(vec2 p) {
            float across = 0.5 * (p.x + 1.0 - p.y);
            float along = 0.5 * (p.x + p.y);
            float phase = TIME * (TAU / 7.2);
            float center = 0.50 + 0.535 * sin(phase)
                + 0.035 * cos(phase) * sin(TAU * 1.3 * along + phase);
            return smoothstep(center - 0.035, center + 0.035, across);
        }
        """;

    private const string ShaderCode = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform sampler2D pigment : filter_linear, repeat_disable;
        uniform vec3 primary_hue;
        uniform vec3 secondary_hue;
        uniform float paper_tint;
        uniform vec2 card_origin = vec2(0.0);
        uniform vec2 card_x = vec2(1.0, 0.0);
        uniform vec2 card_y = vec2(0.0, 1.0);
        varying vec4 portrait_modulate;
        """ + SharedSweep + """
        void vertex() {
            portrait_modulate = COLOR;
        }

        void fragment() {
            vec4 base = texture(TEXTURE, UV);
            vec3 baked = texture(pigment, UV).rgb;
            float t = split(card_origin + UV.x * card_x + UV.y * card_y);
            // Replace the baked secondary-color contribution with the moving split.
            // The paper starts at the palette midpoint; correct only the fraction
            // still visible through the artwork.
            float delta = t * (baked.r + baked.g) - baked.g
                + (1.0 - baked.b) * paper_tint * (t - 0.5);
            vec3 recolored = base.rgb + delta * (secondary_hue - primary_hue);
            COLOR = vec4(clamp(recolored, vec3(0.0), vec3(1.0)), base.a) * portrait_modulate;
        }
        """;

    private const string OuterFrameShader = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform vec3 primary_hue;
        uniform vec3 secondary_hue;
        uniform bool dual;
        uniform bool ancient_frame;
        uniform vec2 frame_size = vec2(1.0);
        varying vec2 frame_point;
        varying vec4 frame_modulate;
        """ + SharedSweep + """
        void vertex() {
            frame_modulate = COLOR;
            frame_point = VERTEX / frame_size;
        }
        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            vec3 hue = mix(primary_hue, secondary_hue, dual ? split(frame_point) : 0.0);
            float value = max(tex.r, max(tex.g, tex.b));
            float chroma = value - min(tex.r, min(tex.g, tex.b));
            float weight = ancient_frame ? 0.68 * smoothstep(0.08, 0.45, value)
                                         : smoothstep(0.07, 0.25, chroma);
            COLOR = vec4(mix(tex.rgb, hue * value, weight), tex.a) * frame_modulate;
        }
        """;

    internal static Texture2D GetLayer(string artId, PortraitLayout layout, Image art, Image mask)
    {
        if (Layers.TryGetValue((artId, layout), out var fitted)) return fitted;

        var (canvas, artwork) = GaoshouPortraitRenderer.FitGeometry(art.GetSize(), layout,
            GaoshouPortraitRenderer.ArtworkScale, GaoshouPortraitRenderer.ShiftFor(artId));
        var source = art.GetSize();
        var weights = mask.GetData();
        var pixels = art.GetData();
        var layerData = new byte[pixels.Length / 4 * 3];
        for (int src = 0, dst = 0; src < pixels.Length; src += 4, dst += 3)
        {
            layerData[dst + 2] = pixels[src + 3];
            int sum = weights[src] + weights[src + 1];
            if (sum == 0 || pixels[src + 3] == 0) continue;
            int max = Math.Max(pixels[src], Math.Max(pixels[src + 1], pixels[src + 2]));
            float factor = (max / 255f) * (pixels[src + 3] / 255f) * Math.Min(1f, 255f / sum);
            layerData[dst] = (byte)Math.Round(weights[src] * factor);
            layerData[dst + 1] = (byte)Math.Round(weights[src + 1] * factor);
        }
        using var layer = Image.CreateFromData(source.X, source.Y, false, Image.Format.Rgb8, layerData);
        if (layer.GetSize() != artwork.Size)
            layer.Resize(artwork.Size.X, artwork.Size.Y, Image.Interpolation.Lanczos);
        using var full = Image.CreateEmpty(canvas.X, canvas.Y, false, Image.Format.Rgb8);
        full.Fill(Colors.Black);
        GaoshouPortraitRenderer.BlitClipped(full, layer, artwork, blend: false);
        fitted = ImageTexture.CreateFromImage(full);
        Layers.Add((artId, layout), fitted);
        LayerOrder.Enqueue((artId, layout));
        if (LayerOrder.Count > 48) Layers.Remove(LayerOrder.Dequeue());
        return fitted;
    }

    internal static void Register(Texture2D portrait, Texture2D layer, Color first, Color second)
    {
        var material = new ShaderMaterial { Shader = _shader ??= new Shader { Code = ShaderCode } };
        material.SetShaderParameter("pigment", layer);
        material.SetShaderParameter("primary_hue", new Vector3(first.R, first.G, first.B));
        material.SetShaderParameter("secondary_hue", new Vector3(second.R, second.G, second.B));
        material.SetShaderParameter("paper_tint", GaoshouPortraitRenderer.DualPaperTint);
        Materials.Add(portrait, material);
    }

    internal static void Apply(TextureRect rect, TextureRect frame, bool visible)
    {
        var current = rect.Material;
        bool ours = IsOurPortraitMaterial(current);
        if (!visible || rect.Texture is not { } texture || !Materials.TryGetValue(texture, out var motion))
        {
            if (ours) rect.Material = null;
            return;
        }
        // Locked cards and other visual effects can own the portrait material.
        if (current != null && !ours) return;
        var binding = PortraitBindings.GetOrCreateValue(rect);
        if (binding.Source != motion)
        {
            binding.Source = motion;
            binding.Material = (ShaderMaterial)motion.Duplicate();
            binding.Coordinates = default;
        }
        var relative = frame.GetGlobalTransform().AffineInverse() * rect.GetGlobalTransform();
        var frameSize = frame.Size;
        var coordinates = frameSize.X > 0 && frameSize.Y > 0
            ? new Transform2D(relative.X * rect.Size.X / frameSize, relative.Y * rect.Size.Y / frameSize, relative.Origin / frameSize)
            : Transform2D.Identity;
        if (!coordinates.IsEqualApprox(binding.Coordinates))
        {
            binding.Coordinates = coordinates;
            binding.Material!.SetShaderParameter("card_origin", coordinates.Origin);
            binding.Material.SetShaderParameter("card_x", coordinates.X);
            binding.Material.SetShaderParameter("card_y", coordinates.Y);
        }
        if (current != binding.Material) rect.Material = binding.Material;
    }

    private static bool IsOurPortraitMaterial(Material? material) =>
        _shader != null && material is ShaderMaterial shader && shader.Shader == _shader;

    /// <summary>
    /// 外框（卡牌边框）上色。<paramref name="color" /> 为 null ⇒ 还原成原版材质（原版卡 / 非本模组卡不碰）。
    /// <paramref name="gold" /> 为 true ⇒ 不跟随卡牌颜色，统一用 <see cref="ThemeGold" />（设置开关关闭时）。
    /// </summary>
    internal static void ApplyOuterFrame(TextureRect frame, GaoshouCardColor? color, bool ancient, bool gold = false)
    {
        if (color is not { } hue)
        {
            if (FrameBindings.TryGetValue(frame, out var old) && old.Material != null && frame.Material == old.Material)
                frame.Material = old.Original;
            return;
        }
        var binding = FrameBindings.GetOrCreateValue(frame);
        if (binding.Material == null || frame.Material != binding.Material)
            binding.Original = frame.Material;
        if (binding.Material == null || binding.Color != hue || binding.Gold != gold)
        {
            binding.Color = hue;
            binding.Gold = gold;
            // 金色档：主色换成主题金、不参与双色（dual）分割 ⇒ 所有卡一个颜色。
            var (first, second) = gold
                ? (ThemeGold, (Color?)null)
                : GaoshouPortraitRenderer.Palette(hue);
            var alternate = second ?? first;
            var material = new ShaderMaterial { Shader = _frameShader ??= new Shader { Code = OuterFrameShader } };
            material.SetShaderParameter("primary_hue", new Vector3(first.R, first.G, first.B));
            material.SetShaderParameter("secondary_hue", new Vector3(alternate.R, alternate.G, alternate.B));
            material.SetShaderParameter("dual", second != null);
            material.SetShaderParameter("ancient_frame", ancient);
            binding.Material = material;
            binding.Size = default;
        }
        if (frame.Size != binding.Size)
        {
            binding.Size = frame.Size;
            binding.Material.SetShaderParameter("frame_size", frame.Size.Max(Vector2.One));
        }
        if (frame.Material != binding.Material) frame.Material = binding.Material;
    }
}
