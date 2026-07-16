# QudTweaker 本轮实现与待验证事项

> 状态：本轮功能已经写入源码，尚未编译或实机测试  
> 更新日期：2026-07-14  
> 本地核对版本：Caves of Qud `2.0.211.50`  
> 原则：轻量、默认关闭、不增加自定义物品或义体类型、关闭或硬卸载后恢复原版未来规则。

用户已确认现有商人稀有池功能和除身体槽深度测试以外的既有功能运行正常。本文不再保留已完成功能的实施历史，只保留：

- 本轮已经写入源码、但尚未实机验证的功能；
- 尚未完成完整测试的身体 / 装备 / 义体槽；
- 身体和 Appearance 的持久化、兼容性与硬卸载测试矩阵；
- 仍可单独讨论的低优先级候选。

按用户要求，本轮没有编译、启动游戏或执行测试。新增源码只会在之后完全退出并重新启动游戏时由游戏加载。

## 本轮已经写入源码的范围

本轮实现：

1. 五组原版式身体 / 义体扩展；
2. 商人自动补货速度倍率；
3. 阻止玩家遭受未来的永久 Stat Sap 属性损失；
4. Esper Hunter 遭遇概率倍率；
5. 带轻量 UI 的突变候选重抽；
6. base-only、Render-only 的角色外观编辑与精确恢复；
7. 所有原版 `GenericInventoryRestocker` 商人与 Ichor merchant 的固定豪华追加库存。

明确不做：

- 实验性额外 `Thrown Weapon`；
- 自然生成物品的修饰词条概率；
- 定向解除单个 NPC 仇恨；
- 随处扎营；
- 完整属性 / 技能 / 突变 / Rapid Advancement 洗点。

Merchant rare-pool bonus 已经实现并由用户确认无须继续调整，不再列为待办。

## 一、身体 / 义体扩展

### 原版植入规则

当前版本没有独立的“植入容量”数值。一个身体部位要成为植入位置，必须同时满足：

```text
Extrinsic == false
Category == Animal
```

义体的 `Slots` 还必须匹配部位类型。本体 74 个明确义体定义只使用：

```text
Head / Face / Body / Back / Arm / Hands / Feet
```

因此：

- 一个合格的原版 `BodyPart` 最多放一个义体；
- 单数 `Hand` 没有对应的原版义体；
- 不存在“只加一个隐藏植入位、但不加身体 / 装备部位”的轻量原版标志；
- 不应放宽 `CanReceiveCyberneticImplant` 去允许 Extrinsic 或非 Animal 部位，否则卸载后原版终端不再承认这些位置。

### 最终选项与准确数量

所有选项默认 `0`，只影响原始玩家身体，并继续采用“只补不删”。

| 选项 | 新增原版结构 | 新增植入位 |
|---|---|---:|
| 完整额外头部组 | `Head → Face` | +2 |
| 完整额外手臂对 | `2 Arm → 2 Hand`，另有一个复数 `Hands` 聚合位 | +3 |
| 第二 Feet 组 | 一个复数 `Feet` 聚合位 | +1 |
| 额外生物可植入 Back | 普通 Animal、非 Extrinsic `Back` | +1 |
| 额外生物可植入 Face | 普通 Animal、非 Extrinsic `Face` | +1 |

这五项合计增加 **8 个**植入位置。标准 Humanoid 原有 8 个，因此全部开启后是 **16 个**。

这里的含义不是在每组自然数量之外再凭空追加一个植入位：

- 完整 `Head → Face` 本身已经提供 Head 与 Face 两位；
- 完整手臂对的两个 Arm 各一位，复数 Hands 再一位，两个单数 Hand 不提供义体位；
- Feet、Back 和额外生物 Face 各提供一位。

### 各结构的实现

#### 完整额外头部组

- 模仿原版 `TwoHeaded` 的父子结构；
- 唯一根 `Body` 下并列两个 Head，每个 Head 各有自己的 Face；
- 不改写既有 Head；新 Head 使用当前身体尚未占用的合法 laterality，标准人形通常得到 Left；
- 保留 Head 的 Mortal、laterality、肢解、卸装和再生语义；
- 不创建第二个根 `Body`。

