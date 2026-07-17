# Safe Respec（轻量技能洗点）调查与实现设计

> 更新日期：2026-07-17  
> 核对对象：本机当前 `Assembly-CSharp.dll` 与 `Skills.xml`  
> 当前状态：代码已实现并通过本机游戏程序集静态编译，尚待实机存档测试  
> 本文只讨论玩家技能洗点；`NPC Recovery` 留到下一阶段

## 最终方向

Safe Respec 定义为一个由玩家主动确认的作弊功能，而不是原版经济的精确审计器。

因此第一版明确采用以下规则：

1. **不保存任何技能来源账本。**
2. **不区分**技能是花 SP 购买、出生获得、NPC 教授、训练书获得，还是由其他永久机制授予。
3. 对所有可识别的原版技能，按**当前 `Skills.xml` 中的 Cost**退款。
4. 当前仍由 skillsoft、义体、装备或烹饪效果提供的技能，能识别时尽量保留，并且不退款。
5. 不追溯历史价格、声望花费、永久增加的 SP，也不试图恢复一次性副产物。
6. 不为跨树 `Prereq` 建依赖闭包；它不会造成已知的坏档或空引用风险。
7. 使用原版 `RemoveSkill` 流程移除技能，避免遗留能力、事件或属性修正。

这意味着玩家可以把 NPC 教授、出生赠送、训练书甚至其他永久赠送的技能换成 SP。该行为是**有意允许的作弊结果**，不是需要修复的来源识别错误。

## 一、为什么不再追踪来源

技能最终都存成玩家身上的 `BaseSkill` 部件，并汇入：

```text
XRL.World.Parts.Skills.SkillList
```

技能对象本身不长期保存：

- 是不是花 SP 买的；
- 教授它的 NPC；
- Water Ritual / Training Book 的 Context；
- 当时支付了多少 SP 或声望。

事件发生时可以看到 `Source` 和 `Context`，存档之后却无法可靠还原。若要精确区分，只能从获得当刻开始建立并持久化账本；旧存档仍然需要猜测。

本方案不再解决这个问题，也因此完全取消：

- 玩家 StringProperty 中的 JSON 账本；
- 外部 GameID 状态文件；
- 技能购买、NPC 教学和训练书事件补丁；
- 旧技能人工分类；
- 收据、generation、pending transaction 和重装 reconciliation。

洗点只读取执行当刻的原版状态。Mod 移除后，存档里不会留下 QudTweaker 的自定义持久化数据或序列化类型。

## 二、洗点的实际范围

| 项目 | 第一版处理 |
|---|---|
| 原版技能树 | 移除，按当前 Cost 退款 |
| 原版 power | 移除，按当前 Cost 退款 |
| Cost 为 0 的附带技能 | 移除，退款 0 |
| NPC / Water Ritual 教授的技能 | 与普通技能相同，允许换成 SP |
| 出生、训练书、永久效果授予的技能 | 与普通技能相同，允许换成 SP |
| 当前 skillsoft / 义体提供的技能 | 能检测时保留，退款 0 |
| 当前装备提供的技能 | 能检测时保留，退款 0 |
| 当前烹饪临时提供的技能 | 能检测时保留，退款 0 |
| 无法映射到当前 Skills.xml 的未知或 Mod 技能 | 保留，退款 0 |
| 属性点、突变点、突变等级 | 不处理 |
| 声望、训练书状态、配方、Sifrah insight | 不回滚 |

“保留外部提供技能”只是一次**当前运行时扫描**，不是来源历史。玩家若希望把重叠技能也洗掉，可以先卸下装备、卸载义体或等待临时效果结束，再次运行洗点。

## 三、退款口径

### 1. 按当前 Cost，而不是历史支付

规划器通过当前 `SkillFactory` / `Skills.xml` 将运行时 Class 映射回技能条目，并读取当前 Cost。

这会有意产生以下结果：

- 免费学到一个 Cost 150 的技能，洗点得到 150 SP；
- 旧版本购买价格与当前版本不同，按当前版本退款；
- 其他 Mod 修改 Cost 后，按当前可见 Cost 退款；
- Cost 0 项只被移除，不产生 SP。

这是一个简单、可预览、对旧存档也一致的作弊规则。

### 2. 增加 `SP.BaseValue`，不制造负 `Penalty`

不能简单执行：

