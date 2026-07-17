# 原版物品 Modification 代码适用范围

分析目标：Caves of Qud `Assembly-CSharp 2.0.211.50` 与本体 `StreamingAssets/Base/Mods.xml`。

本体共注册 59 个 modification：51 个 `TinkerAllowed`，8 个明确禁止工匠安装。本表同时比较 XML 候选表与每个 `Mod*` 类的 `ModificationApplicable(GameObject)` / `ApplyModification(GameObject)` 实现。

## 如何阅读

| QudTweaker 显示 | 含义 |
|---|---|
| 无标记 | 原版 `Tables` 与 modification 自己的代码检查都允许 |
| 黄色 `[cross-type]` | 原版 `Tables` 不包含该物品，但 modification 自己的代码检查允许 |
| 红色 `[UNSAFE]` | modification 自己的代码检查拒绝，只有危险开关开启后才列出并要求二次确认 |
| 不显示 | 未理解、已有同名 modification、达到数量上限、`CanBeModdedEvent` 拒绝、配方未学会、`TinkerAllowed=false`，或不是本体 `Mod*` 类型 |

这里的“任意”仍然要求物品有可用的原版 `ModKey`，并通过上表最后一行之外的硬条件。黄色表示原版 modification 自己愿意接受，并不保证效果对所有古怪物品都同样有意义；红色可能无效、改变意外字段或直接报错。

## 关键结论：flexiweaved

| 数据层 | 实际内容 |
|---|---|
| 原版 XML `Tables` | `BodyMods,CloakMods,ExoskeletonMods`，因此原版列表不会给普通头盔显示 |
| 代码检查 | 必须有 `Armor`；计算当前 DV，若已有 `ModVisored` 先减 1；结果必须 `>= 0` |
| 应有表现 | 满足上述 DV 条件的头盔应显示黄色 `[cross-type]` |
| 应用代码 | 直接读取 `Armor` 并增加 DV；非 `Armor` 目标会空引用，应为红色高风险 |

本次实际缺失不是 flexiweaved 的限制，而是 Harmony 加载错误：原方法第四个参数名为 `Key`，补丁曾错误声明成 `ModKey`，导致新的 item-modification 补丁整体未成功加载。

## 通用、供能与现实稳定 modification

| Modification | 原版 `Tables` | `ModificationApplicable` 代码通过范围 | 跨表效果与红色风险 |
|---|---|---|---|
| lacquered | `CommonMods` | 金属；或没有 `Springy`；或 `Springy.Factor <= 0.5`；或 `Armor.AV >= 2` | 应用只移除锈蚀/液体覆盖/污渍。被代码拒绝的低 AV、高弹性非金属物品强装通常不至于空引用，但违反原版材质规则 |
| sturdy | `CommonMods` | 恒为 true | 任意可改物品都能跨表；应用会移除 `BreakableInMelee`，之后由 mod 部件阻止破损 |
| slender | `CommonMods` | 恒为 true | 任意可改物品；通用减重逻辑 |
| willowy | `CommonMods` | 恒为 true | 任意可改物品；更强的通用减重逻辑 |
| fitted with suspensors | `CommonMods` | `GetWeight() > 0` | 任意正重量物品；会添加 `Suspensor`、`BootSequence`、`EnergyCellSocket`。红色强装到零重物品意义不明 |
| electromagnetically-shielded | `CommonMods` | 可被磁力操纵，或包含至少一个 EMP-sensitive `IActivePart` | 适用于磁性物品和有源电子装备；无磁性也无 EMP-sensitive 部件时红色强装通常没有可强化目标 |
| jacked | `CommonMods` | 尚无 `IntegratedPowerSystems`、装备时会耗电，并占用至少一个 contact 身体槽 | 可跨到满足条件的动力头盔、护甲、盾牌或武器；无供能负载/非接触槽强装可能无效，异常槽名还可能触发 anatomy 查询问题 |
| overloaded | `CommonMods` | `IsOverloadableEvent.Check(item)` 为 true | 所有响应原版 overload 事件的装置；不响应者红色强装可能没有效果 |
| phase-harmonic | `CommonMods,GrenadeMods` | 本体标签/`PhaseHarmonicEligible` 查询允许 | 会添加 `EnergyCellSocket`；查询不允许的物品强装可能只留下供能结构而没有正确相位行为 |
| nulling | 几乎所有武器、护甲和盾牌表 | 有 `Armor`、`Shield`、`MeleeWeapon`、`MissileWeapon` 或 `ThrownWeapon` | 可跨到任何满足这些部件之一的装备；强装到非装备会添加供能与 `RealityStabilization`，但装备/投射语义不可靠 |

