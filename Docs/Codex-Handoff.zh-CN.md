# QudTweaker Codex 交接

> 更新时间：2026-07-16  
> 当前版本：`0.8.0`
> 当前阶段：新增行为完成静态实现，等待真实游戏验证与 Workshop 发布包准备

## 工作边界

- 全程使用中文与用户沟通。
- 使用 `apply_patch` 修改文件并保留无关改动。
- 未经明确授权，不创建 Workshop ID、不上传、不改变可见性。
- 不自行启动游戏；先确认用户是否正在运行。
- 不删除玩家原版物品、义体或非 QudTweaker manager 管理的身体部位。

## 用户已经确认的产品决策

1. 完整固定豪华清单只给拥有 `GenericInventoryRestocker` 且满足 `DromadTrader || HasProperName || Hero > 0` 的商人。
2. 普通无名 Ichor merchant 继续得到五种稀有液体各 5，但不再得到完整豪华大包。
3. Debug bindings 默认关闭；冲突的 `Ctrl+R` 已删除，其余调试快捷键可由用户显式开启。
4. Appearance 编辑器已经实现，旧 `Appearance-Roadmap.zh-CN.md` 已按用户要求删除。
5. 用户已经实测突变候选重抽，结果正常。
6. 用户要求保护 Argyve 与 Joppa 的 Mechanimist convert watervine farmer，避免任务 NPC 被杀。
7. 用户要求降低身体数量时删除 QudTweaker 添加的 surplus parts，并把装备和义体放回背包。

## 本轮已经完成

- manifest 升至 `0.8.0`，公开作者改为 `lym666`，Codex 只列在 README credits。
- 商人完整固定包增加资格过滤；Ichor XML 液体包保持独立。
- `FactionDeed` 固定数量从与文档不符的 10 修正为 1，使总数重新符合 115 种、124 件。
- Debug XML 默认 `No`，C# fallback 为 `false`，移除 `CmdShowReachability` 的 `Ctrl+R`。
- 新增 Joppa 和平选项，准确钳制 `Argyve <-> JoppaFarmerConvert` 的负面 feeling，不改全局派系。
- Property Crime 在关闭时清空旧玩家对象引用。
- Hybrid 一次性奖励改为原版玩家整数属性标记；旧外部 JSON 只读迁移，不再承担事务写入。
- 身体同步支持向下回收：原版 `Unimplant(true)`、`UnequipPartAndChildren`、`ReceiveObject`、`Body.RemovePart`；只处理准确 manager 标记。
- `Body.UpdateBodyParts` Postfix 先排除非原始玩家身体，再读取功能选项。
- README 与研究文档已按当前行为重写。
- IL 检查工具移除旧的本机 Cecil 绝对路径，改用 `QudManagedDir`。
- 新增 `Tools/StaticCompile/QudTweaker.Static.csproj`。

## 当前静态验证

使用本机游戏：

```text
C:\SteamLibrary\steamapps\common\Caves of Qud
```

以下命令已成功，0 errors：

```powershell
dotnet build Tools\StaticCompile\QudTweaker.Static.csproj `
  -p:QudManagedDir="C:\SteamLibrary\steamapps\common\Caves of Qud\CoQ_Data\Managed"
```

编译工程必须使用 `.NET Framework 4.8`，否则 Harmony 的 `System.Reflection.Emit.Label` 会与 netstandard 引用冲突。

另已验证：18 个 XML、2 个公开 JSON、45 个 Option ID、18 个 manifest 条件目录，以及固定清单 115 种 / 124 件计数。

## 仍需真实游戏验证

### 商人

- 普通 Dromad、Argyve / Tam、其他具名商人、程序生成 Hero 商人得到大包；
- 普通无名专营商不得到大包；
- 普通 Ichor 只得到液体包；
- 首次 Stock 和 Restock 每轮只追加一次。

### Joppa

- 新存档与已访问 Joppa 的旧存档；
- Argyve 和 `JoppaFarmerConvert` 停止互相攻击；
- `O Glorious Shekhinah!` 对话和任务仍正常；
- 其他派系关系不变。

### 身体回收

- 每种 managed 结构 `0 -> 最大 -> 降值 -> 0`；
- 普通装备、双手 / 多槽装备、义体、跨槽义体；
- dismembered managed part；
- 所有物品回背包且不复制；
- save / reload、关闭、物理移除、无 Mod 保存、重装往返。

### Appearance

- Apply、取消、搜索、分页、换色和 Restore；
- Phased / body swap / unsafe baseline 拒绝；
- 物理移除与重装往返。

## 发布阻断项

1. 最新源码还没有真实游戏编译和 Harmony 应用日志。
2. 还缺 512×512 `preview.png` 和 manifest `PreviewImage`。
3. Steam uploader 会上传整个 Mod 文件夹；已提供 `Tools/BuildWorkshopPackage.ps1`，但必须在 preview 完成后实际建立 allowlist 发布目录并确认排除了 `Tools/`、`Docs/`、`.git/`、bin / obj 和本机路径。
4. `workshop.json` 必须由游戏为 QudTweaker 创建，不能复制其他 Mod ID。
5. 第一版仍建议 Private Beta。

## 重要行为边界

- “卸载后可读”不等于自动回滚。XP、声望、Owner 清除、原版物品、突变、外观和未预先清理的 BodyPart 会保留。
- 身体回收只在 gameplay master 与身体功能保持开启、数量实际降低时执行；直接关闭或移除不会执行代码。
- `qudtweaker:audit` 只覆盖玩家、当前区域和部分嵌套库存，不是全世界审计。
- 极端库存倍率、rare-pool、高速补货和固定大包叠加可能造成 UI 延迟和存档膨胀。
- Tools 只用于开发，不能进入 Workshop 包。

## 接手顺序

1. 查看当前 diff，并重新运行静态编译、XML / JSON 与 Option ID 验证。
2. 经用户确认后启动游戏，完成上述最小矩阵并查看最新日志。
3. 修正任何真实加载问题。
4. 准备 preview 与 allowlist 发布目录。
5. 获得明确授权后才创建 / 上传 Workshop。
