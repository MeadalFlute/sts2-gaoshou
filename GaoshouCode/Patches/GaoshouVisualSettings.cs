using System;
using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using STS2RitsuLib.Models;
using STS2RitsuLib;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Visuals.Definition;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

namespace Gaoshou.Patches;

[RegisterSingleton]
public sealed class GaoshouVisualSettings : HookedSingletonModel
{
    public const string DataKey = "gaoshou_visual_settings";

    // ⚠️ 必须和 GaoshouTutorialSettings 的 "settings.json" **分开**：RitsuLib 的持久化条目是
    // (文件名, scope) → 一个模型，两个不同的 DataKey 共用一个文件名会互相覆盖（后写的把前一个的
    // JSON 顶掉，重载时对方只剩默认值）✗。
    private const string DataFile = "visual_settings.json";

    /// <summary>形象来源：继承原版储君（白模占位）。</summary>
    public const string ModePlaceholder = "placeholder";

    /// <summary>形象来源：使用高手静态立绘（只有待机 / 死亡两张静态图，**不做帧动画**）。</summary>
    public const string ModeStatic = "static";

    // 保留旧设置的序列化值。所有动画档位都走混合骨骼，忽略旧配置的 AnimSet。
    public const string ModeFrames = "frames";

    /// <summary>人物选择背景：图一（战斗姿态）。</summary>
    public const string BgBattle = "battle";

    /// <summary>人物选择背景：图二（湖边垂钓）。</summary>
    public const string BgFishing = "fishing";

    /// <summary>战斗视觉场景（Node2D + Sprite2D，见 scenes/characters/gaoshou_visuals.tscn）。</summary>
    public const string StaticVisualsScenePath = Entry.ResPath + "/scenes/characters/gaoshou_visuals.tscn";

    /// <summary>待机帧贴图（512×512，人物高 330，脚底落在 y=456）。</summary>
    public const string IdleTexturePath = Entry.ResPath + "/images/characters/Gaoshou_char_idle.png";

    /// <summary>死亡帧贴图（512×512，贴地边对齐 y=456）。</summary>
    public const string DeadTexturePath = Entry.ResPath + "/images/characters/Gaoshou_char_dead.png";

    /// <summary>非战斗场景使用的死亡帧数（Gaoshou_char_die_h3_1..N.png）。</summary>
    public const int DieFrameCount = 16;

    /// <summary>非战斗死亡每帧时长（秒）。16 × 0.11s = 1.76 秒。</summary>
    public const float DieFrameSeconds = 0.11f;

    /// <summary>非战斗死亡帧贴图路径（640×512，底边 y=456，中心 x=320）。</summary>
    public static string DieFramePath(int frame)
    {
        return Entry.ResPath + "/images/characters/Gaoshou_char_die_h3_" + frame + ".png";
    }

    public const double HurtHoldSecondsDefault = 0.8;
    public const double ComboSpeedScaleMin = 0.25;
    public const double ComboSpeedScaleMax = 2.0;
    public const double ComboSpeedScaleDefault = 0.5;
    public static float ComboSpeedScale => (float)Clamp(Current().ComboSpeedScale, ComboSpeedScaleMin, ComboSpeedScaleMax);

    /// <summary>加速模式下的动画时长倍率默认值（0.5 = 时长减半 = 两倍速）。</summary>
    public const double FastModeAnimScaleDefault = 0.5;
    public const double FastModeAnimScaleMin = 0.2;
    public const double FastModeAnimScaleMax = 1.0;

    public static float GameFastModeScale
    {
        get
        {
            try
            {
                var prefs = SaveManager.Instance?.PrefsSave;
                if (prefs == null)
                    return 1f;

                var scale = (float)Clamp(Current().FastModeAnimScale,
                                         FastModeAnimScaleMin, FastModeAnimScaleMax);
                return prefs.FastMode switch
                {
                    FastModeType.Fast => scale,
                    FastModeType.Instant => scale * 0.4f,
                    _ => 1f,
                };
            }
            catch
            {
                return 1f;
            }
        }
    }

