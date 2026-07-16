# QudTweaker Codex 交接

> 更新时间：2026-07-16  
> 当前 `manifest.json` 版本：`0.7.0`  
> 当前阶段：Steam Workshop 发布前审计与清理  
> 本文记录尚未完成或仍需确认的工作；接手时必须先检查当前文件，不能把本文当成源码替代品。

## 工作方式

- 全程使用中文与用户沟通。
- 先只读检查并汇报，再处理需要用户决定的设计问题。
- 使用 `apply_patch` 修改文件，保留无关的用户改动。
- 未经明确授权，不创建 Workshop ID、不上传内容、不改变可见性。
- 不自行启动游戏；先确认用户是否正在运行游戏。
- 不为了“清理”而删除玩家装备、义体、身体部位或其他存档数据。

## 项目目标

QudTweaker 是一个轻量、模块化、默认关闭的 Caves of Qud 修改/作弊 Mod：

- 尽量使用 XML、原版 Blueprint 和原版可序列化数据；
- 不增加自定义物品；
- 卸载 Mod 后，存档仍应能够正常读取；
- 已生成的原版物品、词条、身体部位和义体可以继续留在存档中，不要求卸载时自动回滚；
- C# 应保持轻量，并在游戏更新造成目标不匹配时尽量 fail-open。

“卸载友好”不等于“自动恢复原版状态”。已经获得的经验、声望、物品、突变、身体部位以及已经清除的物品 Owner 都可能永久保留。

## 重要路径

QudTweaker：

```text
/Users/lym666/Library/Application Support/com.FreeholdGames.CavesOfQud/Mods/QudTweaker
```

参考 Mod QudAutopilot：

```text
/Users/lym666/Library/Application Support/com.FreeholdGames.CavesOfQud/Mods/QudAutopilot
```

游戏：

```text
/Users/lym666/Library/Application Support/Steam/steamapps/common/Caves of Qud/CoQ.app
```

游戏 Base 数据：

```text
/Users/lym666/Library/Application Support/Steam/steamapps/common/Caves of Qud/CoQ.app/Contents/Resources/Data/StreamingAssets/Base
```

Steam Workshop Mod：

```text
/Users/lym666/Library/Application Support/Steam/steamapps/workshop/content/333640
```

## 已知验证状态

- 当前 28 个 C# 文件已通过一次独立静态编译。
- 全部 XML 和 JSON 已通过解析。
- Manifest 条件目录引用的 Option ID 均存在。
- 先前游戏日志显示 QudTweaker 编译和 Harmony 应用成功。
- 最近一次真实游戏构建日志生成于 2026-07-14 19:47；商人固定库存代码在当日 20:07 又修改过，因此最新商人代码还缺一次真实游戏加载验证。
- 未发现写入存档的 QudTweaker 自定义 `Part`、`Effect`、`GameSystem` 或自定义物品。
- 身体扩展使用原版 `BodyPart`，商人物品、掉落和物品词条使用原版 Blueprint 或原版类型。
- 不要仅依赖现有 README/Docs；部分状态文字已经过期。

## Workshop 发布阻断项

### 1. 上传目录包含开发工具和本机信息

Steam uploader 会上传整个 Mod 文件夹。当前 `Tools/` 约 700 KB，包含：

- `InspectIL/bin`、`obj` 和 PDB；
- arm64 可执行文件；
- `Trivial.Mono.Cecil.dll` 副本；
- `/Users/lym666/...` 绝对路径；
- 只适用于当前电脑的 Rosetta 启动脚本。

这些内容不能进入公开包。不要直接删除仍有用的开发工具；应与用户讨论把工具移动到 Mod 根目录外，或建立干净的发布目录/allowlist。

建议正式包只包含：

```text
manifest.json
README.md
Config/
Profiles/
Scripts/
XML/
preview.png
workshop.json
```

`workshop.json` 应由游戏在首次创建 Workshop ID 时生成，不能复制其他 Mod 的 Workshop ID。

### 2. Debug 快捷键默认开启

当前状态：

