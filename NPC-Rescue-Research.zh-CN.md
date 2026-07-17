# NPC Rescue / Recovery 调查与实现设计

> 更新日期：2026-07-17  
> 核对对象：本机当前 `Assembly-CSharp.dll`、原版 Object Blueprints、Wish 与任务流程  
> 当前状态：第一版代码、菜单、选项、兼容自检与静态编译已完成；尚待游戏内存档副本验证  
> 本文讨论 NPC 找回、复活与重建；不自动修复任务日志

## 最终结论

这个功能可以做，而且有一条比“重新生成同名 NPC”可靠得多的实现路线：

1. **对未来发生的死亡，保存 NPC 的原对象。**
   在原版 `BeforeDestroyObjectEvent` 已经执行、但 NPC 尚未真正被销毁时，把符合条件的原对象移入 `ZoneManager.CachedObjects`。这个容器本来就会随存档序列化，原版 `Reconstitution` 也使用相同思路保存待恢复对象。
2. **玩家运行 `qudtweaker:npc-rescue` 时，再把该原对象取出并放到玩家附近。**
   这样保留同一个对象 ID、程序生成的名字、突变、技能、派系、对话部件、任务引用和其他运行时状态。
3. **死亡时已经掉到地上的装备、货物和尸体不回收。**
   原版掉落流程发生在最终销毁之前；保存的是已经完成死亡掉落后的 NPC，因此不会把同一套装备复制一份。
4. **旧存档中已经死亡、未被安全网保存的 NPC，按证据强度降级处理。**
   依次尝试当前内存墓地中的原对象、带 `SourceID` / `SourceBlueprint` 的尸体，最后才允许玩家明确确认后按固定蓝图重建。
5. **NPC 存在不等于任务已经恢复。**
   死亡触发过的 quest step、成就、XP、声望、派系敌意和剧情分支不会自动回滚。需要时交给原版 `questdebug`，不要让 NPC Rescue 猜测任务状态。

第一版建议做成“**精确保存优先、证据重建兜底、任务修复分离**”的工具，而不是扫描一个名字后无条件生成对象。

## 一、为什么不能只调用 Wish 生成 NPC