    /// <summary>商店形象贴图（1024×768，人物在画布中央偏左）。</summary>
    public const string ShopTexturePath = Entry.ResPath + "/images/characters/Gaoshou_char_shop.png";

    /// <summary>营火休息形象贴图（1024×1024，坐姿，人物底边 y=967，坐面 y≈735）。</summary>
    public const string RestTexturePath = Entry.ResPath + "/images/characters/Gaoshou_char_rest.png";

    public const string HandPointTexturePath = Entry.ResPath + "/images/hands/Gaoshou_hand_point.png";
    public const string HandRockTexturePath = Entry.ResPath + "/images/hands/Gaoshou_hand_rock.png";
    public const string HandPaperTexturePath = Entry.ResPath + "/images/hands/Gaoshou_hand_paper.png";
    public const string HandScissorsTexturePath = Entry.ResPath + "/images/hands/Gaoshou_hand_scissors.png";

    public static readonly VisualNodeStyle RestStyle = VisualNodeStyle.Create(
        position: new Vector2(-43f, -19f), scale: new Vector2(0.407f, 0.407f));

    /// <summary>商店（思考姿态）的显示样式：人物底边 y=754 / 水平中心 x=482.5 对齐节点原点。</summary>
    public static readonly VisualNodeStyle ShopStyle = VisualNodeStyle.Create(
        position: new Vector2(20f, -252f), scale: new Vector2(0.68f, 0.68f));

    /// <summary>
    /// 商店/营火里「放弃游戏」时切到的尸体图样式：512×512 画布的贴地边在 y=456，
    /// 居中贴图时它在中心下方 200px，所以上移 200 让贴地边落到节点原点。
    /// </summary>
    public static readonly VisualNodeStyle CorpseStyle = VisualNodeStyle.Create(
        position: new Vector2(0f, -200f));

    /// <summary>
    /// 商店 / 假商人里「放弃游戏」播放**死亡帧序列**时用的样式
    /// （挂在 merchant cue 集的 <c>die</c> 上，见 <c>GaoshouCharacter</c> 的 <c>WorldProceduralVisuals</c>）。
    ///
    /// 【为什么不能直接用 <see cref="CorpseStyle" />】那条是给**单张静态尸体图**（512×512）用的。
    /// 死亡帧序列是 640×512、地面线 y=456、人物中心 x=320 —— 与 <see cref="CorpseStyle" /> 同一套落位约定，
    /// 所以 position 仍取 (0, -200) 让贴地边落到节点原点。
    ///
    /// 【scale 为什么就是 <c>ShopStyle</c> 的 0.68】死亡帧与站姿/待机帧**本来就是同一套世界尺度**
    /// （两者的源视频都用同一个 TARGET_HEIGHT=331 归一化），所以**沿用站立姿态的 scale** 即正确，
    /// 不需要任何额外补偿 ✓。直接写 0.68 而不是省略，是为了不依赖"帧序列会不会继承上一帧的 scale"。
    ///
    /// ⚠️【曾经踩过的坑】初版这里写了 scale=1.484，依据是"商店立绘人物高 729 × 0.68 ≈ 496px，
    ///    而死亡首帧人物高 334 ⇒ 要 496/334 才等高"。**那是错的**：商店立绘是**放大过的头像式立绘**
    ///    （1024×768 里人物就占 729 高），拿它去反推死亡帧的 scale 等于把立绘的放大倍数又算了一遍 ✗
    ///    ⇒ 实机表现为"一播死亡动画就变大"，且**普通商人与假商人症状完全相同**（同一份样式）——
    ///    这也正好反证了它和父容器 scale 无关。
    /// </summary>
    public static readonly VisualNodeStyle MerchantDeathStyle = VisualNodeStyle.Create(
        position: new Vector2(0f, -200f), scale: new Vector2(0.68f, 0.68f));

