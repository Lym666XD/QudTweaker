# QudTweaker

QudTweaker 是一组模块化、默认关闭的 Caves of Qud 轻量修改 / 作弊功能。稳定 Mod ID 为 `Lym_QudTweaker`。

设计原则：

- 不增加自定义物品、词条、genotype 或义体类型；
- 不把 QudTweaker 自定义 `IPart`、`Effect` 或 `GameSystem` 写进存档；
- 永久结果只使用原版 XP、属性、物品、`Mod*`、突变、义体、journal、Reputation、`BodyPart` 和 `Render` 字段；
- 运行时规则在关闭功能或卸载后恢复原版；
- 已经获得的原版结果不会自动回滚。

## 当前状态

用户已经在游戏内完成旧有功能的一轮冒烟测试，并确认包括 Merchant rare-pool bonus 和突变候选重抽在内的功能运行正常。

当前 `0.8.0` 源码已通过独立静态编译。base-only 外观编辑器已经完整实现；固定豪华商人过滤、Argyve / Joppa convert 和平修复、身体槽减量回收、跨类型物品修饰、非标准义体位置、Safe Respec 与 NPC Rescue 是本版新增，仍需一次最新游戏加载验证。NPC Rescue 尤其应先在存档副本完成捕获、保存往返、精确恢复与第二次死亡测试。

## 启用与配置

- `Enable QudTweaker gameplay changes` 是玩法总开关，默认 **No**；
- 主要玩法模块默认 **No**；Joppa 和平修复的从属选项默认 **Yes**，但只有玩法总开关开启时才生效；
- 从属数值会保留，但只有对应功能开启时才生效；
- 新角色属性、Hybrid、新商人库存和 Debug / Wish Menu XML 需要完全退出并重启游戏；
- 运行时倍率、概率、商人 tier offset 和大部分规则开关无需重启。

Garbage Rifling 的三个独立概率直接位于游戏 Options，均为 `0–100%`、步长 `1%`：

| Slider | 默认值 |
|---|---:|
| Journal discovery | 20% |
| Scrap | 40% |
| Junk | 10% |

Scrap + Junk 超过 100% 时按原比例归一化；Journal 独立计算。

额外怪物掉落概率与 journal 偏好位于运行时文件：

```text
DataManager.LocalPath("QudTweaker/GlobalConfig.json")
```

`ExtraCommonChance` 和 `ExtraRareChance` 必须是有限 `0–1` 小数；`PreferUsefulJournals` 也由该文件控制。JSON 中的 Journal / Scrap / Junk 三个概率只在游戏 Options 尚未准备完成时作为 fallback，正常游戏中由上方滑块覆盖。修改后运行 `qudtweaker:reload`。

## 当前功能

### 角色与成长

- XP 倍率，以及符合条件的高等级差击杀至少获得 1 XP；
- 玩家最大负重倍率；
- 新 Mutated Human：88 StatPoints / 24 Mutation Points；
- 新 True Kin：100 StatPoints / 4 Cybernetics License Points；
- 更高普通突变等级；
- True Kin 可获得突变，Mutant 可安装义体；
- Hybrid 新角色交叉资源：Mutant 2 license、True Kin 12 MP；
- 老存档可用 `qudtweaker:grant-hybrid` 一次性补足交叉资源。

### 物品、商人与掉落

- 抑制玩家 Theft / Trespass 后果，并让成功取得的物品永久去除 Owner；启用时还会追溯扫描当前背包、装备、义体和同 Owner 的嵌套内容；
- 普通物品的原版修饰上限可调至 20，并允许遗物安装合法原版修饰；可选显示黄色跨类型目标与红色高风险目标；
- 商人高级货 / 书籍倍率；
- 独立商人原版稀有池奖励抽取，包含温和档与刻意失衡的 5/10 抽档；
- 可选固定豪华追加库存：普通 Dromad、具名补货商人和程序生成传奇补货商人每轮得到完整 Artifact 7/8 精选包、额外强力原版物品和更多 Data Disk；普通无名专营商不再获得大包；所有 Ichor merchant 仍得到五种稀有液体各 5 容器；
- 独立 `Merchant Tier table offset`：`0` 至 `+7`，只影响本次 Stock / Restock，最高 Tier 8；
- 独立商人自动补货速度倍率：`1–10`，默认 5 天周期在 `×10` 时按 0.5 天判定，且不改保存的原周期；
- Garbage journal / scrap / junk 独立概率，并将选中的 Scrap tier 限制后 `+1`，可优先实用 journal；
- 拆解包含修饰 bits，并可提高普通 bit 回收概率；
- 玩家击杀时额外普通 / 稀有原版掉落及 `0/+1/+2` tier 偏移。