- `XML/Core/Options.xml` 中 `QudTweaker_DebugBindsEnabled` 的默认值是 `Yes`；
- `QudTweakerOptions.DebugBindsEnabled` 的 fallback 是 `true`；
- `Ctrl+X` 增加 250,000 XP；
- `F7` 揭示地图；
- `Ctrl+PageUp/PageDown` noclip；
- `Ctrl+R` 显示 reachability，但与原版 `CmdReplaceCell` 更换能量电池直接冲突。

公开版建议：

- Debug 默认改为 `No`；
- C# fallback 改为 `false`；
- 删除 `Ctrl+R` 绑定；
- README 完整列出剩余快捷键和不可逆结果。

原版可能已经提供 Wish 快捷键；关闭 QudTweaker Debug 只是不再加载 QudTweaker 附加绑定和 Wish Menu 条目。

### 3. 固定豪华库存覆盖范围过宽

当前 `MerchantFixedStockCoordinator.Begin` 会选择所有非临时 `GenericInventoryRestocker`，因此普通无名专营商也会得到约 115 种、124 件固定豪华物品。

最后讨论的推荐过滤规则是：

```text
拥有 GenericInventoryRestocker
并且满足以下任一条件：
- 继承 DromadTrader
- HasProperName
- Hero > 0
```

原版没有统一的 `LegendaryMerchant` tag：

- `HasProperName` 用于 Tam、Argyve、Sixshrew、Yla Haj 等具名 NPC；
- `Hero > 0` 用于程序生成的传奇 NPC；
- Hamilcrab 没有 restocker，因此仍不会被固定豪华包覆盖。

尚待用户最终确认：`Profiles/MerchantFixed/PopulationTables.xml` 会通过 XML merge 给所有 Ichor merchant 添加五种稀有液体各 5 个容器。

推荐行为：

- 普通 Ichor merchant 继续获得稀有液体包；
- 只有符合上述过滤条件的 Ichor merchant 才获得完整豪华物品包。

修改前必须向用户确认这一点。

### 4. README 和研究文档状态过期

需要清理或更新的内容包括：

- `0.5.0`；
- “尚未编译”或“尚未实机验证”；
- “所有 GenericInventoryRestocker”；
- 过强的 `uninstall-safe` 声明。

建议公开表述：

> QudTweaker 自身只生成原版对象和原版可序列化数据。卸载后存档应可继续读取，但已经产生的身体部位、Owner 清理、经验、声望、物品、词条和突变不会自动回滚。

对外文档还应明确：

- Property Crime 开启时会追溯扫描当前背包、装备和义体，并永久清除 Owner；
- Garbage 功能除了三个概率，还包含 Scrap tier `+1` 和 `PreferUsefulJournals`；
- 极端商人库存、稀有池和补货速度组合可能导致交易 UI、性能和存档膨胀；
- `qudtweaker:audit` 只扫描玩家、当前区域及部分嵌套库存，不是全世界存档审计；
- 身体/义体扩展应标记为 Experimental，并继续默认关闭。

### 5. 最新商人代码没有真实游戏日志证明

当前源码静态编译成功并不等于游戏已经实际加载了最新版本。发布前至少应：

1. 仅启用 QudTweaker 启动一次；
2. 确认游戏编译和 Harmony 应用成功；
3. 让 Dromad、具名商人、程序传奇商人和 Ichor merchant 分别补货；
4. 确认每轮只追加一次，普通无名商人不会得到完整豪华包；
5. 检查 `build_log.txt` 和 `Local/QudTweaker/logs/QudTweaker.log`。

## 强烈建议处理的代码风险

### Hybrid 一次性奖励状态

`HybridGenotypeTweaks` 当前先修改玩家点数，再通过非原子 `File.WriteAllText` 保存外部状态。写盘失败、状态文件丢失或损坏后，玩家花掉点数再重试时可能获得重复补发。

建议考虑：

- 原子临时文件加 replace；
- Wish 边界完整异常隔离；
- 失败时回滚；
- 或使用可靠的原版可序列化玩家标记。

### Property Crime 的状态与不可逆行为

- `_lastScannedOriginalBody` 在关闭功能或切换存档时没有清空，可能长期持有旧玩家对象；
- 功能启用后不仅影响新拾取物，还会扫描现有背包、装备、义体和同 Owner 的嵌套容器；
- Owner 清除后关闭或卸载 Mod 不会恢复。