原版 Wish 已经能按 Object ID 生成对象；Wiki 也说明，无法匹配专用命令的输入会搜索蓝图并生成最接近的对象。`questdebug` 则能查看和调整任务步骤。[Wishes - Official Caves of Qud Wiki](https://wiki.cavesofqud.com/wiki/Wishes)

社区通常也建议用 Wish 重新生成死亡或缺失的固定 NPC。例如 Steam 上缺失 Mamon 的案例直接使用其名字生成；也有玩家用同样办法恢复 Q-Girl。[How do I spawn in an NPC?](https://steamcommunity.com/app/333640/discussions/0/3075369490075771388/)、[Main Quest Softlocked?](https://steamcommunity.com/app/333640/discussions/0/594008890765610550/)

但 Wish 生成的是**新对象**，不是原来的 NPC：

- 新 ID 可能无法满足按旧 ID 保存的程序生成任务；
- 程序生成的传奇名字、派系关系、突变、技能、随从关系和历史状态会丢失；
- 固定 NPC 的默认装备、任务物品和商人库存会重新生成，可能复制物品；
- 旧对象可能只是位于未加载区域，生成新对象会制造两个 NPC；
- 已经因死亡推进或失败的任务不会因为同名对象出现而自动回滚。

玩家报告也印证了这个边界：Wish 有时能救回流程，但也有人遇到商人或任务状态被重建操作弄乱。[Critical NPC died](https://www.reddit.com/r/cavesofqud/comments/18d0tsk)

因此，NPC Rescue 的价值不是增加一个生成命令，而是优先保住和找回**原对象**，并在不得不重建时把风险明确显示出来。

## 二、原版死亡流程的实际结构

当前程序集中，普通 NPC 死亡大致经过：

```text
GameObject.Die
  -> AfterDieEvent
  -> EarlyBeforeDeathRemovalEvent
  -> BeforeDeathRemovalEvent
       Corpse 在这里生成，物品/装备在死亡移除流程中掉落
  -> OnDeathRemovalEvent
  -> DeathEvent
  -> GameObject.Destroy
       BeforeDestroyObjectEvent.Check
       Energy.BaseValue = 0
       OnDestroyObjectEvent
       Physics.TeardownForDestroy(MoveToGraveyard: true)
```

这带来两个关键结论：

- 在 `BeforeDestroyObjectEvent.Check` 返回之前截住对象，尸体和掉落已经处理，但最终 `OnDestroy`、Energy 清零和 Graveyard 入队尚未发生；
- 这正好是保存原对象的最佳时点，既不复制物品，也不需要从已经完全销毁的状态逆向拼回 NPC。

### `Dying` 状态不会永久卡住

`GameObject.Die` 在 `finally` 路径会把 `GameObject.Dying` 恢复为 `false`。因此只要最终 `Destroy` 被安全取消，缓存对象不会永远保持“正在死亡”的重入状态。

## 三、Graveyard 能做什么，不能做什么

NPC 完成 `Destroy` 后通常会进入区域的 `Graveyard`：

```text
XRL.World.Graveyard.Objects : RingDeque<GameObject>
MaxCount                    : 256
```

`Graveyard.Add` 会给对象设置 `FLAG_GRAVEYARD`。达到 256 个对象时，最旧对象会出队并进入对象池。

### 可以利用的部分

`RingDeque<T>` 有公开的 `Remove(T)`。只要原对象仍在当前区域或尚未释放的缓存区域墓地中，就可以：

1. 从对应 Graveyard 队列移除原对象；
2. 清除 `FLAG_GRAVEYARD`；
3. 恢复生命、肢体和可移除的死亡效果；
4. 重置必要的 `GameUnique` 死亡状态；
5. 用原版 `Cell.AddObject` 放回地图。

这仍然能保留原 ID 和绝大部分对象状态，适合作为旧死亡的即时抢救。

### 不能依赖的部分

区域 `Graveyard` 不在 `Zone.Save` 中序列化。区域卸载、缓存释放、保存后重载，或墓地超过 256 个对象后，原对象会被对象池回收。

所以 Graveyard 只能是一个标为黄色的“本次内存会话抢救”来源，不能作为 NPC Rescue 的长期基础。

## 四、尸体只是一张有限的取证卡

`Corpse.ProcessCorpseDrop` 创建的是另一个物体，不是死亡 NPC 本身。尸体能保存的主要线索包括：

```text
CreatureName
SourceID
SourceBlueprint
KillerID / KillerBlueprint
DeathReason
部分 genotype / phase / temporary 信息
```

它不会保存完整 NPC 的：

- Parts、Effects 和动态属性；
- 传奇生成历史与完整称号；
- 突变、技能和个体派系关系；
- 对话运行时状态与任务对象引用；
- 原装备、商人库存和义体状态。

另外，尸体并不总会出现；尸体概率、肢体结构、焚烧和蒸发都可能让这条证据消失。

因此尸体恢复应被定义为：

- 有 `SourceID` 时，可以在确认旧对象不存在后复用旧 ID，尽量恢复按 ID 保存的任务引用；
- 用 `SourceBlueprint` 创建新对象；
- 固定 NPC 通常可从自己的蓝图恢复名字和对话；
- 程序生成 NPC 最多恢复尸体记录的名字，其他个体状态明确标为丢失；
- 不删除尸体，不尝试从尸体复制装备，也不承诺精确复原。

## 五、“Unique NPC”不等于代码里的 `GameUnique`

Wiki 将 Argyve 定义为 Joppa 的 unique NPC 和任务发布者。[Argyve - Official Caves of Qud Wiki](https://wiki.cavesofqud.com/wiki/Argyve)

但当前原版蓝图中的 `Argyve` **没有** `GameUnique` 部件。许多玩家理解上的固定唯一 NPC 都是依靠区域生成逻辑只放置一次，而不是靠统一的全局唯一状态追踪。

这意味着：

- 不能枚举 `GameUnique` 就假装覆盖所有重要 NPC；
- 不能根据“没有 GameUnique Dead 标记”判断 NPC 仍然活着；
- Argyve、Tam、Mehmet 等常见 NPC 仍需要原对象缓存、尸体或人工蓝图重建。

### `GameUnique` 存在时应怎样处理

`GameUnique.SetDead` 会：

- 在其 `State` 字符串状态中加入 `Dead`；
- 被玩家杀死时加入 `KilledByPlayer`；
- 可选地设置 `DeathState` 布尔状态；
- 把 `Triggered` 设为 `true`。

Wish 上下文生成另一个唯一对象时，原版会询问玩家是否确定；确认后更新唯一对象 ID，并移除 `DeathState`。

恢复精确原对象时应采用相同语义：

1. 只在当前 State 仍指向该对象并包含 `Dead` 时，将 State 恢复为原对象 ID；
2. 移除对应 `DeathState`；
3. 把 `Triggered` 恢复为 `false`，否则 NPC 第二次死亡不会再次写入死亡状态；
4. 如果 State 已经指向另一个对象或剧情分支，只显示冲突，不自动覆盖。

## 六、最可靠的核心：原版持久对象缓存

`ZoneManager.CachedObjects` 是：

```text
Dictionary<string, GameObject>
```

逆向 `ZoneManager.Save/Load` 已确认，键和完整 `GameObject` 都会写入并读回存档。原版 `Reconstitution` 在需要保存待恢复对象时，也会先执行：

```text
Physics.TeardownForDestroy(MoveToGraveyard: false, Silent: true)
```

然后把原对象放进 `CachedObjects`，之后再取出、恢复生命并重新 `Cell.AddObject`。

这给 QudTweaker 一条不需要自定义存档类的路线：

```text
Lym_QudTweaker.NPCRescue.<原对象ID> -> 原 GameObject
```

只使用原版会序列化的字典和原版 `GameObject`，不把 QudTweaker 自定义 `IPart`、`Effect` 或 `GameSystem` 写进存档，也不建立外部 JSON 账本。

### 为什么不直接给每个 NPC 添加自定义 Part

给 NPC 动态附加 `NPCRescueAnchor : IPart` 虽然也能接收死亡事件，但该 Part 会跟随 NPC 进入存档，使存档依赖 Mod 类型。QudTweaker 当前明确避免这种做法。

推荐改为一个 Harmony postfix：

```text
BeforeDestroyObjectEvent.Check(...)
```

只有在原版所有 BeforeDestroy 处理都同意继续销毁、返回值仍为 `true` 时，才检查是否需要保存 NPC。这样不会抢在原版 `Reconstitution` 或其他保命部件之前，也不会跳过其他 Mod 的 BeforeDestroy 逻辑。

## 七、自动保存哪些 NPC

不能保存每一个有 proper name 的生物。传奇敌人也有名字，玩家大量击杀后会让 Rescue Vault 和存档无限增长。

建议第一版仅自动保存以下非临时、非复制、带 `Brain` 的 NPC：

| 条件 | 例子 | 原因 |
|---|---|---|
| 当前由玩家带领 | 任意程序生成随从、传奇同伴 | 个体状态最难重建，且玩家通常最在意 |
| 带 `QuestGiver` tag/property | Argyve、Mehmet、随机村庄任务 NPC | 直接关系任务可完成性 |
| 带 `GenericInventoryRestocker` 且有 proper name | Tam、固定或传奇商人 | 死亡会永久失去补货和交易功能 |
| 固定 proper-name 蓝图，同时有 `ConversationScript` 与 `ExcludeFromDynamicEncounters` | 大多数固定剧情 / 城镇 NPC | 排除普通程序生成敌人，覆盖固定对话人物 |

同时排除：

- 玩家对象；
- temporary、replica、temporal fugue 等临时副本；
- 普通无名 NPC；
- 只有传奇名字、但既不是玩家同伴、任务 NPC、商人，也不是固定对话 NPC 的敌人；
- 已被原版保命机制取消死亡的对象；
- 已存在同 ID Rescue Vault 条目的异常重复捕获。

第一版不做“手工给任意活 NPC 加永久保护标记”。这需要额外持久化一份受保护 ID 清单，收益不及复杂度；玩家同伴、任务 NPC、商人与固定剧情 NPC 已覆盖主要需求。

## 八、推荐的第一版交互

入口：

```text
qudtweaker:npc-rescue
```

Wish Menu 可在 Debug binds 打开时增加同名入口。后台安全网单独使用一个默认关闭的选项：

```text
Enable NPC Rescue safety net
```

关闭安全网只停止捕获未来死亡，不能隐藏或删除已经保存的 NPC；恢复入口始终应允许玩家清空 Rescue Vault。

### 主菜单

```text
[green]  Recover preserved NPC       (精确原对象，推荐)
[cyan]   Locate/recall living NPC     (只搜索已加载/缓存区域)
[yellow] Recover recent graveyard NPC (原对象，但已完成 Destroy)
[yellow] Rebuild from a corpse        (复用 SourceID/Blueprint)
[red]    Recreate fixed NPC blueprint (无死亡证据，可能制造重复)
          Open vanilla questdebug
          Help / risk explanation
```

列表至少显示：

- DisplayName；
- Blueprint；
- Object ID 或尸体 SourceID；
- 来源：Vault / living / graveyard / corpse / blueprint；
- 是否有 `GameUnique`；
- 风险颜色和一句直接说明。

## 九、五条恢复路径

### A. Rescue Vault 精确恢复（绿色）

这是主路径：

```text
1. 枚举 CachedObjects 中前缀为 Lym_QudTweaker.NPCRescue. 的条目
2. 玩家选择并确认
3. 再次检查同 ID 活对象、墓地对象和重复缓存
4. 从 CachedObjects 移除该条目，取得原 GameObject
5. RestorePristineHealth(UseHeal: false, SkipEffects: false)
6. StopFighting(false)
7. 规范化 GameUnique State / DeathState / Triggered
8. 找到玩家附近安全空格
9. Cell.AddObject(original)
10. MakeActive(false) 作为明确兜底
```

`Cell.AddObject` 会发送进入格子事件；NPC 的 `Brain` 会在活动区域把自己重新加入 ActionManager。保留原对象，所以程序生成名字、原 ID、Brain、对话和个体属性都仍在。

已掉落装备不自动回到 NPC 身上。NPC 可以保持空手，玩家决定是否归还物品。

### B. 找到或召回仍然活着的 NPC（青色）

先用 `ZoneManager.FindObjects` / `FindObjectByID` 搜索活动区域和内存中的 cached zones：

- 找到时先显示区域名和坐标；
- 默认操作是“显示位置”；
- 玩家再次确认后，才把原对象移动到玩家附近；
- 不生成副本。

这条搜索**看不到已经冻结到磁盘、当前未加载的区域**。因此“当前搜索不到”绝不能自动解释成“已经死亡”。第一版不强制 thaw 全世界区域，因为那会非常慢，还可能触发区域生成、激活事件和其他剧情副作用。

### C. 当前 Graveyard 原对象抢救（黄色）

适用于 NPC 刚死、区域尚未卸载的旧存档或安全网关闭场景。

与 Vault 恢复相比，它已经经历：

- Energy 清零；
- `OnDestroyObjectEvent`；
- 完整 destroy teardown；
- Graveyard flag 与队列管理。

恢复时需要从正确 Graveyard `Remove`、清除 flag、恢复生命并重新入图。它通常可行，但风险高于在 BeforeDestroy 时保存的对象，因此必须黄色标记，并在日志中记录。

### D. 从尸体重建（黄色或红色）

执行顺序必须是：

```text
1. 读取 Corpse.SourceID / SourceBlueprint / CreatureName
2. 先搜索 Rescue Vault、活动/缓存区域和 Graveyard 的同 ID 对象
3. 找到精确对象时转到 A/B/C，不创建新对象
4. 确认 SourceBlueprint 仍存在
5. 快照并暂时移除已经验证可覆盖的 `GameUnique` 死亡状态，再用 `Context="Wish"` 创建新对象，避免原版重复确认与异步 `CheckState` 在事务中途改写状态
6. 有 SourceID 时，在入图前复用旧 ID
7. 固定 NPC 使用蓝图名字；程序生成 NPC尽力恢复 CreatureName + proper-name 标记
8. 若有 GameUnique，按复用后的 ID 立即规范化状态
9. 放到玩家附近
```

风险说明必须写清：

- 新对象的随机属性可能与死者不同；
- 默认装备、任务物品和商人货物会重新生成；
- 尸体不会被消耗；
- 程序生成传奇 NPC 不能精确复原；
- `SourceID` 能帮助 ID 绑定任务，但不能恢复已经改变的任务步骤。

固定 NPC 尸体可标为黄色；程序生成 NPC 尸体应标为红色。

### E. 固定蓝图人工重建（红色）

运行时从 `GameObjectFactory.Factory.BlueprintList` 建立目录，不维护易过期的硬编码名字表。候选蓝图应至少：

```text
HasPart("Brain")
HasProperName()
并且满足 QuestGiver / GenericInventoryRestocker /
固定 ConversationScript + ExcludeFromDynamicEncounters 之一
```

创建前扫描同 Blueprint 和同 GameUnique State 的已加载对象；但由于未加载区域不可见，仍然必须显示：

```text
[UNSAFE] 搜索不到不代表 NPC 已死亡；继续可能制造第二个同名 NPC。
```

使用 `Context="Wish"` 创建，但在工厂调用前由 QudTweaker 自己完成两次红色确认、重复扫描和 `GameUnique` 冲突验证。若旧状态明确标记 `Dead`，创建事务会先快照并暂时移除该状态，创建后立即绑定新 ID；失败则恢复快照。这样保留原版创建上下文，又避免原版延迟 `CheckState` 在用户已取消或恢复失败后留下半写状态。此路径本质上是有目录、预览、冲突保护和风险提示的原版 Wish，只用于没有尸体和快照的最后兜底。

## 十、任务、敌意、成就与物品的边界

| 状态 | NPC Rescue 第一版处理 |
|---|---|
| NPC 对象身份与 ID | Vault / Graveyard 精确保留；尸体有 SourceID 时尽力复用 |
| 生命、缺肢和死亡类效果 | `RestorePristineHealth` 恢复 |
| 死亡时掉出的装备和库存 | 留在原地点，不自动拿走、不自动装备 |
| 新蓝图的默认库存 | 会重新生成，红/黄警告说明可能复制 |
| `GameUnique` 自身死亡标记 | 无冲突时恢复，冲突时拒绝自动覆盖 |
| Quest step / quest completion | 不自动回滚；需要时打开 `questdebug` |
| 死亡成就、击杀 XP、journal | 不回滚 |
| 派系声望与玩家犯罪记录 | 不回滚 |
| NPC 对玩家的个人敌意 | 不自动抹除；可在未来做独立的 Calm/Amnesty 工具 |
| Water Ritual / 已学秘密 | 原对象能保留对象侧状态；全局已发生结果不回滚 |
| 原出生地点 | 不强制返回；第一版放到玩家附近 |

`questdebug` 必须是单独、明确的第二步。社区中缺失任务 NPC 与软锁问题经常通过 Wish 或 `questdebug` 处理，但两者解决的不是同一层状态。[Quest Giver died/disappeared](https://www.reddit.com/r/cavesofqud/comments/ecy6ix)、[Can someone tell me how wishes work?](https://www.reddit.com/r/cavesofqud/comments/17zw0yd/can_someone_tell_me_how_wishes_work/)

## 十一、捕获补丁的事务边界

推荐补丁逻辑：

```text
Harmony postfix: BeforeDestroyObjectEvent.Check

if original result == true
and feature enabled
and Object.Dying
and EligibleImportantNPC(Object)
and no rescue key collision:
    remember original Cell
    Physics.TeardownForDestroy(false, true)
    CachedObjects.Add(rescueKey, Object)
    result = false
```

需要有以下失败保护：

- 任何前置检查异常：fail open，让原版继续销毁；
- key 已被不同对象占用：不覆盖，记录错误并让原版继续；
- teardown 后写入缓存失败：尽力把对象放回原 Cell，再让原版继续 Destroy；
- 缓存成功后才把 `__result` 改为 `false`；
- 原版或其他 Mod 已把 `Check` 结果改为 `false`：完全不介入；
- 捕获过程中不弹窗，避免死亡事件和 AI 回合中重入 UI。

恢复操作由玩家在安全的 Wish/Menu 调用中主动触发，所有确认和冲突处理都放在那里。

## 十二、保存、关闭功能与卸载 Mod

Rescue Vault 会有意把死亡 NPC 原对象保存在原版 `CachedObjects` 中，因此会增加少量存档体积。严格候选过滤可以防止它变成所有传奇敌人的尸体仓库。

行为应定义为：

- 关闭 safety net：停止捕获新死亡；已有 Vault 条目不删除；
- `npc-rescue`：即使 safety net 已关闭，仍能恢复已有条目；
- 恢复成功：立即从 Vault 删除该条目；
- 取消菜单或恢复失败：条目保持不变；
- 重复运行：不会复制，已恢复对象不再位于 Vault；
- 准备卸载 Mod：先运行菜单并恢复所有想保留的 NPC，再关闭选项、保存并退出。

如果带着 Vault 条目直接卸载 Mod，原版仍能读取这些原版 GameObject 和字典项，但没有 QudTweaker 菜单把它们取出，NPC 会继续处于不可见缓存中。因此 README 必须给出卸载前清理说明，不能声称“带着未清空 Vault 卸载完全无残留”。

## 十三、建议代码结构

```text
Scripts/NPCRescue/
  NPCRescueCapturePatch.cs
  NPCRescueEligibility.cs
  NPCRescueVault.cs
  NPCRescueScanner.cs
  NPCRescueRestorer.cs
  NPCRescueCommands.cs
  NPCRescueModels.cs
```

职责：

- `NPCRescueCapturePatch`：唯一的死亡热路径补丁，只负责 fail-open 捕获；
- `NPCRescueEligibility`：集中维护自动候选规则，便于版本更新审计；
- `NPCRescueVault`：前缀键、枚举、取出和冲突检查；
- `NPCRescueScanner`：活对象、Graveyard、尸体和固定蓝图目录；
- `NPCRescueRestorer`：健康、GameUnique、ID、名字和地图放置；
- `NPCRescueCommands`：菜单、颜色、确认、结果与 `questdebug` 入口；
- `NPCRescueModels`：只用于本次菜单的普通 C# DTO，不附加到 GameObject、不序列化。

不需要：

- 自定义 `IPart`；
- 自定义 `Effect`；
- 自定义 `GameSystem` 存档实例；
- 外部 JSON / GameID registry；
- 扫描或强制解冻全世界区域；
- 硬编码全部 NPC 名字。

## 十四、第一版实机测试矩阵

### 精确捕获

- Argyve 被其他 NPC 杀死；
- Tam 被杀死；
- Mehmet / 随机村庄任务 NPC 被杀死；
- 具名 `GenericInventoryRestocker` 被杀死；
- 玩家当前随从被杀死；
- 普通无名农夫、普通怪物和非相关传奇敌人不进入 Vault；
- temporal fugue / replica / temporary 不进入 Vault；
- Klanq 等原版 Reconstitution 对象仍走原版路径，不被二次捕获；
- life loop 成功阻止死亡时不产生 Vault 条目。

### 存档往返

- 捕获后保存、退出、重载，Vault 条目仍在；
- 重载后恢复，Object ID 不变；
- 恢复后再次保存重载，NPC 正常存在和行动；
- 恢复后的 NPC 第二次死亡能再次被捕获；
- `GameUnique.Triggered` 已复位，第二次死亡重新写入 Dead。

### 掉落与库存

- NPC 死亡装备和库存只在死亡现场出现一次；
- Vault 恢复后 NPC 不凭空重新获得已掉落装备；
- 商人恢复后 restocker 仍能在未来补货；
- 尸体重建路径明确展示默认库存可能重复的警告。

### 旧死亡兜底

- 同区域刚死 NPC 可从 Graveyard 抢救；
- 保存重载后 Graveyard 来源消失，不显示无效对象；
- 固定 NPC 尸体能按 SourceID / SourceBlueprint 重建；
- 程序生成传奇尸体显示红色不完整恢复提示；
- 尸体 SourceID 对应活对象或 Vault 对象时拒绝创建副本；
- 无尸体人工蓝图重建必须经过红色二次确认。

### 任务与冲突

- 未失败的 Argyve 对话/任务可继续；
- 已因死亡改变的任务不会被静默回滚；
- 菜单可明确打开原版 `questdebug`；
- GameUnique State 已指向另一个对象时拒绝自动覆盖；
- NPC 仍在已加载区域时只提供 Locate/Recall，不显示重建为推荐操作。

### 兼容与故障

- safety net 关闭时原版死亡完全不变；
- 捕获补丁异常时 fail open，并只记录一次警告；
- 其他 Mod 取消 `BeforeDestroy` 时 QudTweaker 不介入；
- Vault key 冲突不覆盖对象；
- 没有安全相邻格时不从 Vault 取出对象；
- 恢复中途异常时尽量把对象重新放回 Vault，避免既不在地图也不在缓存。

## 十五、玩家需求与原版已有保护

社区中反复出现三类需求：任务 NPC 死亡或失踪、珍视的程序生成同伴死亡、固定 NPC 被战斗或时空异常带走。玩家通常只能使用 Wish、`rebuild` 或 `questdebug`，而这些工具没有统一的重复检查和风险预览。[How to spawning a companion NPC?](https://steamcommunity.com/app/333640/discussions/0/3140616601486339958/)、[So... Do unique NPCs respawn?](https://www.reddit.com/r/cavesofqud/comments/lckmpx)、[Main quest softlock](https://www.reddit.com/r/cavesofqud/comments/13hkplr)

原版确实为少数关键人物提供 life loop 或 Reconstitution 一类保护，但并非所有任务、商人和城镇 NPC 都有。社区讨论中也会建议最终用 Wish 找回未受保护的人物。[Ways to protect important NPCs?](https://www.reddit.com/r/cavesofqud/comments/1edc0w6)

QudTweaker 不需要给每个 NPC 复制一件 life loop，也不应改写所有蓝图。只在真正死亡时保存符合条件的原对象，范围更窄，也更能处理程序生成同伴。

## 最终建议

第一版按以下顺序实现：

1. **Rescue Vault 与 BeforeDestroy 安全网**；
2. **Vault 精确恢复菜单与 GameUnique 规范化**；
3. **活对象 Locate/Recall 与严格重复检查**；
4. **当前 Graveyard 抢救**；
5. **尸体重建**；
6. **固定蓝图红色兜底**；
7. **原版 questdebug 入口与 README 卸载说明**。

真正值得保证的工程边界是：

- 能保留原对象时绝不生成副本；
- 搜索不到不等于已经死亡；
- 装备不自动复制或回收；
- 任务状态不猜、不静默回滚；
- 不把 QudTweaker 自定义类型写进存档；
- 风险越高，界面颜色和确认越明确。

这会比“输入 NPC 名字然后 Wish”多一些代码，但核心仍然很小：一个 fail-open 捕获点、一个原版对象缓存、一个按证据分层的恢复菜单。它能同时覆盖 Argyve/Tam 这类固定 NPC、随机村庄任务 NPC、传奇商人和玩家珍视的程序生成随从。