#### 完整额外手臂对

- 模仿原版 `MultipleArms`；
- 两个新 Arm 各带一个同侧 Hand；
- 两只新 Hand 用稳定的 `SupportsDependent` key 支撑一个根 Body 下的复数 `Hands`；
- 新手臂对使用未占用的成对 laterality；标准人形通常得到 Lower Left / Lower Right；
- 这里只提供身体、装备和义体结构，不自动赠送 Multiple Arms 突变本身的额外攻击触发率。

#### 第二 Feet

- 模仿原版 `MultipleLegs` 的第二个复数 Feet 聚合位；
- 不改写既有 Feet；新 Feet 使用未占用的合法 laterality，标准人形通常得到 Hind；
- 它会正常参与 Mobility、肢解 / 再生、鞋类装备、护甲平均和 Feet 义体。

#### 额外生物可植入 Back

- 在唯一根 Body 下添加普通 Animal、非 Extrinsic Back；
- 同时得到一个背部装备位和一个 Back 义体位；
- 不使用 Equipment Rack 的 Cybernetic Back，因为该类型不能接收义体；
- 当前确认范围不再需要单独的“装备专用 Back”模式。

#### 额外生物可植入 Face

原版 `two-faced` 使用的 `Extra Face` 是 `Category=Metal` 且 `Extrinsic=true`，只能戴装备，不能植入。为了满足“额外 Face 也增加一个义体位”，选项必须改为：

- 在一个可用 Head 下添加普通 Animal、非 Extrinsic `Face`；
- 同时得到一个 Face 装备位和一个 Face 义体位；
- UI 名称使用“额外生物可植入 Face”，避免误称为原版 `Extra Face`；
- 它是一张真实生物 Face，会进入护甲平均、肢解 / 再生和装备逻辑。

### 持久化约定

- 只保存原版 BodyPart、原版装备、原版义体和稳定 Manager 字符串；
- 数量调低、选项关闭或总开关关闭时不删除已添加部位；
- 硬卸载后原版仍能反序列化这些部位和槽内对象；
- 重装后按 Manager 重新识别，不重复添加；
- 不迁移旧存档已有的裸 Hand；
- 不承诺身体交换、整套 anatomy 重建、变形或其他身体 Mod 主动重建身体树后仍保留动态部位。

### UI 与平衡风险

- 装备页和义体终端可以滚动，但同名 Head / Face / Arm / Back 较多时必须用 laterality 和 Description 区分；
- 经典纸娃娃对多手和大量抽象槽比 List Equipment 更脆弱；
- 新同类身体槽会进入原版 AV / DV armor averaging，空槽也可能稀释对应部位护甲；
- Head 是 Mortal，Feet 有 Mobility，Back 是 Integral，Arm / Hand / Face / Feet 会进入肢解和再生；
- 重复的非 OneOnly 义体和属性义体可能完整叠加，因此这些选项明确属于强力作弊。

### 身体扩展测试矩阵

每项分别测试 `0 / 1 / 开启后调回 0 / 总开关关闭`，并覆盖：

- 普通 Mutant 与 True Kin；
- Two-headed、Multiple Arms、Multiple Legs、Chimera；
- Helping Hands、Gun Rack、Equipment Rack、two-faced；
- 无活动 Hand 或非标准 body plan；
- 肢解后保存 / 读取、再生后保存 / 读取；
- 临时变形、domination、身体交换与返回原始身体；
- 经典纸娃娃、List Equipment、窄分辨率和义体终端；
- 与 Hexagun、Limbsmith 及其他修改 BodyPart 的 Mod 组合；
- 空槽与满装备时的 AV / DV；
- 重复义体、Cathedra、Gun Rack 和属性义体的叠加；
- 日志中没有 serialization、Body.UpdateBodyParts、装备 UI 或 cybernetics 异常。