    /// <summary>人物选择背景场景：战斗姿态（2560×1440 全屏图）。</summary>
    public const string SelectBgBattleScenePath = Entry.ResPath + "/scenes/characters/gaoshou_select_bg_a.tscn";

    /// <summary>人物选择背景场景：湖边垂钓（2560×1440 全屏图）。</summary>
    public const string SelectBgFishingScenePath = Entry.ResPath + "/scenes/characters/gaoshou_select_bg_b.tscn";

    public override bool ShouldReceiveCombatHooks => false;

    // 设置值缓存：AssetProfile 每次取值都会读到，不能每次都走数据存储反序列化。
    private static GaoshouVisualSettingsData? _cache;

    public GaoshouVisualSettings() : base(HookedSingletonModel.HookType.None)
    {
        RegisterDataStore();
        MigrateLegacyVisualMode();

        RitsuLibFramework.RegisterModSettings(
            Entry.ModId,
            page => page
                .WithSortOrder(120)
                .AsChildOf("gaoshou_main")
                .WithTitle(T("角色形象", "Character Visuals"))
                .WithDescription(T(
                    "选择高手的战斗形象，以及人物选择界面的背景。",
                    "Choose Gaoshou's combat visuals and the character-select background."))
                .AddSection("visual_mode", section =>
                {
                    section.WithTitle(T("形象来源", "Visual Source"));
                    // ⚠️【2026-09-27 描述精简】用户要求：**删除对静态图 / 帧序列的描述**。
                    //   原因：那段说明把两个内部模式的差异讲给玩家听，但玩家只需要知道
                    //   "用不用高手的形象"，模式细节属于实现、不该占设置页版面 ✗。
                    //   所以这里只保留一句"影响范围"，两个选项名也已简化（见下）✓。
                    section.AddChoice(
                        "visual_mode",
                        T("角色形象", "Character visuals"),
                        VisualModeBinding(),
                        [
                            new(ModePlaceholder, T("继承储君（占位）", "Regent placeholder")),
                            new(ModeStatic, T("使用高手形象", "Use Gaoshou visuals")),
                            new(ModeFrames, T("使用高手形象（动画）", "Use Gaoshou visuals (animated)")),
                        ],
                        T(
                            "影响范围：战斗、商店、火堆、宝箱、死亡。",
                            "Affects: combat, shop, campfire, treasure, death."),
                        ModSettingsChoicePresentation.Dropdown);
                })
                .AddSection("frame_sequence", section =>
                {
                    section.WithTitle(T("动画选项", "Animation Options"));
                    // ⚠️【2026-09-27 描述大幅精简】用户要求：
                    //   * 段落说明只讲**核心功能**，大意 = "设置动画状态机返回 stance 前等待其他指令的时间"；
                    //   * 每个子选项的描述**控制在一句话、一行、25 字以内**。
                    //   原因：旧文案是一大段机制解释（"每命中一段发一次 Attack""停在落点判定"…），
                    //   属于开发细节，玩家只想快速知道"这个滑条是干什么的"✗。
                    section.AddParagraph(
                        "frame_sequence_note",
                        T(
                            "设置动画状态机返回站姿前，等待其他指令的时间。",
                            "How long the animation waits for further input before returning to the stance."));
                    section.AddSlider(
                        "multihit_wait",
                        T("多段攻击等待时间（拳）", "Multi-hit wait (punches)"),
                        MultiHitWaitBinding(),
                        0.1,
                        2.0,
                        0.05,
                        static v => v.ToString("0.00") + " s",
                        T("出拳后等待下一次命中的时间。", "Wait after a punch for the next hit."));
                    section.AddSlider(
                        "sweep_wait",
                        T("横扫落点等待时间（收刀前）", "AoE sweep wait (before sheathing)"),
                        SweepHoldBinding(),
                        0.05,
                        1.0,
                        0.05,
                        static v => v.ToString("0.00") + " s",
                        T("横扫砍完后等待下一段的时间。", "Wait after a sweep for the next segment."));
                    // 连击速度只作用于多段拳击。
                    section.AddSlider(
                        "combo_speed",
                        T("连击速度（连续攻击动画）", "Combo speed (continuous-attack animation)"),
                        ComboSpeedBinding(),
                        ComboSpeedScaleMin,
                        ComboSpeedScaleMax,
                        0.05,
                        static v => v.ToString("0.00") + "×",
                        T("连续攻击动画的整体快慢。", "Overall speed of the continuous-attack animation."));
                    // 加速模式动画倍率：只在**游戏自己的加速模式开启时**生效（Normal/关 时无影响）。
                    // ⚠️ 描述必须≤一行 25 字（用户的硬要求，见上面 2026-09-27 那条注释）。
                    section.AddSlider(
                        "fastmode_scale",
                        T("加速模式攻击动画倍率", "Fast-mode attack animation scale"),
                        FastModeAnimScaleBinding(),
                        FastModeAnimScaleMin,
                        FastModeAnimScaleMax,
                        0.05,
                        static v => v.ToString("0.00") + "×",
                        T("开加速模式时攻击动画的时长倍率。", "Attack duration scale while fast mode is on."));
                    // 受击保持护架时间：受击回正走完之后才开始计时，到点才放下护架。
                    section.AddSlider(
                        "hurt_hold",
                        T("受击后保持护架时间", "Guard hold after being hit"),
                        HurtHoldBinding(),
                        0.1,
                        2.5,
                        0.05,
                        static v => v.ToString("0.00") + " s",
                        T("回正后保持护架多久才放下。", "How long the guard is held before lowering it."));
                })
                .AddSection("select_bg", section =>
                {
                    section.WithTitle(T("人物选择背景", "Character-Select Background"));
                    section.AddParagraph(
                        "select_bg_note",
                        T(
                            "只要不是「继承储君」就生效；选「继承储君」时沿用原版的储君背景。\n" +
                            "改动在重新进入人物选择界面（或重新选择该角色）时生效。",
                            "Applies whenever the Regent placeholder is not selected; the placeholder keeps the vanilla background.\n" +
                            "Changes apply when the character-select screen is opened again."));
                    section.AddChoice(
                        "select_bg",
                        T("人物选择立绘", "Character-select art"),
                        SelectBgBinding(),
                        [
                            new(BgBattle, T("图一：战斗姿态", "Art 1: battle stance")),
                            new(BgFishing, T("图二：湖边垂钓", "Art 2: fishing by the pond")),
                        ],
                        presentation: ModSettingsChoicePresentation.Dropdown);
                }),
            pageId: "gaoshou_visuals");

        // ── 卡牌外观：目前只有「边框是否跟随卡牌颜色」一项 ──
        // 独立成一页而不是塞进「角色形象」：那一页讲的是高手这个角色的立绘/背景，卡牌外观是另一类东西。
        // 数据仍然写在同一个 GaoshouVisualSettingsData 里（同一个数据键），不额外开存档文件。
        RitsuLibFramework.RegisterModSettings(
            Entry.ModId,
            page => page
                .WithSortOrder(125)
                .AsChildOf("gaoshou_main")
                .WithTitle(T("卡牌外观", "Card Appearance"))
                .WithDescription(T(
                    "本模组卡牌的边框配色。",
                    "How the frames of this mod's cards are colored."))
                .AddSection("card_frame", section =>
                {
                    section.WithTitle(T("卡牌边框", "Card Frame"));
                    section.AddParagraph(
                        "card_frame_note",
                        T(
                            "本模组卡牌的边框默认跟随卡牌自己的颜色属性（红/蓝/紫/绿/双色）。\n" +
                            "关闭后所有卡牌边框统一使用金色（主题色）。",
                            "By default a mod card's frame takes the card's own color (red/blue/purple/green/dual).\n" +
                            "When off, every frame uses the theme gold instead."));
                    section.AddToggle(
                        "card_frame_color",
                        T("边框跟随卡牌颜色", "Frame follows card color"),
                        CardFrameColorBinding(),
                        T("关闭后统一使用金色（主题色）。", "When off, all frames use the theme gold."));
                }),
            pageId: "gaoshou_card_visuals");
    }

