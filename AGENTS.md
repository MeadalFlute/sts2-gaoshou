# Gaoshou mod 仓库约定

## 结构

- `Gaoshou/` 下是 mod 源码（csproj、图片、`localization/`）；仓库根的 `Gaoshou.json` 是发布清单。
- 本地化：`Gaoshou/localization/eng/*.json`、`zhs/*.json`，以及 `tutorial/{eng,zhs}.json`。
  eng 与 zhs 的 key 集合必须一一对齐。
- 公共参考资料位于 `../../shared/references/`，项目研究记录位于 `../research/`，不是需要维护的交付物。

## 硬规则

- 游戏原生词条（`EXHAUST` / `INNATE` / `ETHEREAL` / `RETAIN` / `UNPLAYABLE` 等）
  不要重复定义；mod 只覆盖确实需要改的文案。
- 一次提交只做一件事。不要把无关改动混进同一个 commit
  （历史上出现过把 11 个本地化 key 混进"修复斩马长刀"的提交）。
- 构建产物、素材提取输出不入库；`.gitignore` 已覆盖 `bin/` `obj/` `dist/` `*.zip` 等。
- 改完 `localization` 自检：eng 与 zhs 的 key 集合一致；zhs 里不能出现英文占位或空值。
- **动态变量的读写类型必须配对**：`ModCardVars.Power<T>(n)` 生成的是 `PowerVar<T>`，
  必须用 `DynamicVars.GetRequired<PowerVar<T>>("T")` 读；`ModCardVars.Int("x", n)` 才是 `IntVar`。
  用错类型 `GetRequired` 会抛 `KeyNotFoundException`（"Dynamic var 'X' was missing or was not a IntVar"），
  在 `OnPlay` 里抛出会让 `PlayCardAction` 异常、动作队列卡死（表现为**游戏锁死**）。
  2026-12-03 的香蕉皮就是这样锁死的。

## 待办（交接给开发 agent）

- [x] **2026-12-17 完成 0.115.0 适配收尾并同步 12 月批次**（游戏 public-beta `v0.115.0`，RitsuLib `0.6.16`，版本号 `1.4.26`）：
      - `Directory.Build.props` 的 `GaoshouGameVersion` 升到 `0.115.0`；该版存档仍未归档，`Build.ps1` 核对 `local.props` 指向的现装游戏版本。`Gaoshou.json` 的 `min_game_version` 与 CI 的 `MIN_GAME_VERSION_BETA` 同步为 `0.115.0`。
      - 新增 `GaoshouCode/Art/`（分层卡面渲染与动态着色）、`Audio/`（攻击音效），以及 `Patches/RuntimePortraitPatch.cs`、`PortraitColorMotionPatch.cs`、`HoverTipOverflowPatch.cs` 等补丁；模组设置新增「高手 → 卡牌外观 → 边框跟随卡牌颜色」。
      - `localization/{eng,zhs}/keywords.json` 已删除；改完本地化仍要核对 `zhs` / `eng` 与 `tutorial` 的 key 对齐。
      - 待办：归档 `shared/game/versions/0.115.0/`；继续按批次记录调整平衡。