```text
SP.Penalty -= refund
```

因为本方案允许免费来源退款，退款额可能超过历史 SP 支出，从而把 `Penalty` 降成负数。推荐直接执行等价于永久增加可用技能点的操作：

```text
SP.BaseValue += successfulRefund
```

这样当前可用 SP 精确增加退款额，也与游戏中永久增加技能点的机制兼容；不尝试判断玩家过去“理论上应该有多少 SP”。

### 3. 同一运行时 Class 只退款一次

当前本体中 `Cudgel_ChargingStrike` 同时出现在 Axe 与 Cudgel 两棵树，但运行时仍是同一个技能 Class，两个条目的 Cost 目前也相同。

规划器必须按 Class 去重：

- 相同 Class、相同 Cost：只移除和退款一次；
- 若未来出现相同 Class、不同 Cost：保留并显示为歧义项，不猜价格。

## 四、移除流程

必须使用原版入口：

```text
XRL.World.Parts.Skills.RemoveSkill(BaseSkill)
```

它会执行技能自己的 `RemoveSkill(GameObject)`、移除部件、更新 `SkillList`，并发送原版移除事件。直接删除 Part 或直接改 `SkillList` 可能遗留 activated ability、StatShifter、事件注册或其他状态。

建议流程：

```text
1. 确认目标是原始玩家身体，并且 Skills 与 SP 存在
2. 快照 Skills.SkillList，并按运行时 Class 去重
3. 扫描当前外部提供者，建立本次 protected Class 集合
4. 将 Class 映射到当前技能条目；未知项保留
5. 显示将移除、将保护、将跳过的项目与预计退款
6. 玩家明确确认
7. 先移除 power，再移除技能树
8. 每项都调用原版 Skills.RemoveSkill
9. 只有确认该 Class 已不存在时，才记为成功并增加对应 SP
10. 显示实际移除数、实际退款和失败/跳过项
```

先 power 后技能树很重要。原版移除技能树时，只会递归移除 Cost 为 0 的子项；已经单独学会的付费 power 不会可靠地随树一起消失。

第一版不做跨存档事务、持久 pending 状态或复杂回滚。单项失败时记录日志并跳过，其他项目可以继续；SP 只针对已经验证移除成功的项目发放。这样即使其他 Mod 的技能在移除时抛异常，也不会对失败项退款。

重复运行天然幂等：已经移除的 Class 不再位于 `SkillList`，第二次预计退款为 0。

## 五、当前外部提供者可以追踪到什么

这里采用 best-effort 保护：只读取执行洗点时仍然存在的提供者，不保存历史。

### 1. Skillsoft 与相关义体

`CyberneticsSingleSkillsoft` 和 tree skillsoft 使用原版整数属性追踪提供关系：

```text
<Class>Skillsofts
<Class>DependsOnSkillsoft
```

其中前者记录当前提供者数量，后者表示该技能曾由 skillsoft 实际添加。tree skillsoft 会对它提供的各个 power 做同类追踪。

此外还应扫描当前植入物本身：

- `CyberneticsSingleSkillsoft.Skill`；
- `CyberneticsTreeSkillsoft.Skill` 及其 power；
- `CyberneticsCommunicationsInterlock.SkillApplied`，它提供 `Persuasion_RebukeRobot`。

本次扫描发现仍有对应提供者时，把相关 Class 标为 `[义体提供]`：保留，退款 0。

这也覆盖“玩家先购买技能，后来又装上同技能 skillsoft”的重叠情况。虽然此时 skillsoft 未必拥有该技能部件，洗点也不会在义体仍安装时把底下的购买技能抽走，从而避免义体不立即重新触发的问题。

### 2. 装备的 `SkillOnEquip`

`SkillOnEquip` 的关键字段是：

```text
ClassName
AddedID
```

它只在装备生效且目标原本没有该技能时记录 `AddedID`，卸装时再决定是否移除。

洗点时应扫描当前玩家所有正在生效的已装备对象。只要活动的 `SkillOnEquip.ClassName` 匹配，就把该 Class 标为 `[装备提供]`，不要求 `AddedID` 非零。

采用这个较宽松的保护条件，可以避免“技能原本是玩家买的，因此装备没有记录所有权；洗点移除后装备又没有立即补回”的状态缝隙。玩家卸装后再次运行即可洗掉该技能。

