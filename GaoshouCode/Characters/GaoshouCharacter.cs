using Godot;
using Gaoshou.Patches;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Characters.Visuals.Definition;
using STS2RitsuLib.Scaffolding.Visuals;
using STS2RitsuLib.Scaffolding.Visuals.Definition;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;

namespace Gaoshou.Characters;

[RegisterCharacter]
public sealed class GaoshouCharacter : ModCharacterTemplate<GaoshouCardPool, GaoshouRelicPool, GaoshouPotionPool>
{
    // 高手主题色：沉稳的金色。
    public static readonly Color ThemeColor = new(0.78f, 0.55f, 0.2f);

    public override Color NameColor => ThemeColor;
    public override Color EnergyLabelOutlineColor => new(0.15f, 0.08f, 0.02f);
    public override Color MapDrawingColor => ThemeColor;

    public override CharacterGender Gender => CharacterGender.Masculine;

    public override int StartingHp => 75;
    public override int StartingGold => 99;

    // 白模继承储君：战斗模型、能量表盘、商店/篝火、音效等未覆盖字段都会从储君(regent)补齐。
    public override string? PlaceholderCharacterId => "regent";

    // 只覆盖需要区分身份的 UI 图标；Scenes 留空以继承储君的模型与表盘。
    // IconPath 是"顶部栏左上角角色头像"用的（CharacterModel.Icon → ui/character_icons/<id>_icon 场景）。
    // 之前没给这个字段，RitsuLib 的 Icon 补丁会回退到占位角色（储君）的图标，所以单人左上角显示的是储君。
    // 多人头像走的是 IconTexturePath，本来就是对的，不用动。这里给贴图就行（RitsuLib 会自动转成 Control 图标）。
    //
    // 【形象来源由设置页「角色形象」决定】（GaoshouVisualSettings）：
    //   * 继承储君（占位）：Scenes / VisualCues / CharacterSelectBgPath 全留空，由 PlaceholderCharacterId
    //     从储君补齐 —— 战斗模型、人物选择背景都是储君的；
    //   * 使用高手静态图：战斗视觉换成自建 gaoshou_visuals.tscn（纯 Node2D + Sprite2D，见下），
    //     idle / dead 两张 512×512 立绘走 RitsuLib 的 VisualCueSet 播放，人物选择背景换成两张全屏图之一。
    //
    // AssetProfile 是**每次取值都现场重拼**的属性（RitsuLib 的 ResolvedAssetProfile 会再 Resolve 一次），
    // 所以改完设置不需要重启游戏：下一场战斗 / 下一次进人物选择界面就换过来。
    public override CharacterAssetProfile AssetProfile
    {
        get
        {
            var ui = new CharacterUiAssetSet(
                IconTexturePath: $"{Entry.ResPath}/images/characters/Gaoshou_character_icon.png",
                IconOutlineTexturePath: $"{Entry.ResPath}/images/characters/Gaoshou_character_icon_outline.png",
                // ⚠️⚠️【2026-09-29 修「多人队友头像叠着铁甲战士的阴影」—— 参照 LexNinja2 的做法】
                //   这一槽位**必须是 PackedScene（.tscn），不能给 PNG** ✗✗ 我们原来给的是
                //   `Gaoshou_top_portrait.png` ⇒ 出事了：
                //     * 原版语义（反编译 `CharacterModel.cs:127-129`）：
                //       `IconPath => SceneHelper.GetScenePath("ui/character_icons/<id>_icon")`、
                //       `Icon => PreloadManager.Cache.GetScene(IconPath).Instantiate<Control>()`
                //       ⇒ **它期望一个场景**（实测原版 `res://scenes/ui/character_icons/ironclad_icon.tscn`
                //         就是一个 TextureRect，贴 `images/ui/top_panel/character_icon_ironclad.png`）。
                //     * RitsuLib 侧对这个槽位有**类型校验**（`CharacterAssetOverridePatches.cs:114-131`
                //       `IsLoadableAsAny(..., nameof(PackedScene), typeof(PackedScene), …)`）
                //       ⇒ 我们给的 PNG 校验不过 ⇒ **回退到占位角色的 icon 场景**，
                //         而 RitsuLib 的默认占位是 **ironclad**（`CharacterAssetProfiles.cs:21`
                //         `DefaultPlaceholderCharacterId = "ironclad"`）⇒ 于是 `Icon`（顶部栏/多人队友头像
                //         那条路径用的就是它）变成了**铁甲战士的头像**（原版那张图自带一层阴影 ✓ 正是用户看到的）
                //         ⇒ 多人里就表现为"我们的头像下面/周围压着铁甲战士的阴影" ✗。
                //   修法（= LexNinja2 的做法，见 `LexNinja2Code/Character/LexNinja2.cs:39`
                //   `IconPath: "res://LexNinja2/scenes/Ninja_icon.tscn"` ⇒ 它给的是**自己的场景** ✓）：
                //   我们新建 `res://Gaoshou/scenes/ui/Gaoshou_top_icon.tscn`（结构照抄原版那个 icon 场景：
                //   TextureRect + anchors_preset=15 + expand_mode=1 + stretch_mode=5 + mouse_filter=2），
                //   里面只贴**我们自己的** `Gaoshou_top_portrait.png` ⇒ 类型正确、且场景里没有任何原版图 ✓。
                //   ⚠️ 其余 Ui 槽位本就与"原版期望类型"一致（IconTexture/IconOutline/CharacterSelect*、
                //      MapMarker 原版都是 PNG ✓），所以**只有这一条**需要改 ✓。
                IconPath: $"{Entry.ResPath}/scenes/ui/Gaoshou_top_icon.tscn",
                CharacterSelectBgPath: GaoshouVisualSettings.CharacterSelectBgPath,
                CharacterSelectIconPath: $"{Entry.ResPath}/images/characters/Gaoshou_character_select.png",
                // ⚠️【2026-09-29 止血：原本误用了**原版铁甲战士**的资源】
                //   这两条原来指的是 `Gaoshou_character_select_locked.png`(132×195) 与 `Gaoshou_map_marker.png`(49×64)，
                //   实测它们与 `res://images/packed/character_select/char_select_ironclad_locked.png` /
                //   `res://images/packed/map/icons/map_marker_ironclad.png` **逐字节相同**（MAE = 0.00）
                //   —— 也就是**铁甲战士的锁定态黑色人头剪影 + 铁甲战士的地图标记**被原样拷进了我们的仓库 ✗
                //   ⇒ 玩家在**地图**（NMapMarker.cs:26 用 MapMarker）与**选人界面**（NCharacterSelectButton.cs:145-155
                //      `_isLocked` 时用 CharacterSelectLockedIcon）看到的是铁甲战士的图 ✗。
                //   止血改法：两条都先指向**我们自己的**紫兜帽 `Gaoshou_character_icon.png`（200×200，已确认自有素材 ✓）。
                //   美术正解（以后再做）：单独画一张 49×64 的地图标记 + 一张 132×195 的兜帽黑剪影，
                //   只要**沿用这两个文件名/路径**就行，代码不用再改 ✓。
                //   ⚠️ 那两张铁甲战士拷贝图**已不再被任何路径引用**（可用但未引用；先保留文件、不删）。
                CharacterSelectLockedIconPath: $"{Entry.ResPath}/images/characters/Gaoshou_character_icon.png",
                MapMarkerPath: $"{Entry.ResPath}/images/characters/Gaoshou_character_icon.png");

            // 多人手势（指人/石头/布/剪刀）：这是角色自己的 UI 素材，**两种形象来源下都生效**
            //（和上面的图标一样属于身份资源，不是"继承储君"要替换的战斗模型）。
            // 四个文件 422×1200，与原版 images/ui/hands/multiplayer_hand_*.png 同尺寸，
            // 应用补丁由 RitsuLib 注册（CharacterArmPointing/Rock/Paper/ScissorsTexturePathPatch）。
            var multiplayer = new CharacterMultiplayerAssetSet(
                ArmPointingTexturePath: GaoshouVisualSettings.HandPointTexturePath,
                ArmRockTexturePath: GaoshouVisualSettings.HandRockTexturePath,
                ArmPaperTexturePath: GaoshouVisualSettings.HandPaperTexturePath,
                ArmScissorsTexturePath: GaoshouVisualSettings.HandScissorsTexturePath);

            // 继承储君：只给 UI 图标 + 多人手势，其余字段留给占位角色补齐。
            if (!GaoshouVisualSettings.UseStaticVisuals)
                return new CharacterAssetProfile(Ui: ui, Multiplayer: multiplayer);

            return new CharacterAssetProfile(
                Scenes: new CharacterSceneAssetSet(
                    VisualsPath: GaoshouVisualSettings.StaticVisualsScenePath),
                Ui: ui,
                Multiplayer: multiplayer,
                VisualCues: BuildCombatCues(),
                // 商店 / 营火的世界形象：不需要自定义场景，RitsuLib 会在内存里搭好节点壳
                // （见 ModWorldSceneVisualNodeFactory），我们只提供 cue + 显示样式。
                //   * 商店常驻 cue 走 NMerchantCharacter._Ready → PlayAnimation("relaxed_loop")；
                //   * 商店里的「放弃游戏」走 PlayerVisuals → PlayAnimation("die")，所以这里也挂 dead；
                //   * 营火常驻 cue 走 NRestSiteRoom → 按章节名 overgrowth_loop/hive_loop/glory_loop 回落到 relaxed。
                // 营火里的「放弃游戏」走的是战斗视觉 + VisualCues（不是这里），所以营火不用挂 dead。
                WorldProceduralVisuals: CharacterWorldProceduralVisualSetBuilder.Create()
                    .Merchant(cues =>
                    {
                        cues.Single("relaxed_loop", GaoshouVisualSettings.ShopTexturePath,
                                GaoshouVisualSettings.ShopStyle)
                            .Single("dead", GaoshouVisualSettings.DeadTexturePath,
                                GaoshouVisualSettings.CorpseStyle);

                        if (GaoshouVisualSettings.UseHybridMotion)
                        {
                            cues.Sequence("die", sequence =>
                            {
                                AddWorldDeath(sequence);
                                sequence.DefaultStyle(GaoshouVisualSettings.MerchantDeathStyle);
                            });
                        }
                    })
                    .RestSite(cues => cues
                        .Single("relaxed", GaoshouVisualSettings.RestTexturePath,
                            GaoshouVisualSettings.RestStyle))
                    .Build());
        }
    }