### 物品修饰开放等级

`Maximum item modifications` 可选 `3/4/5/6/8/10/12/15/20`。数量上限与类型限制分开控制；开启红色高风险档也包含黄色跨类型档。

| 等级 | 判定 | 工匠目标列表 | 安装前确认 | 主要风险 |
|---|---|---|---|---|
| 原版兼容 | 原版类别表允许，且修饰自己的适用性检查通过 | 原样显示 | 无新增确认 | 原版行为 |
| 黄色跨类型 | 只有类别表不匹配，但修饰自己的适用性检查通过 | 黄色 `[cross-type]` | 无新增确认 | 通常能运行，但原版没有保证这种组合 |
| 红色高风险 | 物品已理解、没有同名修饰、原版 `CanBeModded` 允许，但修饰自己的适用性检查失败 | 红色 `[UNSAFE]` | 必须二次确认 | 可能报错、消耗材料或 bits 后无效果，或留下部分修改状态 |
| 仍然禁止 | 重复修饰、物品未理解、`CanBeModded` 拒绝，或不是游戏本体程序集中的 `Mod*` 部件 | 不显示 | 不可安装 | 防止明显损坏与把其他 Mod 的未知部件错误注入物品 |

已知应按红色处理的典型组合：

| 修饰 | 原版实现依赖 | 越界示例 | 可能结果 |
|---|---|---|---|
| high-capacity / metered | `EnergyCell` | 安装到帽子 | 空引用报错或无有效容量行为 |
| scoped | `MissileWeapon` | 安装到近战武器、护甲或帽子 | 空引用报错或效果无效 |
| radio-powered 等会补充部件的修饰 | 特定对象结构与事件 | 安装到无关装备 | 可能添加意外部件、行为异常或部分完成 |

黄色档默认关闭；红色档也默认关闭。关闭选项只恢复未来安装规则，已经装上的原版 `Mod*` 部件仍留在物品上。

完整的本体 59 个 modification 清单、51 个可工匠安装项目的 XML `Tables`、`ModificationApplicable` 条件、跨装备范围和强制安装风险，见 [`Modification-Compatibility.zh-CN.md`](Modification-Compatibility.zh-CN.md)。

### 非标准义体位置

`Allow nonstandard cybernetic implant locations` 默认关闭。开启后，Becoming Nook 会在义体原始 `Slots` 之外追加玩家身上仍可接受义体的内在身体部位：

| 位置等级 | Becoming Nook 标记 | 安装前确认 | 说明 |
|---|---|---|---|
| 原版位置 | 无新增标记 | 原版流程 | 义体声明的正常 `Slots` |
| 普通非标准位置 | 黄色 `[nonstandard]` | 无新增确认 | 义体通常按“已安装”工作，但依赖具体部位类型的效果仍可能不生效 |
| 危险非标准位置 | 红色 `[DANGEROUS nonstandard]` | 必须二次确认 | 会改变身体结构、不可正常拆除或占用装备槽；装错位置可能删除 / 替换意外肢体或卡住装备槽 |
| 仍然禁止 | 不显示 | 不可安装 | Extrinsic / 非义体类别部位、已有不可拆义体的位置，以及原版 license、one-only 等限制仍保留 |

该功能不改写义体蓝图的 `Slots`。安装后的对象仍是原版义体；运行时补充“实际已植入即视为正确装备”的判断，以便不依赖特定部位类型的通用效果继续工作。关闭该选项不会自动卸下已经越界安装的义体；Becoming Nook 的原版拆除页仍会按实际身体部位列出可拆义体，但依赖上述运行时判断的效果会恢复原版判定。少数义体明确读取部位类型，或会重写身体结构，因此红色组合只建议在存档副本测试。

### 便利与调试