### Mutation reroll 的更新敏感性

`MutationChoiceRerollTweaks` 大幅替代原版 `BuyRandomMutation` 流程，是最容易受游戏更新及其他 UI/突变 Mod 影响的模块之一。发布前需要重点测试取消、点数不足、Chimera、Esper、Irritable Genome 和其他突变 Mod 共存。

### 身体扩展性能与完整性

- `ExtraEquipmentSlotManager` 的 `Body.UpdateBodyParts` Postfix 会对所有生物触发，应考虑先快速排除非玩家，再读取多个 Options；
- 完整 Arm 树如果在创建中途失败，后续能否补齐需要故障恢复测试；
- 永久身体扩展必须完成启用、降值、关闭、物理卸载、无 Mod 保存、重新安装的完整往返测试。

### GlobalConfig 的公开字段

`Config/GlobalConfig.json` 仍包含 `JournalChance`、`ScrapChance` 和 `JunkChance`，但游戏 Options 准备完成后，这三个值会被游戏内滑块覆盖。

公开版应考虑只保留真正由 JSON 控制的：

- `ExtraCommonChance`；
- `ExtraRareChance`；
- `PreferUsefulJournals`。

或者在 README 中明确前三个概率只是 Options 尚未准备时的 fallback。

## 已确认的良好设计

- Gameplay master 和各主要功能默认关闭；Debug 是当前唯一明显例外。
- XML 使用 merge 或条件目录，没有复制整套 Tier 表来实现 runtime tier offset。
- 商人 tier offset 只修改当前 Stock/Restock 调用参数，不把偏移表名写进商人存档。
- 固定豪华包使用自定义 population table，但生成的物品全部是原版 Blueprint；表名本身不会成为物品的存档依赖。
- 身体扩展使用原版 BodyPart；关闭或卸载后部位仍可由原版读取。
- 多数脆弱 Transpiler 带有 IL 形状检查并在不匹配时 fail-open。
- 运行时代码没有写死发布者的游戏安装路径；绝对路径问题主要位于 `Tools/`。

## Workshop 发布建议

- 第一版先发布为 Private Beta，不直接 Public；
- 准备 512×512 `preview.png`，并在 manifest 添加 `PreviewImage`；
- 通过游戏 uploader 创建新的 `workshop.json`；
- 订阅自己的 Workshop 版本测试时，避免本地开发版和 Workshop 版以相同 Mod ID 同时加载；
- 在页面注明最后验证的游戏版本、脚本 Mod 要求、不可逆功能和已知 Harmony 冲突范围；
- 身体/义体扩展保留，但标为 Experimental、默认关闭；
- 可与用户确认 manifest 作者是否由 `lym666 and Codex` 改为 `lym666`，并将 Codex 放入 credits；
- LICENSE、CHANGELOG 和中英双语 Workshop 简介属于建议项，不是技术阻断。

## 建议接手顺序

1. 重新读取当前文件、修改时间和日志，确认本文没有被后续修改淘汰。
2. 先向用户确认商人过滤范围及 Ichor 液体行为。
3. 汇报“必须修复 / 建议修复 / 可延后”清单。
4. 获得确认后再修改代码、Options、README、Docs 和 manifest。
5. 静态编译全部 `Scripts/**/*.cs`。
6. 验证全部 XML 和 JSON。
7. 核对 manifest 条件目录、路径大小写和 Option ID。
8. 经用户确认后再启动游戏或让用户实机测试。
9. 根据最新 `build_log.txt` 与 `QudTweaker.log` 复核结果。
10. 最后建立干净发布包；未经明确授权不得上传 Workshop。

## 接手后首先向用户确认

1. 是否接受固定豪华包范围改为 `DromadTrader || HasProperName || Hero > 0`，并继续要求对象必须有 `GenericInventoryRestocker`？
2. 是否接受所有普通 Ichor merchant 继续得到稀有液体包，但只有符合上述过滤的 Ichor merchant 得到完整豪华包？
3. 是否同意 Debug 默认关闭并删除冲突的 `Ctrl+R`？
4. 永久身体/义体扩展是否作为默认关闭的 Experimental 功能随首个公开版本发布？