## 二、商人自动补货速度倍率

### 选项设计

```text
Merchant restock speed multiplier
1–10，整数滑块，步长 1，默认 1
```

- `1` 完全等于原版；
- 不需要额外 Toggle；
- 独立于 Merchant stock expansion、书籍倍率、Tier offset、rare-pool bonus；
- 可即时生效，不要求完全重启；
- 只控制自动补货判定周期，不改变首次生成库存。

当前原版默认周期是 6000 ticks，即 5 天；每天 1200 ticks。有效周期按以下规则计算：

```text
effectiveFrequency = max(1 tick, ceil(originalFrequency / multiplier))
```

| 倍率 | 默认 5 天商人 | 14 天特殊商人 |
|---:|---:|---:|
| 1 | 5 天 | 14 天 |
| 2 | 2.5 天 | 7 天 |
| 5 | 1 天 | 2.8 天 |
| 10 | 0.5 天 | 1.4 天 |

使用向上取整可以避免整数 tick 除法让实际速度略高于玩家选择的倍率。

### 原版行为与实现边界

当前版本使用 `GenericInventoryRestocker.TurnTick(long,int)`：

- 首次库存不走周期倍率；
- 只有商人与玩家同区时才检查到期补货；
- 专业商人中不少使用 `Chance=71`，达到周期只代表进行一次 71% 尝试，不保证准时成功；
- 尝试后会更新原版 `LastRestockTick`，即使 71% 判定失败也是如此；
- 离区积累多个周期后，原版会按经过周期数提高下一次判定概率；
- 补货仍保留 important、`norestock`、玩家控制和所有原版过滤。

当前实现：

1. 只 patch `GenericInventoryRestocker.TurnTick(long,int)`；
2. 严格验证方法中恰好两次 `RestockFrequency` 字段读取；
3. 只在每次读取结果后调用 `long → long` helper 计算有效周期；
4. 任何时刻都不写入或临时替换商人的 `RestockFrequency` 字段，也不修改 XML blueprint 或扫描世界；
5. 对无效或非正数原周期 fail-open，继续原版。

这样既有和新生成商人都会生效。若既有商人距离上次尝试已经超过缩短后的周期，切换高倍率后会在下一次同区 TurnTick 进入原版判定；它不会凭空连续刷新多轮库存。

倍率降回 `1` 或卸载后：

- 未来判定立刻恢复商人保存的原版 5 天、14 天或其他自定义周期；
- 已生成的原版库存保留；
- 加速期间由原版写入的 `LastRestockTick` 合法保留，因此之后从最近一次真实尝试重新等待原版周期；
- 不留下 QudTweaker 自定义存档类型或倍率状态。

### 补货倍率测试

- 默认 6000 与特殊 16800 ticks，在 `1 / 2 / 3 / 5 / 7 / 10` 下的边界；
- 两个字段读取锚点、helper 正常与异常路径都保持原字段不变；
- 新商人首次 Stock 不变；
- 既有商人半周期时从 `1→10` 与 `10→1`；
- `Chance=71` 的成功、失败和离区多周期；
- 与 Tier offset、rare bonus、stock profile 同时开启；
- same-zone、异区、temporary、dominated、WasPlayer、important、`norestock`；
- 保存 / 读取、关闭、硬卸载后 `RestockFrequency` 仍是原值。

## 三、阻止永久 Stat Sap 属性损失

### 选项设计

```text
Prevent permanent Stat Sap attribute loss
No / Yes，默认 No，即时生效
```

开启时只保护原始玩家身体的六项主属性：

```text
Strength / Toughness / Agility / Intelligence / Ego / Willpower
```

保留原版：

- 命中、穿透和普通伤害；
- `DrainedStat` 与 `DidSpecialEffect` 标记；
- “permanently drain”消息及首次弹窗；
- 负面音效、AutoAct 中断和敌意变化。

也就是说，用户要求的弹窗仍然出现，但最后不会提交永久主属性减值。原版文字仍可能写“permanently drain”，这是为了不重写原版提示路径而接受的表现。