### 3. 烹饪临时技能

通用实现是：

```text
ProceduralCookingEffectUnitSkill<T>
TrackingProperty = "Equipped" + typeof(T).Name
```

效果真正添加技能时，还会在玩家上写入：

```text
Equipped<Class>
```

当前本体中确认存在的具体实例是：

```text
CookingDomainFear_UnitIntimidate
    -> ProceduralCookingEffectUnitSkill<Persuasion_Intimidate>
```

这类烹饪技能通常直接添加 Part，而不进入 `Skills.SkillList`，所以只枚举 `SkillList` 的洗点本来就不会把它当成候选项。规划器仍可检查活动效果和 `Equipped<Class>` 属性，把检测结果显示为 `[烹饪临时提供]`。

如果烹饪生效前玩家已经拥有同一技能，效果可能只负责临时加成而不拥有技能 Part。此时洗掉原有技能最多让相关加成暂时没有主体，等效果结束时仍会正常清理；没有发现坏档风险。为了界面行为更容易理解，第一版仍建议检测到活动提供者时保护该 Class。

### 4. 检测边界

可以可靠保护的是已知本体提供者和使用上述原版追踪字段的 Mod。无法保证识别：

- 其他 Mod 自己实现、且没有使用 `SkillOnEquip` 或原版 skillsoft 的提供者；
- 已经结束或卸除的历史提供者；
- 直接添加技能 Part、但不进入 `Skills.SkillList` 且没有可识别标记的系统。

这些边界不需要持久化解决。界面只应说明“已检测到的当前提供者”，不要声称完整追踪所有来源。

## 六、跨树 `Prereq` 会不会产生恶性 Bug

结论：**没有发现会导致坏档、崩溃或空引用的恶性问题，因此不需要建立依赖闭包。**

当前 `Skills.xml` 有 27 条 prerequisite 边，其中 4 条是跨树边，涉及 3 个运行时 Class：

| 技能 | 跨树前置 | 去掉前置后的结果 |
|---|---|---|
| `Acrobatics_Tumble` | `Tactics_Juke` | Tumble 自身的 +1 DV 仍可工作；只失去依赖 Juke 的相关互动 |
| `Cudgel_ChargingStrike` | `Tactics_Charge` | 运行时代码不解引用前置对象；技能仍可被其他系统按 `HasSkill` 检测 |
| `ShortBlades_PointedCircle` | `Tactics_Juke` | 主要由 Juke 的逻辑使用；没有 Juke 时基本变成闲置技能 |

`PowerEntry.MeetsRequirements` 对 `Prereq` 的检查发生在**学习时**。技能获得后，原版没有持续维护“前置技能对象”，移除前置也不会自动移除后置。

可能出现的非恶性现象只有：

- 后置技能暂时失效或只剩部分效果；
- 技能界面显示一个当前已不满足学习条件、但角色仍拥有的技能；
- 重新购买时的顺序略显奇怪。

完整洗点通常会同时移除前置和后置，所以这些现象也很少留下。若后置恰好因外部提供者而被保护，它最多暂时闲置；卸下提供者或重新学习前置即可恢复。

因此第一版不锁 `Prereq` 前置、不计算拓扑闭包，只保留“power 先于技能树”的移除顺序。唯一额外闭包是原版移除 API 所需的外部提供者保护：若受保护的 power 为 Cost 0，其父树也暂时保护；若受保护的是技能树，其 Cost 0 子项也一起保护，避免移除父树时被原版递归删除。这是移除所有权保护，不是学习前置追踪。

## 七、不会回滚的一次性副产物

部分技能在学习瞬间产生额外效果，而普通 `RemoveSkill` 不会逆转它们：

| 技能/类别 | 洗点后仍可能保留的内容 |
|---|---|
| Tinker I / II / III | 已学配方、`ReceivedTinker*Recipe` 标记、Tinkering Sifrah insight |
| Snake Oiler | 已发放的 Social Sifrah insight |
| Proselytize | 已发放的 Social Sifrah insight；技能能力本身仍由正常移除逻辑处理 |
| Inspiring Presence | 已发放的 Social Sifrah insight |
| Longstrider / Conatus | 曾经附带添加的 `Tactics_Run`；若 Run 位于本次标准技能快照中，它也会作为 Cost 0 项被移除 |
| Mind over Body | 不会恢复学习当刻被清除的旧 `Famished` 状态 |