- 附近有敌人时仍可使用普通、植入式和 tethered recoiler；
- 可阻止原始玩家身体遭受未来的六项主属性永久 Stat Sap；原版命中、伤害、消息和弹窗保留；
- Esper Hunter 正常区域遭遇概率倍率：`0–100%`，不改 Glimmer 或猎手强度；
- 原版突变选择窗口可无限重抽候选，最终选定前不扣 MP；Irritable Genome 保持随机；
- 可阻止 Argyve 与 Joppa 的 Mechanimist convert watervine farmer 互相敌对，不改变其他派系关系；
- `qudtweaker:appearance` 打开 base-only 外观编辑器；包含 24 个 Calling/Caste、9 个原版 pregen，以及能证明本体来源时才开放的 humanoid catalog；
- `qudtweaker:safe-respec` 预览并移除当前本体技能、按当前 Cost 永久增加 SP；不追踪 NPC、出生或训练书来源；
- `qudtweaker:npc-rescue` 分层找回重要 NPC：未来死亡原对象 Vault、活体定位 / 召回、当前内存墓地、尸体证据重建与固定蓝图红色兜底；
- Wish Menu 中的一键全派系 Loved，调用原版 `allloved`；
- 可选的游戏内建 Debug 快捷键；
- 只读审计、配置重载和卸载报告命令。

### Base-only 外观编辑器

- 使用搜索和原生分页选择 24 个 subtype、9 个 pregen 或 provenance 可证明的本体 humanoid 图标；Tier B humanoid 不能证明 base-only 时整组关闭；
- 前景色和细节色只接受原版 solid color；pregen 可应用其原版背景色；不会修改角色实际 `Subtype`；
- 只允许原始玩家身体，进入和提交时都会复核；Phased 状态、非 base 当前 baseline、无稳定 GameID 或不安全资源会拒绝修改；
- 第一次 Apply 前按 GameID 原子保存唯一外部 baseline；精确恢复要求同一 GameID 且 Blueprint/Subtype 匹配，另提供只恢复当前原版 Subtype 图标的 reset；
- 存档里只留下原版 `Render` 字段，不写入 QudTweaker 自定义存档类型。已选择的合法本体图标在卸载后仍可由原版读取。

实现与静态编译已经完成；正式发布前仍建议在存档副本测试 Apply、Restore、Phased / body swap 拒绝路径，以及移除 Mod 后的保存往返。

### Safe Respec

`qudtweaker:safe-respec` 是明确的作弊型技能洗点。确认页会先显示技能树、power、Cost 0 项、预计 SP、当前外部保护项和未知跳过项；执行时先移除 power，再移除技能树，并且只为原版 `RemoveSkill` 后确认已经消失的 Class 退款。

- NPC、出生、训练书和其他免费 / 永久来源不作区分，全部按当前 `Skills.xml` Cost 兑换；
- 退款永久加入 `SP.BaseValue`，不会为了免费技能把历史 `SP.Penalty` 降成负数；
- 当前 skillsoft、communications interlock、`SkillOnEquip` 装备和可识别烹饪临时技能保留且退款 0；卸下提供者后可再次运行；
- 为避免原版移除技能树时递归删除 Cost 0 子项，受外部保护的 Cost 0 power 与其父树会一起临时保护；这不是 `Prereq` 来源追踪；
- 未知 Mod 技能、重复运行时 Part、同 Class 不同 Cost 的歧义条目保留且退款 0；
- 不回滚 Tinker 配方、Sifrah insight、历史声望、训练书状态或其他一次性副产物；
- 不写来源账本、玩家属性、外部状态文件或 QudTweaker 自定义存档类型。

Debug binds 开启时，Wish Menu 也会显示 Safe Respec。建议第一次仍在存档副本实测装备、义体和烹饪重叠情形。

### NPC Rescue / Recovery

`Enable NPC Rescue safety net` 默认关闭，并同时受玩法总开关控制。开启后，重要 NPC 真正死亡且原版 / 其他 Mod 没有先取消销毁时，QudTweaker 会在 `BeforeDestroyObjectEvent` 最后阶段把**已经完成尸体与掉落流程、尚未最终销毁的原对象**移入原版会随存档序列化的 `ZoneManager.CachedObjects`。不附加自定义 Part / Effect / GameSystem，也不建立外部 NPC 账本。

自动保存范围刻意保持严格：

- 当前由玩家带领的同伴，包括程序生成同伴；
- 带 `QuestGiver` tag/property 的任务发布者，包括以固定职称而不是 proper name 显示的唯一任务 NPC；
- 有 proper name 的 `GenericInventoryRestocker` 商人；
- proper-name 固定蓝图，且同时有 `ConversationScript` 与 `ExcludeFromDynamicEncounters`；
- 玩家、temporary / fugue / replica、普通无名 NPC 和无关传奇敌人不进入 Vault。