### 最窄实现

只对 `SapOnPenetration.FireEvent(Event)` 做严格形状验证的 transpiler：

- 定位其中唯一一次 `Statistic.BaseValue` 减值写入；
- 用同签名 helper 替换 setter；
- 仅当总开关与本选项开启、目标属于 `OriginalPlayerBody`、属性在六项白名单且本次是减值时跳过写入；
- 其他情况调用原 setter；
- 若方法签名或 IL 形状变化，记录兼容警告并 fail-open 为原版。

不采用“先扣再 Postfix 恢复”，因为那会触发两轮 StatChange 通知，并产生短暂的真实属性下降。

明确不保护：

- `Hitpoints` 与 Life Sap；
- NPC、同伴或 domination 控制中的 NPC 身体；
- 临时 Penalty / Bonus / StatShifter；
- 其他系统造成的永久属性变化；
- 过去已经损失的属性。

Enigma Snail 如果通过同一个 `SapOnPenetration` 永久吸取 Willpower，也会被该六属性规则保护。关闭或卸载后只影响未来攻击，不补扣此前被阻止的数值，也不写入自定义存档状态。

## 四、Esper Hunter 遭遇概率倍率

### 选项设计

```text
Esper Hunter encounter chance multiplier
0%–100%，滑块，步长 5%，默认 100%
```

- `100%` 完全原版；
- `50%` 把原版已经判定为会发生的正常遭遇再独立减半；
- `0%` 阻止未来正常 zone-activation Esper Hunter 遭遇；
- 只改变遭遇概率，不改变 Psychic Glimmer、猎手数量、强度、类型或突变。

### 最窄实现

对 `PsychicHunterSystem.GetNumPsychicHunters` 做 Postfix：

1. 原版结果为 `0` 时不做任何事；
2. 原版结果大于 `0` 时按滑块再进行一次独立百分比判定；
3. 失败则把结果改为 `0`，成功则保留原版结果。

这使最终正常遭遇概率严格等于原版概率乘以滑块倍率，同时保留：

- Glimmer 门槛；
- zone / world `AmbushChance`；
- ambient stabilization；
- 原版生成的猎手数量和强度；
- 已经生成的猎手。

不影响：

- Wish 或其他直接创建猎手的调试路径；
- `ExtradimensionalHunterSummoner` 等怪物能力；
- Psychic Glimmer UI；
- 已经访问过的区域重新掷一次。

原版会在遭遇判定前把区域写入 `Visited`，所以倍率挡掉一次后，后来改回 100% 也不会让同一区域重新判定。这是保留原版访问语义的刻意结果。

测试 `0 / 50 / 100%`、高低 Glimmer、新区域与已访问区域、世界地图、`AmbushChance=0/10`、ambient stabilization、直接 Wish / summoner 路径，以及即时开关与硬卸载。

## 五、突变候选重抽 UI

### 选项设计

```text
Enable mutation choice reroll
No / Yes，默认 No
```

启用后，在原版选择新突变的候选弹窗末尾增加：

```text
Reroll choices
```

选择重抽时：

- 丢弃当前显示的候选集合；
- 重新使用原版有效突变池生成候选；
- 每次点击都继续推进原版 `RandomMutationBuy` seeded-random channel，避免因为重复使用同一 seed 而卡在同一组；
- 不获得突变、BodyPart、journal、属性或 Mutation Points；
- 不扣 MP；
- 可无限重抽，这是刻意提供的强力作弊；
- 只有最终选择一个突变后才按原版成功一次并扣费一次。

必须继续使用原版：

- `Mutations.GetMutatePool`；
- 候选数量事件与不足候选时的处理；
- defect、genotype、Esper / Chimera 限制；
- 变体选择；
- Chimera 候选附带的额外肢体标记；
- Unstable Genome 的免费选择、journal、声音和最终安装流程。

`Irritable Genome` 的定义就是绕过选择并随机突变，因此保持原版随机，不显示重抽 UI。