## 枪械与远程 modification

| Modification | 原版 `Tables` | `ModificationApplicable` 代码通过范围 | 跨表效果与红色风险 |
|---|---|---|---|
| drum-loaded | `MagazineMods` | 有 `MagazineAmmoLoader` | 任何带弹匣装填器的物品；应用对缺少 `MissileWeapon` 有空值保护，仍会增加弹匣容量 |
| scoped | `FirearmMods` | 有 `MissileWeapon` | 所有远程武器都可黄色跨表，不限传统 firearm；非远程物品红色强装会在 `MissileWeapon` 空引用 |
| liquid-cooled | `FirearmMods` | 有 `MissileWeapon`，`ShotsPerAction > 1`，且等于 `AmmoPerAction` | 所有满足条件的连发远程武器；单发/特殊弹耗红色强装可能重写射击数，非远程目标会空引用 |
| fitted with a beamsplitter | `BeamWeaponMods` | 有 `MissileWeapon` | 代码没有检查 beam/energy，因此普通枪械也会黄色；应用直接增加 shots，非远程物品会空引用 |
| nanon | `BeamWeaponMods` | 有 `MissileWeapon`，有 `EnergyAmmoLoader`，且 `ChargeUse > 0` | 所有耗电远程武器；缺少 energy loader 的红色强装会在应用时空引用 |

## 近战、投掷与通用攻击 modification

| Modification | 原版 `Tables` | `ModificationApplicable` 代码通过范围 | 跨表效果与红色风险 |
|---|---|---|---|
| sharp | `BladeMods,ThrownWeaponMods` | `MeleeWeapon.Skill` 为 LongBlades/ShortBlades/Axe，或 `ThrownWeapon.Attributes` 含这些值 | 所有满足技能/属性的近战或投掷物；应用对两种部件都有空值保护，其他装备强装通常没有 penetration 增益 |
| masterwork | `WeaponMods,MissileWeaponMods,ThrownWeaponMods` | 有 `MeleeWeapon` 或 `MissileWeapon`，且不是 `GeomagneticDisc` | 可跨到所有普通近战/远程武器；纯投掷物若没有前两种部件会被拒绝，非武器强装通常不会触发暴击逻辑 |
| displacer | `WeaponMods,MissileWeaponMods,ThrownWeaponMods` | 恒为 true | 任意可改物品会被黄色接受并获得电池槽；位移效果依赖攻击事件，装到护甲等物品很可能只增加复杂度/供能结构 |
| morphogenetic | `WeaponMods,MissileWeaponMods,ThrownWeaponMods` | 有 `MeleeWeapon`、`MissileWeapon` 或 `ThrownWeapon` | 所有攻击物品；非武器红色强装会获得电池槽但通常没有有效攻击触发 |
| serrated | `LongBladeMods,AxeMods` | `MeleeWeapon.Skill` 为 LongBlades 或 Axe | 长剑和斧；其他武器/装备强装不会空引用于应用阶段，但肢解触发语义可能无效 |
| electrified | `WeaponMods` | 恒为 true | 任意可改物品会被黄色接受并获得电池槽；伤害效果依赖攻击路径，非武器可能无效果 |
| freezing | `WeaponMods` | 没有 `ModRelicFreezing` | 除已有遗物冻结部件外的任意可改物品；同样依赖攻击/命中语义并添加电池槽 |
| flaming | `WeaponMods` | 恒为 true | 任意可改物品会被黄色接受并获得电池槽；非武器通常没有有效燃烧攻击 |
| counterweighted | `WeaponMods` | 有 `MeleeWeapon` | 所有近战武器；非近战红色强装会在读取 `MeleeWeapon.HitBonus` 时空引用 |

## 护甲、穿戴槽与声望 modification

