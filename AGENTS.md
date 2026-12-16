# AGENTS.md — 边缘武神（RimWarlord）

本文件适用于 RWrd 仓库及关联的 Def/语言/贴图目录。DSH 和 Codex 都按同一规则协作。

## 分工与权限

- **作者**：手写 C#，决定设计、版本节奏和提交。
- **DSH / Codex**：负责方案、Def、XML、语言、贴图和校验；**两侧都不直接修改 RWrd 的 C#**。
- 允许直接写：`Lore\dev\` 下的方案/说明、`Mods\RimWarlord` 与 `Mods\baak-imperial-family` 下的 Def/XML/语言/贴图。
- C# 相关只写方案：文件路径、行号、当前代码、替换/插入后的完整代码；不接受省略号、同上或只给调用不给实现。
- **方案阶段同步落地 XML**：凡方案涉及的任何 XML 形式的 Def 和语言文件（含 DefInjected、Keyed），撰写方案时就直接在对应模组的实际加载目录创建或修改，英文、简中、繁中同步完成，不等作者实装 C#。若校验因新类型或字段尚未编译而报错，保留 XML，在方案中注明依赖和复验项。
- 不替作者改 `About.xml` 的 `modVersion`，不替作者 commit / 清理工作区；不删作者在研的 Def。
- 同一文件不要双方并发编辑；改前先读当前内容，改后说明改了哪些文件/小节。
- 工具脚本只在任务明确要求时修改；不要把工具改动混进 C# 方案。
- 原始参考/设定有冲突时以作者最新口径和当前文件为准，不凭记忆。

## 智能体具体做什么

两边共同承担以下工作，按任务分工而不是按工具分权限：

1. 读 Lore、Def、源码和日志，定位问题、找 patch 点，写可落地的方案。
2. 实现 Def/XML/语言/贴图改动，并同步英文、简中、繁中。
3. 用 `tools\rw.ps1` 做 `check` / `validate`，读 `tools\reports` 报告并如实汇报错误/告警。
4. 排查游戏日志/崩溃、整理改动说明和文档索引，保持跨会话信息可追溯。
5. C# 的实现由作者完成；智能体只提供方案和代码片段，不代写、不重构。

## 路径

| 内容 | 位置 |
|---|---|
| C# 源码、解决方案 | 本仓库 `RWrd/`（作者手写，不要代劳） |
| 工具脚本 | 本仓库 `tools/` |
| Def / 语言 / 贴图（游戏实际读取） | `D:\Steam\steamapps\common\RimWorld\Mods\RimWarlord`（当前用 `1.7`） |
| 附属 Baak Imperial Family | `D:\Steam\steamapps\common\RimWorld\Mods\baak-imperial-family` |
| 译名、世界观、方案（**不进 git**） | `D:\Desktop\RimWorldMods\Lore\`（仓库的上级目录） |

XML 不在仓库里是作者的明确选择：平时在 Mods 目录改，游戏直接读。需要存档时才用 `tools\rw.ps1 snapshot` 回灌。不要把 Def 搬进仓库。

## 原版参考数据

以下为 RimArcho 2026-12-14 确认的实际官方来源（`src:official`）：

| 来源 | 实际位置 |
|---|---|
| Core | `D:\Steam\steamapps\common\RimWorld\Data\Core\Defs` |
| Royalty | `D:\Steam\steamapps\common\RimWorld\Data\Royalty\Defs` |
| Ideology | `D:\Steam\steamapps\common\RimWorld\Data\Ideology\Defs` |
| Biotech | `D:\Steam\steamapps\common\RimWorld\Data\Biotech\Defs` |
| Anomaly | `D:\Steam\steamapps\common\RimWorld\Data\Anomaly\Defs` |
| Odyssey | `D:\Steam\steamapps\common\RimWorld\Data\Odyssey\Defs` |

`Data\*.bak` 只是备份，不是游戏当前读取的来源。Anomaly 当前未启用，但官方来源路径仍是 `Data\Anomaly`。

## 动笔之前先读 Lore

以下 `Lore\...` 路径均指 `D:\Desktop\RimWorldMods\Lore\...`。任何 Def、能力描述、语言条目或工坊文案，落笔前用文件工具读，不要凭记忆：

- `Lore\GLOSSARY.md` — 译名唯一基准（中文 ↔ 英文 ↔ defName）
- `Lore\WORLD.md` — 世界观骨架；空白处先问作者，不编设定
- `Lore\TRANSLATION_FIELDS.md` — 哪些字段要翻译、翻译怎么写
- `Lore\SURNAMES.md` — 百家姓中英对照（中文 226 / 英文 173，粤拼，同音只留一个）
- `Lore\archive\` — 原典素材离线副本；查原典先翻这里
- `Lore\WIKI-武神词条-定稿.md` — 查原典设定先读这份，措辞已中性化
- `Lore\WIKI-武神词条-中译修订稿.md` — 作者逐句修订的原典词条，优先于一切二手结论
- `Lore\WIKI-武神词条-中译稿.md` — 已被取代的初稿，仅作对照

新术语先查表；表里没有就给候选和依据，同时补进 `GLOSSARY.md` 与 `glossary.csv`。改写已有译名先改表，再改 Def/语言文件。

## 写一个 Def 的标准流程

先查、再抄、后改、最后自查。全部通过 `tools\rw.ps1`：

```powershell
powershell -File tools\rw.ps1 search -Type ThingDef -Like "*Cape*"
powershell -File tools\rw.ps1 show ThingDef/RWrd_Apparel_Cape
powershell -File tools\rw.ps1 fields ThingDef -FieldMatch "comps|statBases"
powershell -File tools\rw.ps1 clone ThingDef/RWrd_Apparel_Cape -DefName RWrd_Apparel_Cape_II `
    -Out "D:\Steam\steamapps\common\RimWorld\Mods\RimWarlord\1.7\Defs\ThingDefs_Misc\Apparel_CapeII.xml"
powershell -File tools\rw.ps1 check -Path "D:\...\Apparel_CapeII.xml"
powershell -File tools\rw.ps1 validate
```