保留原版购买前确认和进入候选后必须选定一个结果的语义，不额外制造免费取消 / 回退路径。原版候选 Popup 没有适合直接追加动作的扩展点；当前实现只替换 `StatusScreen.BuyRandomMutation` 的候选选择循环，没有全局 patch 其他 Popup。方法签名或关键流程不匹配时会 fail-open 回原版 UI。

重抽过程只保留当前 UI 的临时候选，并推进玩家对象已有的原版随机种子整数；不向存档写入 QudTweaker 类型。最终得到的仍是原版突变与原版 BodyPart，卸载后完全可读。

维护风险：这一功能需要镜像当前版本的一部分原版购买流程。现有结构守卫会核对候选池、候选数量、Chimera 掷骰、Popup 与 AddMutation 五个关键调用，但不能证明未来版本的所有算法语义都没有变化；游戏更新后仍应重新审计该方法。

测试范围：

- 正常 MP 购买，确认 MP 只扣一次；
- Unstable Genome；
- Chimera 的候选肢体标记随候选一起重抽且只应用最终结果；
- Esper / Chimera pools、defect 与 variant；
- Irritable Genome 仍无选择 UI；
- 有效池不足三个、所有突变已拥有；
- Rapid Advancement 后续流程；
- 连续多次重抽、最终选择与原版确认弹窗。

## 六、Base-only Appearance 编辑器

### 当前实现状态

`0.5.0` 源码已经实现静态 Wish `qudtweaker:appearance`；启用 Debug XML 时，Wish Menu 同时显示入口。本轮没有编译或实机测试，不能把以下行为视为已经验证通过。完整设计、拒绝路径和测试矩阵见 [Appearance-Roadmap.zh-CN.md](Appearance-Roadmap.zh-CN.md)。

Catalog 分两层：

- Tier A：精确 base 数据中的 24 个 Caste / Calling subtype 和 9 个 pregen；
- Tier B：只从游戏本体 ObjectBlueprint XML 与本体继承关系证明来源的 humanoid tile；任何关键来源无法证明时，Tier B 整组 fail-closed，但 Tier A 继续可用；
- merged subtype / blueprint、Workshop PNG、raw path 和任意搜索结果都不能进入 catalog。

UI 使用搜索与原生 Popup / option-list 分页，不添加自定义 screen part。前景色和细节色只接受原版 solid color；pregen 可以应用其 canonical background。选择 subtype 条目或执行 Subtype reset 都只改 Render，不改变玩家真实 `Subtype`。

### 写入与恢复边界

入口和最终 commit 都要求当前对象仍是 `OriginalPlayerBody`，并拒绝 Phased 状态、无稳定 GameID 或非 base 当前 baseline。首次 baseline 不是 base-only 时不会创建外部状态，也不会继续 Apply；这避免把其他 Mod 的 texture 路径固化成 QudTweaker 可恢复基线。

第一次 Apply 前按 GameID 把 Tile、ColorString、TileColor、DetailColor、RenderString、Blueprint/Subtype、game build、schema 与 catalog provenance 原子保存到：

```text
DataManager.LocalPath("QudTweaker/state/appearance-baselines.json")
```

同一 GameID 的首次记录永不覆盖；损坏、缺字段或 schema 不匹配时严格失败，不静默重置。实现不读取或生成 Player Object ID。精确 Restore 还要求保存的 Blueprint/Subtype 与当前原始玩家身体匹配；Subtype reset 则只在当前 subtype 严格属于 base 24 项时恢复其 canonical Tile + DetailColor，并保留当前前景和 background。

玩家存档只写原版 `Render` 字段，不写 catalog ID、QudTweaker `IPart`、`Effect`、GameState/GameSystem 或其他自定义存档类型。卸载后已应用的合法本体外观应继续可读；外部 baseline 删除后只会失去精确恢复能力。这些持久化结论仍必须用文档中的 save / disable / physical remove / reinstall 矩阵实测。