| Modification | 原版 `Tables` | `ModificationApplicable` 代码通过范围 | 跨表效果与红色风险 |
|---|---|---|---|
| reinforced | `BodyMods,ExoskeletonMods,WingsMods` | `Armor` 穿在 Body 或 Back；也接受原版 generic/magnetized 对应槽 | 正常黄色范围仍是身体/背部。其他部位的 `Armor` 红色强装会直接 `AV + 1`，通常技术上可用；非 `Armor` 会空引用 |
| flexiweaved | `BodyMods,CloakMods,ExoskeletonMods` | 任何 `Armor`，且有效 DV（已有 visored 时先减 1）`>= 0` | 满足条件的头盔、面具、手套、靴、披风等都应黄色；非 `Armor` 红色强装会空引用 |
| recycling | `BodyMods,ExoskeletonMods` | Body/Back `Armor`，且尚无 `LiquidProducer` | 原版只接受身体/背部；强装到其他装备会添加 8-dram 容器与废水生产部件，可能工作但穿戴/储液语义未受原版保证；已有 producer 会冲突 |
| visored | `HelmetMods,ExoskeletonMods` | Head 或 Back `Armor` | 头部和背部护甲；其他 `Armor` 红色强装通常仍会 `DV + 1`，非 `Armor` 会空引用 |
| padded | `HelmetMods` | Head `Armor` | 所有头部护甲，而不只 HelmetMods；其他槽红色强装的防眩晕/缓冲触发没有原版保证 |
| lanterned | `HelmetMods,ExoskeletonMods` | 没有 `LightSource` | 任意尚未发光的可改物品都会黄色，并安全添加 `LightSource`；已有光源时红色强装可能产生重复/冲突 |
| fitted with filters | `HelmetMods,MaskMods` | 没有 `GasMask` | 任意尚无 GasMask 的可改物品都会黄色；装在手持物等目标上能否给持有者过滤取决于装备事件语义 |
| two-faced | `HelmetMods` | Head `Armor` | 所有头盔类 Armor；其他槽红色强装可能错误增加/管理 Face 身体槽，风险高 |
| of terrifying visage | `HeadwearMods` | Head 或 Face `Armor`，要求完整槽匹配 | 头盔与面具；应用会把 `UsesSlots` 扩为 `Head,Face` 并加入 Headwear/Mask mod 表。强装到其他物品会重写装备槽，风险高 |
| of serene visage | `HeadwearMods` | Head 或 Face `Armor`，要求完整槽匹配 | 头盔与面具；除重写 `Head,Face` 外还直接修改 `Armor.Willpower`。非 `Armor` 红色强装会空引用 |
| co-processor | `HeadwearMods` | 明确的 Head `Armor`，不接受 generic `*` | 所有正常头盔；其他目标红色强装会添加电池槽/启动序列，但冷却效果和穿戴关系可能无效 |
| spiked | `ShieldMods,GauntletMods` | 有 `Shield`；或 Hands `Armor` 且尚无 `BleedingOnHit` | 所有盾牌和手部护甲；其他装备红色强装会添加流血命中部件，但可能没有合适的攻击事件 |
| refractive | 多数 Armor/Shield 表 | 有 `Armor` 或 `Shield`，且尚无 `RefractLight` | 任何护甲/盾牌均可黄色跨表，包括遗漏的头盔、面具等；非护甲/盾牌红色强装通常没有正确折射触发 |
| six-fingered | `GloveMods,GauntletMods` | 恒为 true | 代码明确支持任意可改装备：Armor 直接加 `Armor.Agility`，非 Armor 改用 `EquipStatBoost Agility:1`；因此头盔、护甲甚至武器都可黄色 |
| gesticulating | `GloveMods,GauntletMods,ExoskeletonMods` | 有 `Armor`，且当前不是 Floating Nearby | 任意非浮游 Armor 可黄色；会增加 Strength，并把 `Floating Nearby` 加入 `UsesSlots`。红色强装到非 Armor 会改写装备槽并使用通用 stat boost，组合很怪异 |
| feathered | 多数 Armor/Shield/Wings 表 | 恒为 true | 任意可改装备都可黄色；应用通过 `AddsRep` 增加鸟类声望 |
| scaled | 多数 Armor/Shield/Wings 表 | 恒为 true | 任意可改装备都可黄色；应用通过 `AddsRep` 增加无壳爬行动物声望 |
| wooly | 多数 Armor 表 | 任何 `Armor` | 所有护甲均可黄色；Body Armor 加 10 heat/cold，其他 Armor 加 5。非 Armor 红色强装会空引用 |
| spring-loaded | `BootMods,ExoskeletonMods` | Feet 或 Back `Armor` | 靴子和背部/exoskeleton；其他槽红色强装会添加移动消耗部件，但是否对装备者生效未受原版保证 |
| fitted with cleats | `BootMods,ExoskeletonMods` | Feet/Back `Armor`；现有 `SaveModifier` 必须不存在或正好针对 `Move,Knockdown,Restraint` | 靴/背部护甲；其他位置或冲突 SaveModifier 的红色强装可能叠加/覆盖异常 |
| polarized | `EyewearMods` | Head 或 Face `Armor` | 代码范围比 XML 宽：普通头盔和面具也应黄色；其他物品红色强装会添加 `FlareCompensation`，穿戴触发不保证 |
| nav | `EyewearMods,ExoskeletonMods` | 恒为 true | 任意可改装备都可黄色；会添加/增强 `NavigationBonus`、启动序列与电池槽，属于代码明确可构造的广范围组合 |

