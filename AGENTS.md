# Gaoshou mod 仓库约定

## 结构

- `Gaoshou/` 下是 mod 源码（csproj、图片、`localization/`）；仓库根的 `Gaoshou.json` 是发布清单。
- 本地化：`Gaoshou/localization/eng/*.json`、`zhs/*.json`，以及 `tutorial/{eng,zhs}.json`。
  eng 与 zhs 的 key 集合必须一一对齐。
- `_refs/`、`_research_logs/` 是参考资料，不是需要维护的交付物。

## 硬规则

- 游戏原生词条（`EXHAUST` / `INNATE` / `ETHEREAL` / `RETAIN` / `UNPLAYABLE` 等）
  不要重复定义；mod 只覆盖确实需要改的文案。
- 一次提交只做一件事。不要把无关改动混进同一个 commit
  （历史上出现过把 11 个本地化 key 混进"修复斩马长刀"的提交）。
- 构建产物、素材提取输出不入库；`.gitignore` 已覆盖 `bin/` `obj/` `dist/` `*.zip` 等。
- 改完 `localization` 自检：eng 与 zhs 的 key 集合一致；zhs 里不能出现英文占位或空值。

## 待办（交接给开发 agent）

- [x] **2026-10-22 已清理**：`eng/card_keywords.json`、`eng|zhs/keywords.json` 中
      `EXHAUST` / `INNATE` / `ETHEREAL` / `RETAIN` / `UNPLAYABLE` / `SLY` 的原生文案
      （`.title` + `.description`）已**全部删除**；zhs 侧同名 key 一并删除以保持 key 对齐。
      说明：`keywords.json` 在游戏 pck 里没有同名基表（只有 `card_keywords.json`），本来就是死文件，顺手清干净。
- [x] **2026-10-22 已确认**：`PERIOD` 是游戏原生 key（vanilla eng `"."` / zhs `"。"`），mod 里的那份已删除。
- 来源：以上 key 由提交 `5b1c597`（2026-09-02，"修复斩马长刀等卡牌丢失 await 的问题…版本号改为 0.2.1"）
  随该修复一并带入，与那次修改无关。