## 七、固定豪华商人追加库存

### 单一开关

```text
Enable fixed luxury merchant stock additions
No / Yes，默认 No，需要完全重启
```

这一个开关同时控制两组 additive 库存：

1. 所有使用原版 `GenericInventoryRestocker` 的商人每轮一次的固定 Artifact 7/8 与强力物品包；
2. 只给 Ichor merchant 的额外固定稀有液体包。

它不替换原版 Stock / Restock 结果，也不让 Merchant stock profile 倍率再次放大固定包。切换后已有库存不立即重抽；在下一次首次 Stock 或 Restock 才体现。所有生成结果都是原版物品、原版容器和原版液体。

### 全部 GenericInventoryRestocker 商人的固定包

范围不再限于标准 `DromadTrader1–8`。任何使用原版 `GenericInventoryRestocker` 的商人都会在每次首次 Stock 或后续 Restock 的整轮中固定得到一包；同一轮不会因为商人内部的多个库存来源而重复追加。不使用该原版补货部件的静态商店或特殊交易来源不在此范围内。

- 将 Artifact 7/8 递归叶子展开、按 blueprint 去重，并排除唯一物、任务物与明确危险的 Hand-E-Nuke；
- 99 种确认保留的原版叶子物品每种固定生成 1 件，不进行出现概率抽取；
- `DataDisk` 固定提高到总计 10 张，保留其原版 schematic 随机；
- 额外强力包各 1 件：Metamorphic Polygel、NectarTonic、Small Sphere of Negative Weight、Hoversled、Programmable Recoiler、Phase Cannon、Spaser Rifle、Linear Cannon、Space Inverter、Zetachrome Lune、Zetachrome Apex、Zetachrome Gloves、Zetachrome Pumps、Dream Rondure、UbernostrumTonic；
- `FactionDeed` 固定 1 张；
- Portable Wall 与 Spiral Borer 已在 99 项内，因此不重复。

每轮合计固定追加 115 种、124 件：99 种主清单、15 种强力补充、1 张 FactionDeed，其中 DataDisk 从 1 件提高为 10 件。15 种强力补充与 99 种主清单没有重复。

Data Disk、Ruin Recoiler、SingleSkillsoft3、Schemasoft3 等对象是否出现和数量固定，但其具体 schematic、目的地或内容继续由原版内部逻辑决定。

### Ichor 固定液体包

只对原版 Ichor merchant 生效。不使用 `Random Rare Phial`，而是用纯 XML 明确额外追加五种液体，各 5 个原版容器：

| 液体 | 容器 |
|---|---|
| cloning draught | 原版 waterskin |
| neutron flux | 原版 phial |
| brain brine | 原版 phial |
| sunslag | 原版 phial |
| warm static | 原版 Entropy Cyst |

因此实际结果严格是每种 5 个，而不是带重复可能的 25 次随机液体抽取。这里不增加自定义物品，也不需要 C# 动态创建和灌装容器。

### 待验证

- 标准 Dromad、Ichor 及其他使用 `GenericInventoryRestocker` 的专业商人的首次 Stock、自动 Restock 和手动触发 Restock；
- 每个适用商人在每轮 Stock / Restock 中只得到一份固定包，即使其内部存在多个库存来源；
- Tier 1–8、Tier offset、stock profile、rare-pool bonus 与固定包同时开启；
- 每个固定 blueprint 恰好一次，DataDisk 总数恰好 10，Portable Wall / Spiral Borer 不重复；
- 唯一物、任务物和 Hand-E-Nuke 没有进入库存；
- Ichor merchant 在通用固定包之外严格得到五种液体各 5，并且其他商人不会得到专属液体包；
- 关闭开关、总开关及硬卸载后未来补货恢复原版；既有商品和已购商品仍可读取；
- 长交易列表的 UI、补货耗时、保存体积和日志无异常。

## 八、永久身体 / 装备槽仍需测试

当前源码包含：

