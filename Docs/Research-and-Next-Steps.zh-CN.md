# QudTweaker 0.8.0 实现状态与发布前验证

> 更新日期：2026-07-16
> 本文只记录当前实现、已知边界和仍需执行的验证，不再保留已经完成的实施路线历史。

## 当前结论

- 全部玩法模块仍由 gameplay master 和各自选项控制；主要功能默认关闭。
- 当前全部 `Scripts/**/*.cs` 已通过一次针对本机游戏程序集的 .NET Framework 4.8 独立静态编译。
- 18 个 XML、2 个公开 JSON、45 个 Option ID、18 个 manifest 条件目录均已通过解析与引用核对；固定清单计数为 115 种、124 件。
- 用户已确认旧有功能、Merchant rare-pool bonus 和突变候选重抽在游戏内工作正常。
- base-only Appearance 编辑器已经实现并通过静态编译；完整 Apply / Restore / 无 Mod 往返仍建议在存档副本验证。
- `0.8.0` 新增或改变的商人过滤、Joppa 和平修复、身体槽减量回收和 Hybrid 标记迁移尚缺最新真实游戏加载日志。

## 已实现功能总览

### 角色与成长

- XP 和负重倍率；
- 新角色属性 / 资源配置；
- Hybrid：Mutant 使用义体、True Kin 使用突变及等级 MP；
- 老角色一次性 Hybrid 资源补足；
- 普通突变等级上限调整；
- 带 UI 的突变候选重抽。

Hybrid 一次性奖励不再依赖“先给奖励、后写外部 JSON”。新版把一次性标记写在原版玩家对象的整数属性字典中，让标记和资源由同一次游戏保存持久化。旧 `hybrid-grants.json` 只用于按 GameID 迁移已有记录，不再写入。

### 物品、掉落和便利规则

- 物品修饰数量与遗物合法修饰；
- 拆解 bit 回收；
- Property Crime 抑制及永久 Owner 清除；
- Garbage journal / scrap / junk 概率、Scrap tier `+1` 和 `PreferUsefulJournals`；
- 额外怪物普通 / 稀有掉落；
- 敌人附近 recoiler；
- 防未来永久 Stat Sap；
- Esper Hunter 遭遇倍率。

Property Crime 启用时会追溯扫描原始玩家当前背包、装备、义体及同 Owner 的嵌套内容。Owner 清除不可逆；关闭或卸载不会恢复。

### 商人

- XML 商人库存倍率；
- 独立 rare-pool bonus；
- 运行时 Tier table offset；
- 自动补货速度倍率；
- 固定豪华清单和 Ichor 稀有液体包。

完整固定豪华清单的资格规则为：

```text
必须拥有 GenericInventoryRestocker
并且满足 DromadTrader || HasProperName || Hero > 0
```

因此普通 Dromad、固定具名补货商人和程序生成传奇补货商人得到大包；普通无名专营商不再得到。Ichor 液体包仍由独立 XML merge 提供给全部原版 Ichor merchant；普通无名 Ichor 只得到液体包，具名或传奇 Ichor 两组都得到。

固定清单每轮追加一次，包含 115 种、124 件原版对象。`FactionDeed` 为 1 件；`DataDisk` 为 10 件。库存倍率、极端 rare-pool 档、高速补货和固定大包可以叠加，可能增加 UI 延迟、补货时间和存档体积。

### Joppa 和平修复

原版 `Argyve` 同时属于 Joppa 与 Barathrumites；`JoppaFarmerConvert` 属于 `MechaSub`，而 Barathrumites 对 `MechaSub` 的基础态度为负。这可能使 Argyve 杀死提供 `O Glorious Shekhinah!` 任务的 convert。

当前补丁只在以下两个准确 Blueprint 之间把负面最终 feeling 钳制为中立：

```text
Argyve <-> JoppaFarmerConvert
```

它不修改全局 Joppa、Barathrumites、Mechanimists 或 MechaSub 派系数据，也不影响其他对象。

### Base-only Appearance

- `qudtweaker:appearance` 和 Wish Menu 入口；
- 24 个原版 Calling / Caste、9 个 pregen；
- 只有能够从本体 ObjectBlueprint XML 证明来源时才开放的 humanoid catalog；
- 搜索、分页、前景色和细节色；
- Apply 前保存首次外部 baseline；
- 精确恢复首次外观及当前 subtype reset；
- 只把原版 `Render` 字段写入存档。

入口和提交均要求原始玩家身体，并拒绝 Phased、无稳定 GameID、不安全当前 baseline 或 provenance 不明的资源。删除外部 baseline 不会破坏存档，但会失去精确恢复能力。

## Experimental：身体、装备和义体槽

### 支持数量