- [x] **2026-12-02 已完成 0.114.0 适配**（游戏 public-beta 升到 `v0.114.0`，RitsuLib `0.6.16`，版本号 `1.4.13`）：
      - 引用基线：`Directory.Build.props` 用 `GaoshouGameVersion` / `GaoshouArchivedGameData` 两个变量，
        指 `../../shared/game/versions/0.114.0/data_sts2_windows_x86_64`；`Sts2RefLibVersion` 由版本号推导（`0.114.0-beta`）。
        **该存档目录尚未归档**，`Sts2DataDir` 会退回 `local.props` 的现装游戏。
      - RitsuLib 引用：`Gaoshou.csproj` 的 `RitsuLibVersion` / `RitsuLibReferenceTarget`；
        `Build.ps1` 在工坊 `mod_manifest.json` 版本匹配且 `compat/0.114.0/` 存在时传 `-p:RitsuLibReferenceProps`（离线引用），
        否则退回 NuGet 包。**`compat/` 下有多个版本目录，`RitsuLibReferenceTarget` 必须显式给值**，否则 props 里的自动判定不生效。
      - **卡牌悬浮提示**：0.114 的 `CardModel.HoverTips` 是**非虚属性**，RitsuLib 的 `ModCardTemplate` 已删掉自己的 override
        （只保留 `AdditionalHoverTips`，`ExtraHoverTips` 为 `sealed override`）⇒ 旧补丁目标 `ModCardTemplate.get_HoverTips`
        不存在。`ManaColorHoverPatch` 改挂 `CardModel.HoverTips`（`MethodType.Getter`）。
        **新增卡牌提示一律用 `AdditionalHoverTips`**（会排在原版词条之前）；要「排在最后」只能补丁 `CardModel.HoverTips` 的 postfix。
      - **FTUE**：`NFtue.SeenOnShowId` 在 0.114 变成 `abstract string?`，任何 `NFtue` 子类都必须实现。
        本模组教程进度自己管，返回 `null`（原版只做 `if (id != null) MarkFtueAsComplete(id)`，安全）。
      - 待办：归档 `shared/game/versions/0.114.0/`；
        `ManaColorHoverPatch` 建议加 `ignoreIfMissing: true`（纯装饰补丁，目标再改名时不该静默消失）。
- [x] **2026-11-13 已完成 0.113.0 适配**（游戏 public-beta 升到 `v0.113.0`）：
      - 引用基线：`Directory.Build.props` 指 `../../shared/game/versions/0.113.0/data_sts2_windows_x86_64`，
        `Sts2RefLibVersion=0.113.0-beta`；`Gaoshou.csproj` 的 `STS2.RitsuLib` 包 = `0.6.11`。
      - 单例基类：游戏删掉了 `MegaCrit.Sts2.Core.Models.SingletonModel`（改为 `RunModel`，**每局克隆**）。
        mod 的 11 个 `[RegisterSingleton]` 统一改成 RitsuLib 的 `STS2RitsuLib.Models.HookedSingletonModel`：
        规则类 `base(HookType.Combat)`，设置类 `base(HookType.None)`（该参数只在 0.111 生效，0.113 忽略）。
      - **不要再手写 `ModHelper.SubscribeForCombatStateHooks`**：RitsuLib 0.6.11 的 `HookedSingletonRuntime`
        会把注册的单例克隆挂进 `RunState.RunModels`，原生 Run/Combat 钩子直接到达实例；
        手写订阅是静态表、只认第一次构造出的实例，跨局会指向过期对象。
      - **单例的实例字段必须在 `DeepCloneFields()` 里重建**（`MutableClone` = MemberwiseClone）：
        `PhantomSingleton._prePlayEnchant` 已按此处理；以后新增实例状态要照做。
      - 其他 API 迁移：`CardSelectCmd.PushSelector(sel)` →
        `RunManager.Instance.CardSelectorStack.PushSelector(player, sel)`；
        `CreatureCmd.LoseMaxHp(ctx, creature, amount, bool)` → 第 4 参改为 `CardModel? cardSource`（传 `this`）。
      - 发布侧：`Gaoshou.json` 的 `min_game_version` = `0.113.0`；CI 的 `MIN_GAME_VERSION_BETA` 同步改 `0.113.0`；
        `release` 分支（游戏正式版 0.107.1）本轮未动。
- [x] **2026-10-22 已清理**：`eng/card_keywords.json`、`eng|zhs/keywords.json` 中
      `EXHAUST` / `INNATE` / `ETHEREAL` / `RETAIN` / `UNPLAYABLE` / `SLY` 的原生文案
      （`.title` + `.description`）已**全部删除**；zhs 侧同名 key 一并删除以保持 key 对齐。
      说明：`keywords.json` 在游戏 pck 里没有同名基表（只有 `card_keywords.json`），本来就是死文件，顺手清干净。
- [x] **2026-10-22 已确认**：`PERIOD` 是游戏原生 key（vanilla eng `"."` / zhs `"。"`），mod 里的那份已删除。
- 来源：以上 key 由提交 `5b1c597`（2026-09-02，"修复斩马长刀等卡牌丢失 await 的问题…版本号改为 0.2.1"）
  随该修复一并带入，与那次修改无关。