    // ---------------- 读取（给角色 AssetProfile 用） ----------------

    /// <summary>是否使用高手自己的形象（静态或动画）；false = 继承原版储君白模。</summary>
    public static bool UseStaticVisuals =>
        string.Equals(Current().VisualMode, ModeStatic, StringComparison.OrdinalIgnoreCase) ||
        UseHybridMotion;

    /// <summary>
    /// 卡牌边框是否跟随卡牌的颜色属性（**默认开**）。关闭时所有本模组卡牌的边框统一用主题金
    /// （见 <c>PortraitColorMotion.ThemeGold</c>），原版卡不受影响。
    /// 读取点只有 <see cref="PortraitColorMotionPatch" />，每次卡牌刷新都会走 ⇒ 这里必须走缓存。
    /// </summary>
    public static bool CardFrameColorEnabled => Current().CardFrameColor;

    public static bool UseHybridMotion =>
        string.Equals(Current().VisualMode, ModeFrames, StringComparison.OrdinalIgnoreCase);

    /// <summary>拳：出拳后停在架势里等下一次命中的时间（秒）。设置页「多段攻击动画等待时间（拳）」。</summary>
    public static float GuardHoldSeconds => (float)Clamp(Current().MultiHitWaitSeconds, 0.1, 2.0);