## 能量电池、投掷与手榴弹 modification

| Modification | 原版 `Tables` | `ModificationApplicable` 代码通过范围 | 跨表效果与红色风险 |
|---|---|---|---|
| high-capacity | `EnergyCellMods,ChargeStorageMods` | 有 `EnergyCell` | 所有带 EnergyCell 部件的对象；没有该部件时红色强装会在读取容量时空引用 |
| metered | `EnergyCellMods` | 有 `EnergyCell` | 所有带 EnergyCell 部件的对象；没有该部件时红色强装会空引用 |
| radio-powered | `EnergyCellMods` | 有 `EnergyCell` | 正常黄色范围是已有电池部件的对象；红色强装到帽子等物品时，应用会主动添加 `BroadcastPowerReceiver`、`IntegralRecharger` 和 `EnergyCell`，通常不会立刻空引用，但会制造非常异常的“带电池帽子” |
| airfoil | `GrenadeMods,ThrownWeaponMods` | 有 `ThrownWeapon` | 所有可投掷物；非投掷物红色强装只会写入 airfoil 整数属性，通常没有投掷效果 |
| phase-conjugate | `GrenadeMods` | 有 `Grenade` tag/property，且没有 `PhaseGrenade`、没有 `ModPhaseHarmonic` | 符合条件的所有手榴弹；其他物品或冲突相位部件红色强装的事件语义不可靠 |

## 原版明确禁止工匠安装的 8 个 modification

QudTweaker 当前仍尊重 `TinkerAllowed=false`，不会把下列项目放进工匠安装列表。它们可能由随机生成、历史、特殊机制或物品蓝图产生。

| Part | 显示名 | 原版表 |
|---|---|---|
| `ModJewelEncrusted` | jewel-encrusted | `CommonMods,JeweledMods` |
| `ModGigantic` | gigantic | `CommonMods,PotteryMods,ShevaPotteryMods,EnergyCellMods,GrenadeMods,NuggetMods,GemstoneMods,TonicMods` |
| `ModDisguise` | disguise | `BodyMods,CloakMods,ExoskeletonMods` |
| `ModSnailEncrusted` | snail-encrusted | 多数护甲表 |
| `ModIlluminated` | illuminated | `BookMods` |
| `ModExtradimensional` | extradimensional | `CommonMods,PotteryMods,ShevaPotteryMods` |
| `ModEngraved` | engraved | `CommonMods,PotteryMods` |
| `ModPainted` | painted | `CommonMods,PotteryMods` |

## 实机验证优先级

1. 学会 flexiweaved 配方，开启黄色跨类型选项，确认符合 DV 条件的头盔显示黄色目标。
2. 测试 polarized、six-fingered、lanterned、nav 等“XML 窄、代码宽”的黄色组合。
3. 在存档副本中测试 reinforced 装头盔、radio-powered 装帽子等红色组合，并确认取消弹窗不消耗 bits/材料。
4. 完全重启后检查 `Player.log` 不再出现 `Parameter "ModKey" not found` 或其他 QudTweaker Harmony 错误。
