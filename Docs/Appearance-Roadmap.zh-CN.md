# QudTweaker Appearance 实现与待验证路线

更新日期：2026-07-14

状态：`0.5.0` 外观源码、Wish 命令和 Wish Menu 入口已经实现；按用户要求尚未编译、启动游戏或实机测试。以下所有运行时行为仍需验证。

## 目标

提供一个轻量角色外观菜单：

- 选择原版 Calling/Caste、原版预设角色或原版 humanoid 图标；
- 修改前景色和细节色；
- 恢复当前 Calling/Caste 默认图标；
- 可选地恢复第一次修改前的精确基础外观；
- 存档内只写原版 `Render` 字段；
- 不添加自定义物品、`IPart`、`Effect`、ability、GameState/GameSystem 或 object blueprint；
- 卸载后所选原版图标继续有效，重装后可再次修改。

## QudUX 参考结论

本机 Workshop `1804499742` 是 QudUX 2.0。它原本提供完整游戏内换图标菜单，界面和预览方式值得参考，但不能作为实现模板：

- catalog 遍历 merged `SubtypeFactory`、全部 blueprint 和预设，会吸收其他 mod 内容和任意 NPC/物体；
- 允许 flip，并生成 QudUX 自定义 texture，另 patch SpriteManager；
- 除 `Render.Tile/DetailColor/TileColor/ColorString` 外，还写 Hologram/Phased 的 tile；
- 会向玩家添加至少 6 个 QudUX 自定义 `IPart`，另有自定义 `Effect`；
- 自带 uninstall wish 只扫描当前 zone，且没有完整清理全部自定义 part。

QudUX 当前在本机保持禁用，用户已确认它在当前游戏版本无法编译。本实现只借鉴“分页、搜索、带颜色图标预览、确认/取消”的交互，不复制其 part、effect、贴图、全 blueprint catalog 或卸载逻辑。

## 原版数据证据

当前 base `Subtypes.xml` 有 24 个带 canonical Tile/DetailColor 的条目：12 Castes + 12 Callings。

base `EmbarkModules.xml` 有 9 个 pregen，带 Tile/Foreground/Background/Detail。

原版 `Render.Write/Read` 会序列化 `RenderString`、`ColorString`、`DetailColor`、`TileColor`、`Tile` 等 vanilla 字段。只修改这些字段不会引入缺失 mod 类型。

merged `SubtypeFactory`、`EmbarkBuilderConfiguration` 和全局 BlueprintList 都受 mod XML 影响，不能作为“仅本体资源”证明。

## 已实现 catalog

### Tier A：固定角色来源

- 24 个 base Caste/Calling；
- 9 个 base pregen。

源码从精确 base 数据构建这 33 项，不使用 `ModManager.ForEachFile` 或 merged factory。每项必须验证非空 tile、合法颜色和 `SpriteManager.HasTextureInfo(tile)`；任一条目不满足要求时，对应的 24 项 subtype 组或 9 项 pregen 组会整组 fail-closed，不从 merged 数据补齐。

### Tier B：原版 humanoid

源码允许原版 humanoid 图标，但不直接枚举 merged BlueprintList。Tier B 必须建立 base-only provenance：

1. 只读取游戏本体 ObjectBlueprint XML；
2. 在本体继承图内确认最终属于 Humanoid；
3. 只接受本体 `Render.Tile`；
4. 按 tile 去重并保留来源 blueprint 供审阅；
5. 禁止 raw path 输入、任意搜索结果和 mod merge；
6. 当前 build 无法证明完整 provenance 时，Tier B 整组 fail-closed，Tier A 仍可用。

这样可满足“原版 humanoid 图标”，同时避免选择 Workshop PNG 后卸载丢图。搜索只过滤已经通过 provenance 验证的 catalog，不接受 raw tile path，也不能把搜索结果扩大到 merged Mod 内容。

## UI

- 入口是静态 Wish `qudtweaker:appearance`；启用 QudTweaker Debug XML 后，Wish Menu 也有同名入口；
- 分类、搜索、前后翻页和选择都使用原生 Popup / option-list 交互，不向玩家添加 screen controller、command-listener part 或 effect；
- 大 catalog 使用原生分页，搜索结果同样分页，不依赖固定窗口高度；
- 图标、前景色和细节色先保存在本次菜单的临时选择中，确认 Apply 前不写玩家；取消返回零修改；
- catalog 搜索只匹配已验证条目的名称、来源和 ID，不提供自由 tile path 输入。

## 颜色

- 前景色和细节色可以修改，但只能从游戏本体已知的 solid color 代码/palette 选择；
- 不接受自由文本、格式控制串或 mod palette 名；
- subtype 和 humanoid 选择默认保留当前 background；
- subtype reset 写 base Tile + DetailColor，前景色/background 保持玩家当前选择；
- pregen preset 载入 canonical foreground/background/detail，其中 background 是 pregen 数据的一部分；之后仍只允许用 vanilla solid palette 覆盖 foreground/detail；
- 使用原版 Render setter 维护 `ColorString/TileColor` 一致性；
- 不改 DisplayName、RenderLayer、flags、HFlip/VFlip、Phased、Hologram 或任何 effect/part 字段。

## 入口与状态