`-All` 会索引 Mods 下所有模组，便于参考其它模组的写法：

```powershell
powershell -File tools\rw.ps1 search -Like "*PowerArmor*" -All
```

## 系列约定

- **继承优先**：能用 `ParentName` 复用原版模板，就不要整段复制字段。
  - `ParentName` 只能写父类标签里 `Name="..."` 定义的名字，不能写 defName。
  - 没有 `Name` 的 Def 不能被继承；要复用先在定义处加 `Name`。
- **defName**：本体用 `RWrd_` 前缀，附属按现有习惯 `Empire_Baak_*`；不要与已有 defName 冲突。
- **默认语言是英文**：`<label>`/`<description>` 写英文；中文走 `Languages\ChineseSimplified\DefInjected\<DefType>\<文件>.xml`，键为 `<defName>.<字段>`。繁中同步 `ChineseTraditional`。
  - 不是每个 Def 都需要语言文件（Mote/Fleck/Sound/AbilityCategory 等通常不需要）。
  - 加中文时同步繁中，`validate` 会报简繁不一致的键。
- **贴图**：路径相对 `Textures/`，不带扩展名；大小写与磁盘文件一致，`validate` 会查。
- **DLC 依赖**：只对 DLC 内容用 `MayRequire="Ludeon.RimWorld.Royalty"`；整块内容随 DLC 开关切换时用 `LoadFolders.xml` + `IfModActive/IfModNotActive`，不要用 try/catch 兜。
- **附属不得假设本体已加载**：跨模组引用走 `packageId` 依赖 + `MayRequire`，并在 About 写清依赖和 `loadAfter`。
- **Def 类型**：自定义 Def 类用完全限定名作元素名；`check` 会核对类名是否在已编译 DLL 里。

## 不要做的事

- 不要为了让校验通过而删掉作者在研的 Def。
- 不要修改 `About.xml` 的 `modVersion`。
- 不要把 `.cache/`、`reports/`、`dist/`、`out/` 提交进仓库。
- 不要直接改 RWrd 的 C#；需要改代码时只写方案并交给作者。