| 类型 | 可选额外数量 | 新增义体位 |
|---|---:|---:|
| 完整 `Head → Face` | 0–1 | +2 |
| 完整额外手臂对 | 0–1 | +3 |
| 复数 `Feet` | 0–1 | +1 |
| 生物可植入 `Back` | 0–1 | +1 |
| 生物可植入 `Face` | 0–1 | +1 |
| 裸 `Hand` | 0–4 | 0 |
| `Missile Weapon` | 0–4 | 0 |
| `Floating Nearby` | 0–2 | 0 |

其中既有抽象槽继续保留，不在本轮改名：

- `Missile Weapon / Missile Weapon (2)` 是原版同类槽的正常编号表现；
- 裸 Hand 可以持武器，但不等价于完整 Arm pair；
- Floating Nearby 没有义体位，且 `NoArmorAveraging=true`，额外装备效果可能完整叠加；
- 数量降低、关闭或卸载时仍不删除已有原版 BodyPart。

必须在可丢弃存档副本执行硬卸载往返：

```text
有 QudTweaker，添加槽并装备 / 植入，保存 A
→ 关闭选项，保存 B
→ 完全退出并移走 QudTweaker
→ 无 Mod 载入 B，检查并保存 C
→ 重装 QudTweaker，载入 C
```

确认 A、B、C 均可读取，装备和义体不丢失，没有 missing type / serialization error，重装后也不重复添加 BodyPart。

## 九、已经决定不实施

| 功能 | 决定 |
|---|---|
| 额外 Thrown Weapon | 删除未来实验项；不进入 Options |
| 自然生成物品修饰概率 | 不做；现有词条安装上限功能保持不变 |
| 定向 NPC pacify | 不做 |
| 随处扎营 | 不做 |
| 完整洗点 | 不做；不清空技能、突变、属性或 Rapid Advancement 后粗暴退款 |

这些项目不再列入优先级，除非用户以后明确重新提出。

## 十、仍可单独讨论的低优先级方向

1. **Wish Menu 继续扩展**：Appearance 与 `allloved` 入口已经实现；仍可研究 restock、quest debug、not lost 和定向疾病治疗，但不属于本轮已确认实现；
2. **存活同伴召回**：只作为小型救援命令候选，不扩张成完整同伴管理 UI。

## 主要参考

### 本地当前版本

- `Base/Bodies.xml`：基础类型、Humanoid、Extra Face、Equipment Rack；
- `Base/Items.xml`：原版义体 `Slots`；
- `BodyPart.CanReceiveCyberneticImplant`；
- `TwoHeaded`、`MultipleArms`、`MultipleLegs`、`ModTwoFaced`；
- `GenericInventoryRestocker`；
- `SapOnPenetration.FireEvent`；
- `PsychicHunterSystem`；
- `MutationsAPI.BuyRandomMutation` 与 `StatusScreen.BuyRandomMutation`；
- base `Subtypes.xml`、`EmbarkModules.xml`、ObjectBlueprint XML 与原版 `Render` 序列化字段。

### 社区背景

- [Esper Hunters make the late game intolerably boring](https://www.reddit.com/r/cavesofqud/comments/1co6pj8/esper_hunters_make_the_late_game_intolerably/)
- [Is there really no mod for reducing Esper Hunter frequency?](https://www.reddit.com/r/cavesofqud/comments/1aklznc/is_there_really_no_mod_for_reducing_esper_hunter/)
- [Something cut my wisdom in half](https://www.reddit.com/r/cavesofqud/comments/18sghmz/something_cut_my_wisdom_in_half/)
- [What are all verified sources of new mutation reroll?](https://www.reddit.com/r/cavesofqud/comments/1sa994c/what_are_all_verified_sources_of_new_mutation/)
- [Hexagun](https://steamcommunity.com/sharedfiles/filedetails/?id=2462160816)
- [Limbsmith](https://steamcommunity.com/sharedfiles/filedetails/?id=2645492028)
- [Stat Saps Be-Gone](https://steamcommunity.com/sharedfiles/filedetails/?id=2281179694)