    /// <summary>横扫：每刀砍完后停在落点上等下一段的时间（秒）。设置页「横扫落点等待时间（收刀前）」。</summary>
    public static float AoeHoldSeconds => (float)Clamp(Current().SweepHoldSeconds, 0.05, 1.0);

    public static float HurtHoldSeconds => (float)Clamp(Current().HurtHoldSeconds, 0.1, 2.5);

    /// <summary>手改 JSON 也別让值跑到滑条范围外（滑条本身会约束，这里只是兜底）。</summary>
    private static double Clamp(double value, double min, double max)
    {
        return double.IsFinite(value) ? Math.Clamp(value, min, max) : min;
    }

    /// <summary>人物选择背景场景路径；继承储君时返回 null，交给占位角色补齐。</summary>
    public static string? CharacterSelectBgPath => !UseStaticVisuals
        ? null
        : string.Equals(Current().SelectBg, BgFishing, StringComparison.OrdinalIgnoreCase)
            ? SelectBgFishingScenePath
            : SelectBgBattleScenePath;

    /// <summary>写设置时清缓存（RitsuLib 写完值后会广播）。</summary>
    internal static void InvalidateCache()
    {
        _cache = null;
    }

    // ---------------- 内部 ----------------

    private static void RegisterDataStore()
    {
        var store = RitsuLibFramework.GetDataStore(Entry.ModId);
        using (RitsuLibFramework.BeginModDataRegistration(Entry.ModId, false))
        {
            store.Register(DataKey, DataFile, SaveScope.Global,
                static () => new GaoshouVisualSettingsData(), true);
        }

        // 写入后让缓存失效，保证下一次拼 AssetProfile 时读到最新值。
        ModSettingsBindingWriteEvents.ValueWritten += binding =>
        {
            if (!string.Equals(binding.ModId, Entry.ModId, StringComparison.Ordinal) ||
                !string.Equals(binding.DataKey, DataKey, StringComparison.Ordinal))
                return;

            InvalidateCache();

            // 「边框跟随卡牌颜色」是纯观感开关，改完必须**当场**重刷屏幕上已有的卡牌边框，
            // 否则手牌/牌库里的卡会一直保持旧颜色（它们要等下一次 UpdatePortrait 才更新）。
            // 只在值真的变了的时候刷：这个数据键也会被动画滑条写，拖动滑条不该触发整棵节点树遍历。
            var frameColor = Current().CardFrameColor;
            if (_lastCardFrameColor != frameColor)
            {
                _lastCardFrameColor = frameColor;
                PortraitColorMotionPatch.RefreshAllCardFrames();
            }
        };
    }