`qudtweaker:npc-rescue` 即使安全网后来关闭也可打开，以便释放已有 Vault 对象。菜单按风险分层：

| 颜色 | 来源 | 行为与边界 |
|---|---|---|
| 绿色 | Rescue Vault | 取回同一个原对象，保留 ID、名字、动态属性、对话与大部分运行时状态；这是推荐路径 |
| 青色 | Living locate / recall | 只定位或移动已加载 / 内存缓存区中的现有对象，不生成副本，不消除敌意 |
| 黄色 | 当前内存 Graveyard | 取回已经完成原版 Destroy 的原对象；墓地不随存档保存，风险高于 Vault |
| 黄 / 红 | 尸体证据 | 按 `SourceBlueprint` 创建新对象，有 `SourceID` 时尽力复用；固定蓝图为黄，程序生成对象为红 |
| 红色 | 固定 NPC 蓝图 | 无死亡证据的新对象兜底；看不到磁盘中未加载区域，可能产生第二个 NPC，必须两次确认 |

恢复前会扫描活对象、Vault 与当前内存墓地的同 ID / 固定蓝图重复；`GameUnique` 只在状态仍与目标一致或明确标记 `Dead` 时事务性恢复，冲突会拒绝覆盖，`Triggered` 会复位以允许第二次死亡再次登记。尸体 / 蓝图创建会暂时中和已经验证的 `GameUnique` 死亡状态，创建后绑定新 ID；失败则恢复原状态。

死亡时已经掉落的装备、货物和尸体留在原地，精确恢复不会复制一套。尸体 / 蓝图路径是新对象，默认装备、任务物品和商人库存仍可能复制；尸体不会被消耗。任何路径都不回滚 quest step、成就、击杀 XP、声望、犯罪或剧情分支，需要时从菜单单独打开原版 `questdebug`。

活体搜索不强制 thaw 全世界：搜索不到只能说明对象不在当前加载 / 内存缓存区，不能证明已经死亡。关闭安全网只停止未来捕获，不会删除现有 Vault 条目。**物理卸载 QudTweaker 前，先用该菜单恢复所有想保留的 Vault NPC；否则原版仍能反序列化这些原版对象，但没有此菜单把带前缀的缓存对象释放回地图。**

第一版已完成静态编译，仍需在存档副本实测 Argyve、Tam、随机任务 NPC、玩家同伴、保存 / 重载往返、掉落不复制、`GameUnique` 二次死亡、Graveyard 抢救和所有失败回滚路径。完整调查、逆向依据与测试矩阵见 [`NPC-Rescue-Research.zh-CN.md`](NPC-Rescue-Research.zh-CN.md)。

## Merchant rare-pool bonus

该选项使用纯 XML additive merge，分别给 `Tier1Wares` 至 `Tier8Wares` 增加对应的原版 `Junk 1R` 至 `Junk 8R` 抽取。它不复制原版物品表，也不修改商人保存的 restocker Table。

| 选项 | 每次标准 Tier 商人 Stock / Restock 的额外结果 |
|---|---|
| `Off` | 原版，不增加 |
| `25%` | 25% 概率额外抽 1 次对应 Tier 的 R 池 |
| `50%` | 50% 概率额外抽 1 次 |
| `1 / 2 / 3` | 保证额外抽取对应次数 |
| `5 / 10` | 刻意提供的强力、不平衡档 |

它与 Merchant expansion stock profile 和 Tier offset 完全独立。例如 Tier 4 商人使用 `+1` offset 后实际生成 `Tier5Wares`，rare bonus 也会随之抽 `Junk 5R`。

`Junk NR` 是原版稀有混合池，仍可能产出现金、rare scrap 或普通 missile，并不保证每次都是稀有护甲或神器。该选项只覆盖使用标准 `TierNWares` 的商人，不修改 Bookbinder、Tinker、Apothecary 等专业库存表。

选项默认 `Off`，推荐温和值为 `50%`；更改后需要完全退出并重启。现有库存不会立即重抽，关闭或卸载后未来补货恢复原版，已经生成的商品均为原版对象。

## Fixed luxury merchant stock additions

