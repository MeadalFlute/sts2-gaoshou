# 高手 · Gaoshou

[中文](README.md) | [English](README-EN.md)

为 **[《杀戮尖塔 2》](https://store.steampowered.com/app/2868840/Slay_the_Spire_2/)** 制作的角色模组。把《骰子浪游者》里那位高冷钓鱼佬请上尖塔：带着自己的卡池、遗物、药水、事件，还有一本写满关键词的手记。

> **开发中**：模组仍在积极开发，可能遇到 BUG，卡牌平衡也一直在调整。欢迎反馈与建议。

**获取方式**：[Steam 创意工坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3794146241) · **反馈**：[GitHub Issues](https://github.com/MeadalFlute/sts2-gaoshou/issues)

![高手](./ReadmeImage/Workshop/zh-CN/cover.png)

## 当前版本

| 项目 | 当前值 |
| --- | --- |
| 模组版本 | 1.4.26（以 `Gaoshou.json` 为准） |
| 游戏版本 | public-beta 0.115.0 |
| 必需前置 | RitsuLib 0.6.16 |
| 多人联机 | 支持 |

## 上塔之前

1. 在创意工坊订阅并启用本模组。
2. 订阅并启用必需的前置模组 [RitsuLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3747602295)。
3. 本模组基于 **public-beta 0.115.0** 开发。若在正式版分支游玩，请额外订阅 [CVC 跨版本兼容性补丁](https://steamcommunity.com/sharedfiles/filedetails/?id=3783150604)：在加载顺序中把 CVC 排在「高手」之前，到 CVC 的常规设置中勾选「高手」，然后完全重启游戏。CVC 无法保证解决所有兼容性问题。

## 你能玩到什么

- **全新角色「高手」**：专属卡池、遗物、药水与能力，支持多人联机。
- **91 张卡牌 + 15 张衍生牌**，其中 11 张是特色废品牌；每张牌都有风格化插画。
- **能量与辉星双资源**：用能量打牌，用辉星支付部分卡牌的额外费用；通过出牌顺序触发**流转**，同一手牌换一种颜色顺序就有不同解法。
- **关键词体系**：流转、增幅、奇迹、幻影、风暴、回响……**风暴**看打出后的资源，**奇迹**看这张牌是怎么到手的，一手牌能在一个回合里打出连绵的连招。
- **遗物与事件**：8 个专属遗物与初始遗物「高手护符」；10 个自制事件，每个都能单独开关，也可以在设置中禁用部分原版事件来维持事件池总量。
- **新手友好**：内置分页教程、关键词悬浮释义、手牌高光；许多卡牌还有一段风格化短句（战斗外悬浮可见）。
- **画面与声音**：分层卡面与动态色彩、攻击音效和重放演出；在「高手 → 卡牌外观」里，可以让卡牌边框跟随卡色，或统一为主题金。

### 关键词一览

| 关键词 | 效果 |
| --- | --- |
| 流转 | 若这张牌的颜色与上一张打出的牌完全不同，则触发额外效果。每场战斗的第一张牌视为满足条件。 |
| 增幅 n | 从手牌中丢弃最多 n 张牌，每实际丢弃 1 张，额外结算一次此牌的效果。 |
| 奇迹 | 若这张牌不是在本回合开始时自动抽到的，则触发额外效果。 |
| 幻影 n | 打出后，将 n 张耗能减少 1 的单色消耗复制品加入手牌；复制品不会再生成新的复制品，也不会在打出后回到手牌。 |
| 风暴（条件） | 打出后，若当前能量或辉星满足牌面标注的条件，则额外结算一次此牌的效果。 |
| 回响 | 打出后回到手牌。 |
| 临时 | 在战斗中临时添加的牌。 |
| 囤积 | 回合结束时选择最多 n 张牌保留，然后层数减少实际保留的数量。 |
| 附赠 n | 抽到这张牌时，额外抽 n 张牌。 |
| 美德 | 打出后获得 1 点能量，抽 1 张牌。 |
| 限制 | 每回合只能打出 1 张带「限制」的牌。 |

> 关键词以游戏内悬浮释义和 `Gaoshou/localization/zhs/card_keywords.json` 为准；数值与平衡随时可能调整。

## 仓库结构

仓库根即 [Godot](https://godotengine.org/) / .NET 工程，源码与资源同仓：

| 路径 | 内容 |
| --- | --- |
| `GaoshouCode/` | C# 源码：`Cards/`、`Relics/`、`Powers/`、`Events/`、`Potions/`、`Keywords/`、`Patches/`、`Tutorial/`、`Art/`、`Audio/`、`Characters/` |
| `Gaoshou/` | Godot 资源：`images/`（卡图、分层立绘等）、`audio/`、`localization/`、`scenes/`、`shaders/` |
| `ReadmeImage/` | README 与创意工坊使用的宣传图、动图 |
| `Gaoshou.csproj` | 工程文件（Godot.NET.Sdk 4.5.1，目标框架 net9.0） |
| `Gaoshou.json` | 发布清单：版本号、依赖、`min_game_version` |
| `Directory.Build.props` | 游戏引用基线（`GaoshouGameVersion`） |
| `export_presets.cfg` | PCK 导出预设，包含分层立绘与音效的打包规则 |
| `.github/` | `workflows/release.yml` 发布流程与 Issue 模板 |
| `LICENSE.md` | 代码许可与素材版权声明 |

本地化位于 `Gaoshou/localization/`：`zhs/` 与 `eng/` 下同名 JSON 的 key 必须一一对应，`tutorial/zhs.json` 与 `tutorial/eng.json` 同理。游戏原生词条（如 `EXHAUST`、`INNATE`）不要重复定义。

## 从源码构建

前置：Windows、.NET 9 SDK、Godot 4.5.1（Mono 版）及对应导出模板；也可以让 MSBuild 走 NuGet 引用包，不依赖本机安装的游戏程序集。

```powershell
# 还原并编译；走 NuGet 引用包，不导出 PCK、不部署
dotnet build Gaoshou.csproj -c Release -p:UseSts2RefLib=true -p:RunPckExport=false -p:CopyModOnBuild=false
```

本地完整构建会从自己的游戏安装目录读取程序集；工作区根目录另有用于日常本地构建的 `Build.ps1`，它不在本仓库内。发布时，向 `v*` 标签推送会触发 [Release to Steam Workshop](.github/workflows/release.yml) 工作流完成构建与上传。`main` 分支对应游戏的 public-beta，`release` 分支对应正式版；发布清单的 `version`、`min_game_version` 与依赖版本必须和分支一致，工作流会校验。

## 参与开发与反馈

- 遇到 BUG：请按 [BUG 报告模板](.github/ISSUE_TEMPLATE/bug_report.md) 提 Issue，尽量附上游戏版本、模组版本、复现步骤和日志；联机问题请注明你是房主还是加入者。
- 有卡牌灵感、平衡建议、事件或药水点子：欢迎使用 [功能建议模板](.github/ISSUE_TEMPLATE/feature_request.md)。
- 欢迎 PR：一次提交只做一件事；改动本地化后，请确认中英 key 集合仍然对齐。

## 致谢

- **素材来源**：卡面、图标与部分音效取自 **[《骰子浪游者》（Diceomancer）](https://store.steampowered.com/app/2501600/_/)**，版权归原作者所有；本项目仅作学习用途的角色化再创作。
- **AssetRipper**：素材提取工具 — https://github.com/AssetRipper/AssetRipper
- **RitsuLib**：模组框架 — https://github.com/Ritsu-Ritsu/RitsuLib
- **LexNinja2**：模组框架与牌池注入实现参考 — https://github.com/Flimsyyy/LexNinja2
- **计划妥当多人联机修复（Well Laid Plans Multiplayer）**：多人补丁实现参考 — https://github.com/Redem714233/WellLaidPlansMultiplayer

## 许可

- **代码**：[CC BY-NC-SA 4.0](LICENSE.md)（署名—非商业性使用—相同方式共享）。
- **素材**：取自《骰子浪游者》的卡面、图标与音效**不在**上述代码许可范围内，版权归原作者所有。