    /// <summary>上一次见到的「边框跟随卡牌颜色」值，用来判断这次写入是否真的改了这个开关（null = 还没读过）。</summary>
    private static bool? _lastCardFrameColor;

    /// <summary>
    /// 一次性迁移：老版本的形象来源只有 placeholder / static 两项，而当时的 static **本身就是**
    /// "静态立绘 + 帧动画"。现在拆成 static（纯静态立绘）与 frames（PNG 帧序列）之后，第一次读到
    /// 老的 static 必须按 frames 处理并写回，否则老存档会突然一点战斗动画都没有 ✗。
    /// 见 <see cref="GaoshouVisualSettingsData.VisualModeSplitMigrated" />。
    /// </summary>
    private static void MigrateLegacyVisualMode()
    {
        try
        {
            var store = RitsuLibFramework.GetDataStore(Entry.ModId);
            if (store.Get<GaoshouVisualSettingsData>(DataKey).VisualModeSplitMigrated)
                return;

            store.Modify<GaoshouVisualSettingsData>(DataKey, data =>
            {
                if (!data.VisualModeSplitMigrated &&
                    string.Equals(data.VisualMode, ModeStatic, StringComparison.OrdinalIgnoreCase))
                {
                    data.VisualMode = ModeFrames;
                }

                data.VisualModeSplitMigrated = true;
            });
            store.Save(DataKey);          // Modify 只改内存 + 广播，落盘要显式 Save
            InvalidateCache();
            Entry.Logger.Info(
                $"[GaoshouVisualSettings] legacy visual mode migrated -> {Current().VisualMode}");
        }
        catch (Exception e)
        {
            Entry.Logger.Error($"[GaoshouVisualSettings] legacy visual mode migration failed: {e.Message}");
        }
    }

    private static GaoshouVisualSettingsData Current()
    {
        try
        {
            return _cache ??= RitsuLibFramework.GetDataStore(Entry.ModId)
                .Get<GaoshouVisualSettingsData>(DataKey);
        }
        catch (Exception e)
        {
            Entry.Logger.Error($"[GaoshouVisualSettings] read failed: {e.Message}");
            return new GaoshouVisualSettingsData();
        }
    }

    private static IModSettingsValueBinding<string> VisualModeBinding()
    {
        return ModSettingsBindings.Global<GaoshouVisualSettingsData, string>(
            Entry.ModId,
            DataKey,
            static data => data.VisualMode,
            static (data, value) => data.VisualMode = value);
    }

    private static IModSettingsValueBinding<string> SelectBgBinding()
    {
        return ModSettingsBindings.Global<GaoshouVisualSettingsData, string>(
            Entry.ModId,
            DataKey,
            static data => data.SelectBg,
            static (data, value) => data.SelectBg = value);
    }

    private static IModSettingsValueBinding<double> MultiHitWaitBinding()
    {
        return ModSettingsBindings.Global<GaoshouVisualSettingsData, double>(
            Entry.ModId,
            DataKey,
            static data => data.MultiHitWaitSeconds,
            static (data, value) => data.MultiHitWaitSeconds = value);
    }

    private static IModSettingsValueBinding<double> SweepHoldBinding()
    {
        return ModSettingsBindings.Global<GaoshouVisualSettingsData, double>(
            Entry.ModId,
            DataKey,
            static data => data.SweepHoldSeconds,
            static (data, value) => data.SweepHoldSeconds = value);
    }

    /// <summary>加速模式下横扫动画的时长倍率滑条的绑定。见 <see cref="GameFastModeScale" />。</summary>
    private static IModSettingsValueBinding<double> FastModeAnimScaleBinding()
    {
        return ModSettingsBindings.Global<GaoshouVisualSettingsData, double>(
            Entry.ModId,
            DataKey,
            static data => data.FastModeAnimScale,
            static (data, value) => data.FastModeAnimScale = value);
    }