| 类型 | 额外数量 | 新增义体位 |
|---|---:|---:|
| 完整 `Head -> Face` | 0–1 | +2 |
| 完整 `2 Arm -> 2 Hand + Hands` | 0–1 | +3 |
| 复数 `Feet` | 0–1 | +1 |
| 生物可植入 `Back` | 0–1 | +1 |
| 生物可植入 `Face` | 0–1 | +1 |
| 裸 `Hand` | 0–4 | 0 |
| `Missile Weapon` | 0–4 | 0 |
| `Floating Nearby` | 0–2 | 0 |

### 新的减量回收行为

保持 gameplay master 与身体扩展功能开启时，降低数量会删除超过目标的、带准确 QudTweaker manager 的部位。它不会按类型删除原版、突变或其他 Mod 的部位。

回收顺序使用原版 API：

1. 收集待删除树中的装备和义体；
2. 对跨多个槽的同一义体清理全部引用，并用 `BodyPart.Unimplant(true)` 放回玩家背包；
3. 用 `UnequipPartAndChildren(false, player.Inventory, false)` 递归卸装；
4. 检查物品确实位于背包，必要时再用原版 `ReceiveObject` 接收；
5. 只有待删除树不再持有真实装备或义体时，才调用 `Body.RemovePart`；
6. 最后更新 Body cache、护甲和重新装备请求。

任一步异常时保留尚未安全删除的部位；已经完成的物品转移不会回滚或复制。直接关闭功能或物理卸载不会执行清理。若需要主动清理，应保持功能开启，把全部数量调为 0，回到游戏等待同步并检查背包，然后再关闭或移除 Mod。

## 发布前真实游戏测试矩阵

### 启动与兼容性

- 仅启用 QudTweaker 启动；
- 确认全部 C# 编译、Harmony 应用和 compatibility self-check；
- 检查 `build_log.txt` 与 `Local/QudTweaker/logs/QudTweaker.log`；
- 确认 Debug 默认关闭且没有 `Ctrl+R` 绑定。

### 商人

- 普通 Dromad 得到大包；
- Argyve、Tam 及其他具名补货商人得到大包；
- 程序生成 `Hero` 商人得到大包；
- 普通无名 Tinker / Apothecary / Bookbinder 等不得到大包；
- 普通无名 Ichor 只得到五种液体各 5；
- 如存在具名 / 传奇 Ichor，确认同时得到两组；
- 首次 Stock 与后续 Restock 每轮只追加一次。

### Joppa

- 新游戏和已访问 Joppa 的旧存档各测试一次；
- Argyve 与 `JoppaFarmerConvert` 长时间相邻仍保持非敌对；
- convert 对话和 `O Glorious Shekhinah!` 任务可正常进行；
- 其他 Barathrumite / MechaSub 关系保持原版。

### 身体减量

每种结构分别执行：

1. `0 -> 最大值`，保存并重载；
2. 在新增槽装备普通物品及可用义体；
3. 降低到较小值或 0；
4. 确认只删除 surplus managed parts；
5. 确认装备和义体进入背包且没有复制；
6. 检查主手、护甲、移动、战斗、义体容量和装备 UI；
7. 覆盖双手 / 多槽装备、跨槽义体、已肢解 managed part 和负重超限；
8. 保存、重载、关闭功能、物理移除、无 Mod 保存、重装并确认不重复。

### Appearance

- Mutant、True Kin、pregen 与普通 subtype；
- Apply、取消、搜索、翻页、换色；
- 精确 Restore 与 subtype reset；
- Phased、domination / body swap 和不安全 baseline 拒绝；
- Apply 后保存，物理移除 Mod，再加载与保存；
- 重装时分别保留和删除 Local baseline。

## 已知边界

- 突变重抽已经由用户实测通过，但仍属于大范围替代原版 `BuyRandomMutation` 流程的更新敏感模块。
- `qudtweaker:audit` 只扫描玩家、当前区域及部分嵌套库存，不是全世界存档审计。
- 身体扩展和自动回收仍标记 Experimental、默认关闭。
- QudTweaker 不写自定义 `IPart`、`Effect`、`GameSystem` 或物品类型到存档；原版结果与原版 `BodyPart` 不会因物理卸载自动回滚。
- `GlobalConfig.json` 中 Journal / Scrap / Junk 概率只在 Options 尚未准备时作为 fallback；正常游戏使用 Options 滑块。

## Workshop 发布门禁

- 使用 `Tools/BuildWorkshopPackage.ps1` 的 allowlist 建立干净发布目录，只包含 `manifest.json`、`README.md`、`Config/`、`Profiles/`、`Scripts/`、`XML/`、`preview.png` 和目标目录自己生成的 `workshop.json`；
- `Tools/`、`Docs/`、编译输出、绝对本机路径和旧 Workshop ID 不进入发布包；
- 准备 512×512 `preview.png` 并在 manifest 添加 `PreviewImage`；
- 先发布 Private Beta；
- 未经用户明确授权，不创建 Workshop ID、不上传、不改变可见性。