`Enable fixed luxury merchant stock additions` 是一个默认 **No** 的独立总开关。它同时控制以下两组固定追加，不替换商人的任何原版库存，也不受 stock profile 倍率再次放大：

### 符合条件的补货商人

对象必须拥有原版 `GenericInventoryRestocker`，并满足 `DromadTrader || HasProperName || Hero > 0`。因此普通 Dromad、Argyve 等固定具名补货商人和程序生成传奇补货商人会获得大包；普通无名工匠、药商、书商等不会获得。每次首次 Stock 或后续 Restock 的整轮只固定追加一次：

- Artifact 7/8 递归展开、去重并排除唯一 / 任务物后的 99 种原版物品，每种 1 件；
- `DataDisk` 总数提高到 10 张；其具体 schematic 仍使用原版内部随机；
- 以下强力原版物品各 1 件：`Metamorphic Polygel`、`NectarTonic`、`Small Sphere of Negative Weight`、`Hoversled`、`Programmable Recoiler`、`Phase Cannon`、`Spaser Rifle`、`Linear Cannon`、`Space Inverter`、`Zetachrome Lune`、`Zetachrome Apex`、`Zetachrome Gloves`、`Zetachrome Pumps`、`Dream Rondure`、`UbernostrumTonic`；
- 一张可选择已知派系的原版 `FactionDeed`；
- `Portable Wall` 与 `Spiral Borer` 已包含在 99 种清单内，不重复追加。

合计为 115 种、124 件固定商品：99 种主清单加 15 种强力补充和 1 张 `FactionDeed`；其中 `DataDisk` 由 1 件提高到 10 件。

不加入 Hand-E-Nuke、Sultan relic、特殊面具或其他唯一 / 任务物。固定清单决定“出现什么和数量”，但 Data Disk、Ruin Recoiler、skillsoft 等原版动态物品仍由原版决定其内部结果。

不使用 `GenericInventoryRestocker` 的静态商店或特殊交易来源不在此范围内。普通无名 Ichor merchant 不会得到上述 115 种、124 件大包，但仍会得到下方独立的专属液体包；具名或传奇 Ichor merchant 两组都得到。

### Ichor merchant

只给原版 Ichor merchant 额外固定追加五种稀有液体各 5 容器，共 25 件；其他商人不会得到这组液体：

| 液体 | 原版容器 | 数量 |
|---|---|---:|
| cloning draught | waterskin | 5 |
| neutron flux | phial | 5 |
| brain brine | phial | 5 |
| sunslag | phial | 5 |
| warm static | Entropy Cyst | 5 |

这里复用原版液体物品与原版容器，不用 C# 创建或灌装液体。开关切换需要完全退出并重启，已有库存不会立即重抽；关闭或卸载后未来补货恢复原版，已经生成或购买的原版物品仍可正常读取。

固定大包、极端 rare-pool 档、库存倍率和高速补货可叠加；过度组合会增加交易 UI 延迟、存档体积和补货耗时。

## Experimental：可回收的身体 / 装备槽

当前源码支持：

| 类型 | 可选额外数量 | 新增义体位 |
|---|---:|---:|
| 完整 `Head → Face` 组 | 0–1 | +2 |
| 完整 `2 Arm → 2 Hand + Hands` 手臂对 | 0–1 | +3 |
| 复数 `Feet` 组 | 0–1 | +1 |
| 生物可植入 `Back` | 0–1 | +1 |
| 生物可植入 `Face` | 0–1 | +1 |
| 裸 `Hand` | 0–4 | 0 |
| `Missile Weapon` | 0–4 | 0 |
| `Floating Nearby` | 0–2 | 0 |

标准 Humanoid 原有 8 个义体位；五组完整生物结构全部开启后增加 8 个，总计 16 个。额外 Face 使用普通 Animal、非 Extrinsic `Face`，不是原版不可植入的 `two-faced Extra Face`。

裸 `Hand` 可以持武器并参与攻击、肢解和再生，但原版义体没有单数 `Hand` slot，因此它不会增加任何义体位置，也不等价于 Multiple Arms 的完整 `Arm → Hand + Hands` 结构。

全部动态原版 `BodyPart` 采用稳定 Manager。保持该功能开启时，数量选项现在会双向同步：