静态 Wish/诊断命令 `qudtweaker:appearance` 直接作用于 `The.Player`。不为玩家添加 command-listener part，不在 load 时自动修改，也没有持续运行的外观 patch。

入口和最终 Apply / Restore 都重新验证：

- 当前对象必须是 `OriginalPlayerBody`，domination、身体交换或其他临时身体拒绝；
- 当前不得处于 Phased 状态，避免把 overlay 当成基础外观或在 overlay 期间写入；
- 必须有非空稳定 GameID；不读取或生成 `GameObject.ID/BaseID`；
- 首次 baseline 的当前 Tile 必须能证明是 base-only；非 base、Workshop、自定义路径或 provenance 不明的当前外观拒绝建立 baseline，也就不会 Apply；
- 最终提交前再次检查同一原始身体和以上条件，防止菜单打开后状态变化。

第一次 Apply 前，把以下基础字段原子写入：

`DataManager.LocalPath("QudTweaker/state/appearance-baselines.json")`

按 vanilla GameID 保存：

- Tile
- ColorString
- TileColor
- DetailColor
- RenderString
- player Blueprint/Subtype
- game build、schema 和 catalog provenance

不保存 Player Object ID。同一 GameID 的首次 baseline 一旦存在永不覆盖；后续读取还要用 Blueprint/Subtype 与当前原始身体匹配。文件使用同目录临时文件、`Flush(true)` 和原子 replace/move；损坏、缺字段或 schema 不匹配时严格报错，不静默重置。外部 snapshot 写失败则不 Apply。

## Apply 与恢复

Apply：

- 只写白名单中的 vanilla `Render` 字段；
- 预览、确认后一次提交；
- 取消零修改；
- 不把 catalog ID/property 写入 player；
- 不改变角色实际 `Subtype`、Calling、Caste、genotype、DisplayName、part 或 effect；
- 存档中不写入任何 QudTweaker 自定义类型。

恢复提供两个入口：

1. **恢复第一次修改前外观**：只有 GameID、OriginalPlayerBody 和保存的 Blueprint/Subtype 都匹配时，才从外部 snapshot 精确恢复 Tile、ColorString、TileColor、DetailColor、RenderString。snapshot 保留，重复恢复不会丢基线。
2. **恢复当前 Calling/Caste 默认图标（Subtype reset）**：只有玩家当前 `Subtype` 能严格匹配 base 24 项时，恢复 base Tile + DetailColor；保留当前前景/background。它不会改写 `Subtype`，也不是 pregen 精确恢复。

原版没有可靠保存的 pregen identity。没有外部 snapshot 时，不猜测“原 pregen”。

## 卸载与重装

- Apply 后保存并禁用/移除 QudTweaker：vanilla Render 值继续留在存档并可正常读取，这是预期。
- 想恢复原外观：先运行 Restore、保存，再移除。
- 未恢复就卸载：只留下合法原版 Render 字段，没有缺失自定义类型。
- 重装且 Local snapshot 保留：仍可精确恢复首次 baseline。
- 删除 Local snapshot：存档仍安全，但失去精确 baseline；只可做已验证 subtype reset。
- Photosynthetic Skin、Phased、Hologram、低 HP 色等动态 vanilla overlay 继续由原版覆盖；功能不修改 overlay 自身状态。

以上是源码设计目标，不代表已经完成无 Mod 往返验证。正式使用前仍应在可丢弃存档副本完成下列矩阵。

## 测试矩阵

### Catalog

- Tier A 恰好 24 + 9；
- base build 更新、缺属性、重复 ID、非法颜色、缺 texture；
- Tier B base inheritance/provenance、tile 去重；
- merged mod subtype/blueprint、Workshop PNG、raw path 均不能进入；
- 任一不确定项 fail-closed；Tier B 失败时 Tier A 仍可打开；
- 搜索只能命中已验证条目，空结果、翻页边界和窄分辨率不越界。

### Runtime

- True Kin、Mutant、Caste、Calling、9 个 pregen；
- Tier B humanoid；
- 前景/细节颜色与 background 保留；
- modern/classic/text mode；
- 取消、重复选择、连续换色；
- 原生分页、搜索、返回上级、Apply 前取消；
- pregen canonical background 与 solid foreground/detail；
- zone、save、reload、body swap；
- 只修改玩家，不影响 NPC；角色 `Subtype` 始终不变；
- original body、domination/body swap、Phased、无 GameID 和菜单期间状态变化的拒绝路径。

### Overlay

- Photosynthetic Skin、Phased、Hologram、低 HP 颜色；
- overlay 活跃时由 vanilla 接管，结束后回到所选基础 Render。

### Restore

- 复杂 `ColorString`、非空 `TileColor`、RenderString 的精确往返；
- snapshot 缺失、损坏、错误 GameID/build/schema；
- Blueprint/Subtype 不匹配、非 base 首次 baseline 拒绝；
- subtype reset 保留当前前景/background 且不改 `Subtype`；
- pregen 无 snapshot 时不误报精确恢复。

### 卸载

- Apply→save→disable→load；
- physical remove→load→save；
- Restore→save→remove；
- reinstall with Local kept/deleted；
- save audit 不出现 QudTweaker 自定义 type。

### 共存

QudUX 或其他外观 mod 同时运行时按 last-writer-wins 公开，不读取/写入它们的 custom effect、part 或 texture。正式测试优先单独启用 QudTweaker。