    public override bool RequiresEpochAndTimeline => false;

    public override float AttackAnimDelay => 0.13f;

    public override float CastAnimDelay => 0f;

    private static VisualCueSet BuildCombatCues()
    {
        var cues = ModVisualCues.CueSet()
            .Single("idle", GaoshouVisualSettings.IdleTexturePath)
            .Single("dead", GaoshouVisualSettings.DeadTexturePath);
        // 放弃游戏、地图和事件结算由 RitsuLib 直接播放 die，不经过战斗状态机。
        if (GaoshouVisualSettings.UseHybridMotion)
            cues.Sequence("die", AddWorldDeath);
        return cues.Build();
    }

    private static void AddWorldDeath(VisualFrameSequenceBuilder sequence)
    {
        for (var i = 1; i <= GaoshouVisualSettings.DieFrameCount; i++)
            sequence.Frame(GaoshouVisualSettings.DieFramePath(i), GaoshouVisualSettings.DieFrameSeconds);
        sequence.Loop(false);
    }

    protected override ModAnimStateMachine? SetupCustomMerchantAnimationStateMachine(
        Node merchantRoot, CharacterModel character)
    {
        if (GaoshouVisualSettings.UseHybridMotion)
            GaoshouMotion.AttachPortrait(merchantRoot, seated: false);
        return null;
    }