- 数量从 4 调回 1 时，只删除 3 个由 QudTweaker 标记的多余部位；
- 删除前使用原版 API 卸下装备、移除跨槽引用，并把装备和义体放入玩家背包；
- 先把所有数量调为 0，等待同步完成，再关闭功能，才会主动清理这些槽位；
- 直接关闭功能或物理卸载 Mod 不会运行清理，已有原版 `BodyPart` 会留在存档；
- 重装后会尝试重新识别，不应重复添加；
- 自动回收与完整卸载往返尚需实机验证，在此之前只应在存档副本中测试。

## 诊断与 Wish

| 命令 | 作用 |
|---|---|
| `qudtweaker:reload` | 重载运行时 JSON 概率 |
| `qudtweaker:audit` | 只读审计玩家、当前区域及部分嵌套库存中的永久槽位和可能的自定义存档数据；不是全世界扫描 |
| `qudtweaker:uninstall` | 显示卸载摘要，不清理或删除任何永久结果 |
| `qudtweaker:grant-hybrid` | 为已有角色一次性补足 Hybrid 交叉资源 |
| `qudtweaker:appearance` | 打开 base-only 角色外观编辑器 |
| `qudtweaker:safe-respec` | 预览并执行轻量技能洗点，按当前 Cost 增加 SP |
| `qudtweaker:npc-rescue` | 打开分层 NPC 恢复菜单，并可释放已保存的原对象 Vault |
| `allloved` | 原版 Wish：把全部派系声望设为 2000 |

Debug bindings 默认关闭。启用后：`F10` / `Ctrl+W` 打开 Wish，`Shift+F10` 打开 Wish Menu，`Ctrl+X` 增加 250,000 XP，`F7` 揭示整张地图，`Ctrl+PageUp/PageDown` noclip，`Ctrl+F3` 显示 FPS。XP 与地图揭示不会自动回滚。QudTweaker 只绑定游戏已有命令，不替换其 handler；冲突的 `Ctrl+R` reachability 绑定已移除。

## 持久化与卸载

硬卸载后可以恢复原版规则，但不会撤销已经取得的结果。例如：

- 已获得的 XP、属性、MP、license、journal 和派系声望保留；
- 已生成的原版商品、掉落和 `Mod*` 保留；
- 已去除的 `Physics.Owner` 不会恢复；
- 未先把数量调为 0 的动态原版 `BodyPart` 及槽内装备不会因物理卸载自动删除；
- 已应用的 base-only 外观继续作为原版 `Render` 字段保留；
- Safe Respec 已移除的技能与增加的原版 SP 不会因卸载自动恢复；它不留下来源账本；
- NPC Rescue Vault 使用原版 `CachedObjects` 保存完整原版 NPC；未释放条目在无 Mod 时仍可读取但不可见，卸载前应先恢复想保留的 NPC；
- 商人 tier offset、XP / 负重倍率、recoiler override 等未来计算恢复原版。

首次硬卸载步骤：

1. 完全退出游戏，复制目标存档；
2. 在副本中运行 `qudtweaker:audit`，需要时再运行 `qudtweaker:uninstall`；
3. 运行 `qudtweaker:npc-rescue`，恢复所有想保留的 Rescue Vault NPC；确认 Vault 计数为 0；
4. 如需清理扩展槽，保持 gameplay master 与身体扩展开启，把所有数量调为 0，返回游戏并确认装备和义体已进入背包；
5. 再关闭 gameplay master、装载期 XML 和 Debug 选项；
6. 完全退出并重启，在副本中确认角色、NPC、物品、义体和身体槽；
7. 再完全退出，移走 QudTweaker；
8. 无 Mod 载入副本，检查移动、NPC、装备、战斗和保存；
9. 如需重装测试，再载入无 Mod 保存过的副本，确认 BodyPart 没有重复。

不要在唯一长期存档上首次测试硬卸载，也不要手工编辑存档删除 BodyPart、突变、义体或物品部件。

外部 `GlobalConfig.json`、日志、旧版 Hybrid grant 状态、`state/appearance-baselines.json` 及其空的 `.lock` 协调文件不属于游戏存档；保留它们不会造成无 Mod 缺类。新版 Hybrid 一次性标记使用玩家对象上的原版整数属性，与奖励在同一存档中保存；旧外部状态只用于迁移。删除 Appearance baseline 文件也不会损坏存档，但会失去精确恢复第一次修改前外观的能力。

开发与审计协助：OpenAI Codex。Workshop 发布作者为 `lym666`。