这些不是存档损坏，只是洗点不能让时间倒流。第一版不锁住这些技能、不追回副产物，也不为此建立账本。确认对话显示一条统一警告即可。

## 八、建议界面

建议入口：

```text
qudtweaker:safe-respec
```

确认页至少显示：

| 分组 | 内容 |
|---|---|
| 将移除 | 技能树数、power 数、Cost 0 项数 |
| 预计退款 | 按当前 Skills.xml Cost 合计的 SP |
| 当前外部保护 | skillsoft / 义体 / 装备 / 烹饪提供的 Class 与来源标签 |
| 跳过 | 未知 Class、同 Class 不同 Cost 的歧义项 |

确认文字应明确说明：

> 这是作弊型洗点。所有被移除的已知技能都会按当前价格换成 SP，包括出生、NPC、训练书和其他免费来源；历史花费与一次性奖励不会还原。是否继续？

执行后再显示实际结果，而不是只显示预计结果。

## 九、实现代码边界

不需要购买入口或技能事件 Harmony 补丁。当前实现由独立的命令、规划器和当前提供者扫描器组成：

```text
Scripts/Respec/SafeRespecCommands.cs
Scripts/Respec/SafeRespecPlanner.cs
Scripts/Respec/ActiveSkillProviderScanner.cs
```

职责建议：

- `SafeRespecCommands`：Wish/Menu 入口、原始身体检查、确认与结果显示；
- `SafeRespecPlanner`：快照、Class 去重、条目解析、排序、移除和退款；
- `ActiveSkillProviderScanner`：只读扫描当前义体、装备、烹饪效果与原版追踪属性。

核心兼容性检查：

```text
XRL.World.Parts.Skills.SkillList
XRL.World.Parts.Skills.RemoveSkill(BaseSkill)
SkillFactory / SkillEntry Cost 映射
Statistic.BaseValue
CyberneticsSingleSkillsoft / CyberneticsTreeSkillsoft
SkillOnEquip.ClassName / AddedID
ProceduralCookingEffectUnitSkill<T>
```

若关键移除 API 或 SP 属性不可用，命令应停止并给出错误；若只是某种外部提供者扫描失败，则显示警告并继续让玩家选择，不需要把整个功能做成严格 fail-closed。

## 十、实机测试清单

### 基础退款

- 普通购买的技能树和 power 被移除并按当前 Cost 退款；
- 出生技能、NPC 教授技能、训练书技能也被移除并退款；
- Cost 0 项被移除但不退款；
- 第二次运行退款为 0；
- SP 增加写入 BaseValue，不产生负 Penalty；
- `Cudgel_ChargingStrike` 不重复退款。

### 移除正确性

- power 先于技能树移除；
- activated ability、属性修正和事件注册由原版 RemoveSkill 正常清理；
- 跨树前置与后置一起洗掉时不报错；
- 人为留下不满足前置的技能时不崩溃、不坏档；
- Tinker 配方与 Sifrah insight 按设计保留。

### 当前外部提供者

- single skillsoft、tree skillsoft、重复 skillsoft；
- communications interlock；
- 已装备 `SkillOnEquip`，包括 `AddedID == 0` 的重叠情况；
- 烹饪临时 Intimidate 生效与结束；
- 先卸装/卸载/等待效果结束，再运行时该技能恢复为可洗候选。

### 兼容与故障

- 未知 Mod 技能跳过且不退款；
- 某个技能移除抛异常时，仅该项失败，其他项和 SP 结果仍可解释；
- domination/body swap 时只允许原始玩家身体执行；
- 保存、重载、回档后没有 QudTweaker 来源账本；
- 物理移除 Mod 后，存档不要求加载 QudTweaker 自定义状态类型。

## 最终建议

当前代码已经按这个轻量方案实现：

- **来源问题交给玩家承担；**
- **当前外部提供者尽力自动保护；**
- **跨树前置不做严格闭包；**
- **按当前 Cost 向 SP BaseValue 发放退款；**
- **只用原版 RemoveSkill 改动技能；**
- **不向存档写任何 QudTweaker 洗点状态。**

它不再试图证明每一点 SP 都“合法”，但仍防住真正值得防的工程问题：重复退款、外部提供者状态缝隙、直接删 Part 留残留，以及移除失败却照常退款。