    /// <summary>受击后保持护架时间滑条的绑定。见 <see cref="HurtHoldSeconds" />。</summary>
    private static IModSettingsValueBinding<double> HurtHoldBinding()
    {
        return ModSettingsBindings.Global<GaoshouVisualSettingsData, double>(
            Entry.ModId,
            DataKey,
            static data => data.HurtHoldSeconds,
            static (data, value) => data.HurtHoldSeconds = value);
    }

    /// <summary>连击速度（连续攻击循环动画的整体快慢）滑条的绑定。见 <see cref="ComboSpeedScale" />。</summary>
    private static IModSettingsValueBinding<double> ComboSpeedBinding()
    {
        return ModSettingsBindings.Global<GaoshouVisualSettingsData, double>(
            Entry.ModId,
            DataKey,
            static data => data.ComboSpeedScale,
            static (data, value) => data.ComboSpeedScale = value);
    }

    /// <summary>「边框跟随卡牌颜色」开关的绑定。见 <see cref="CardFrameColorEnabled" />。</summary>
    private static IModSettingsValueBinding<bool> CardFrameColorBinding()
    {
        return ModSettingsBindings.Global<GaoshouVisualSettingsData, bool>(
            Entry.ModId,
            DataKey,
            static data => data.CardFrameColor,
            static (data, value) => data.CardFrameColor = value);
    }

    private static ModSettingsText T(string zh, string en)
    {
        // 随游戏当前语言出文案：zhs 用中文，其余用英文。
        var isZh = string.Equals(LocManager.Instance.Language, "zhs", StringComparison.OrdinalIgnoreCase);
        return ModSettingsText.Literal(isZh ? zh : en);
    }
}

/// <summary>设置项的数据模型（JSON 存在模组数据存储里）。</summary>
public sealed class GaoshouVisualSettingsData
{
    public string VisualMode { get; set; } = GaoshouVisualSettings.ModeFrames;

    /// <summary>拳：出拳后停在架势里等下一次命中的时间（秒）。设置页滑条「多段攻击动画等待时间（拳）」，范围 0.1~2.0。</summary>
    public double MultiHitWaitSeconds { get; set; } = 1.0;

    /// <summary>横扫：每刀砍完后停在落点上等下一段的时间（秒）。设置页滑条「横扫落点等待时间（收刀前）」，范围 0.05~1.0。</summary>
    public double SweepHoldSeconds { get; set; } = 0.35;

    public double HurtHoldSeconds { get; set; } = GaoshouVisualSettings.HurtHoldSecondsDefault;
    public double FastModeAnimScale { get; set; } = GaoshouVisualSettings.FastModeAnimScaleDefault;
    public double ComboSpeedScale { get; set; } = GaoshouVisualSettings.ComboSpeedScaleDefault;

    /// <summary>
    /// 形象来源拆分的**一次性迁移**标记：老版本的 static 就是"静态立绘 + 帧动画"，
    /// 现在 static 变成"纯静态立绘"，所以老值必须迁成 frames（见 MigrateLegacyVisualMode）。
    /// 迁移过一次就置 true，之后 static 才是字面意思。
    /// </summary>
    public bool VisualModeSplitMigrated { get; set; }

    /// <summary>人物选择背景：<see cref="GaoshouVisualSettings.BgBattle" /> 或 <see cref="GaoshouVisualSettings.BgFishing" />。</summary>
    public string SelectBg { get; set; } = GaoshouVisualSettings.BgBattle;

    /// <summary>
    /// 卡牌边框是否跟随卡牌的颜色属性，**默认 true**。
    /// 关闭时所有本模组卡牌的边框统一用金色（主题色），原版卡不受影响。
    /// 设置页：高手 → 卡牌外观 → 「边框跟随卡牌颜色」。
    ///
    /// 向后兼容：老配置文件里没有这个字段时反序列化不会碰它 ⇒ 保留初始化器的 true ✓
    ///（即老玩家升级后自动拿到"开"的默认行为，与加开关之前完全一致）。
    /// </summary>
    public bool CardFrameColor { get; set; } = true;
}