    protected override ModAnimStateMachine? SetupCustomRestSiteAnimationStateMachine(
        Node restSiteRoot, CharacterModel character)
    {
        if (GaoshouVisualSettings.UseHybridMotion)
            GaoshouMotion.AttachPortrait(restSiteRoot, seated: true);
        return null;
    }

    protected override ModAnimStateMachine? SetupCustomCombatAnimationStateMachine(
        Node visualsRoot, CharacterModel character)
    {
        if (!GaoshouVisualSettings.UseStaticVisuals)
            return null;   // 继承储君：把动画交回原版 Spine 动画器

        if (GaoshouVisualSettings.UseHybridMotion && GaoshouMotion.TryBuild(visualsRoot) is { } hybrid)
            return hybrid;

        // 静态模式和骨骼加载失败共用这两个 cue，避免默认映射去找不存在的 hurt。
        return ModAnimStateMachineBuilder.Create()
            .AddState("idle", true).AsInitial().Done()
            .AddState("dead", false).Done()
            .AddAnyState("Dead", "dead")
            .AddAnyState("Revive", "idle")
            .AddAnyState("Attack", "idle")
            .AddAnyState("Hit", "idle")
            .AddAnyState("Idle", "idle")
            .AddAnyState("Cast", "idle")
            .AddAnyState("Relaxed", "idle")
            .BuildForVisualsRoot(visualsRoot, character);
    }

    public override List<string> GetArchitectAttackVfx()
    {
        return
        [
            "vfx/vfx_attack_blunt",
            "vfx/vfx_heavy_blunt",
            "vfx/vfx_attack_slash",
            "vfx/vfx_bloody_impact",
            "vfx/vfx_rock_shatter"
        ];
    }
}
