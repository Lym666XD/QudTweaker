# 《Caves of Qud》心灵控制与招募技能计算详解

> 调查日期：2026-07-16  
> 本地游戏程序集：`Assembly-CSharp, Version=2.0.211.50`  
> 结论依据：当前本地程序集逆向分析，并与 Caves of Qud Wiki 交叉核对。

本文研究玩家常说的三种“心控/招募”技能：**迷惑（Beguiling）**、**劝诱（Proselytize）**、**斥责机器人（Rebuke Robot）**。另外单列真正会临时接管目标身体的 **支配（Domination）**。

这些机制并不是普通的“成功率 = 某个属性百分比”。前三者使用两套不同的穿透判定；支配则与迷惑共用心灵攻击框架。可选的 Sifrah 小游戏还会替换或改变基础判定，因此阅读公式前应先确认游戏设置。

## 一、符号和共同概念

本文使用以下符号：

| 符号 | 含义 |
|---|---|
| `La` | 使用者等级（actor level） |
| `Lt` | 目标等级（target level） |
| `E` | 使用者的自我修正值，即 `StatMod("Ego")`，不是自我属性的原始数值 |
| `R` | 突变等级（mutation rank） |
| `MA` | 目标最终用于战斗的心灵护甲 |
| `B` | 本次攻击的加值（attack modifier） |
| `D` | 本次攻击的难度（difficulty） |

当前代码中，目标的最终心灵护甲为：

```text
MA = 4 + 目标的 MA 属性值 + 目标的意志修正值
```

对应方法是 `XRL.Rules.Stats.GetCombatMA`。因此，界面上看到的某一个基础数值未必等于公式最终使用的 `MA`。

## 二、通用的 1d8 心灵穿透判定

迷惑、劝诱和支配最终都会调用 `XRL.World.Capabilities.Mental.PerformAttack`，并在基础规则下进行一次 1d8 穿透判定：

```text
若 1d8 + B >= D，则至少产生 1 次穿透，判定成功。
```

但这里的 `1d8` 不是普通的一次性掷骰。底层方法 `XRL.Rules.Stat.RollPenetratingSuccesses` 带有特殊的连续掷骰规则：

- 第一次投掷若已经达到难度，立即成功。
- 若未达到难度，但自然骰为 `1` 或 `8`，骰子会继续“爆骰”。
- 后续每次投掷增加 `骰面 - 1`，即增加 `0` 到 `7`。
- 后续失败时，自然 `1` 或 `8`仍可继续爆骰。
- 因此，只要判定没有被免疫或事件直接否决，即便数值差距很大，理论上仍可能成功。

令：

```text
g = D - B
```

则基础 1d8 心灵穿透的精确成功率如下：

| `g` | 成功率 | `g` | 成功率 |
|---:|---:|---:|---:|
| ≤ 1 | 100% | 9 | 14.285714% |
| 2 | 100% | 10 | 12.244898% |
| 3 | 85.714286% | 11 | 10.204082% |
| 4 | 71.428571% | 12 | 8.163265% |
| 5 | 57.142857% | 13 | 6.122449% |
| 6 | 42.857143% | 14 | 4.081633% |
| 7 | 28.571429% | 15 | 2.040816% |
| 8 | 14.285714% | 16 | 2.040816% |

后续几个数值为：`g=17` 时约 1.749271%，`g=18` 时约 1.457726%，`g=19` 时约 1.166181%，`g=20` 时约 0.874636%。

这张表可直接用于迷惑、劝诱和基础支配：先按各技能公式算出 `B` 与 `D`，再计算 `g = D - B`。

## 三、迷惑（Beguiling）

### 基础公式

在关闭 Recruitment Sifrah 时：

```text
B = La + max(E, R)
D = Lt + MA
成功条件：1d8 心灵穿透至少成功 1 次
```

也就是说，迷惑取“自我修正值”和“突变等级”中较高者，再加上使用者等级。高自我在突变等级较低时很有价值；突变等级超过自我修正值后，继续提高自我不会再增加这部分判定加值。

### 额外规则

- 目标必须拥有等级和生命值等必要数据，不能是使用者自己，也不能是某些玩家身体副本或原始身体。
- `CanApplyBeguile`、`CanApplyEffectEvent("Beguile")` 和 `CheckInfluence` 等事件可以直接否决目标。
- `MentalShield.Check` 会明确拦截 `"Beguile"`，所以具有心灵护盾的目标通常不能被迷惑。
- 判定失败，或成功穿透后效果仍无法应用，会给目标添加 `OpinionCoquetry`，通常会激怒目标。
- 成功后效果记录的 `LevelApplied` 等于使用时的突变等级 `R`，并给予目标 `R × 5` 的额外生命值。
- 常规情况下只能维持一名被迷惑的追随者。

### 抢夺已被迷惑的目标

如果目标已经受另一个 `Beguiled` 效果控制，会先进行一次竞争判定：

```text
旧效果的 LevelApplied + 1d8 > 新使用者的 R + 1d8
```

若上式成立，新迷惑立即失败；平局则继续进行正常的心灵穿透判定。

### Sifrah

开启 Recruitment Sifrah 后，迷惑改用 `BeguilingSifrah` 小游戏，不能再直接用上面的基础成功率表计算最终成功率。

## 四、劝诱（Proselytize）

### 基础公式

在关闭 Recruitment Sifrah 时，劝诱使用的骰式是 `1d8-6`：

```text
B = E - 6

status = max(Lt - La, 0)
       + （目标已被劝诱？1：0）
       + （目标已被斥责？1：0）
       + （目标被迷惑时的 Beguiled.LevelApplied，否则 0）

D = MA + status
成功条件：1d8 心灵穿透至少成功 1 次
```

与迷惑相比，劝诱有几个非常重要的差别：

- 使用者等级不会直接加入攻击加值；它只负责抵消“目标等级高于使用者”的惩罚。
- 自我修正值是主要进攻属性，但技能自带 `-6`。
- 目标若已经被其他招募效果影响，会进一步提高难度。
- 被迷惑目标的难度惩罚不是固定 `+1`，而是加入迷惑效果的完整 `LevelApplied`。

### 额外规则

- 成功应用 `Proselytized` 效果时，目标需要有 `Brain` 部件。
- `ApplyProselytize` 和 `CheckInfluence` 等事件仍可否决特殊目标。
- `MentalShield` **不会**像拦截迷惑和支配那样直接拦截劝诱。
- 失败不会像迷惑或支配那样自动增加激怒意见。
- 常规情况下只能维持一名被劝诱的追随者；社交协处理器或其他同伴容量机制可能提高上限。

### Sifrah

开启 Recruitment Sifrah 后，技能改用：

```text
ProselytizationSifrah(target, E, status)
```

因此基础公式仍能说明输入数值，但不再等价于最终成功率。

## 五、斥责机器人（Rebuke Robot）

斥责机器人和前两种技能不同：它不使用 1d8 心灵穿透，而是调用 `XRL.Rules.Stat.RollDamagePenetrations` 进行多阶段的三骰穿透。

### 1. 有效斥责等级

代码先通过 `GetRebukeLevelEvent.GetFor(actor, target)` 取得有效斥责等级 `RL`。事件初始值为使用者等级。

每个 Communications Interlock（通信接口）会加入：

```text
floor(5 × (100 + ComputePower) / 100)
```

这里 `5` 是接口的基础 Bonus，`ComputePower` 会按百分比放大它。

事件结束后，如果使用者的 genotype 并未原生列出 `Persuasion_RebukeRobot`，代码会再减去 5。结果是：

- True Kin 原生拥有这项技能，不受 `-5`。
- Mutant 通过第一个基础 Communications Interlock 获得技能时，接口的基础 `+5` 与非原生技能的 `-5` 大致互相抵消。
- 更多接口或 Compute Power 可以继续提高 `RL`。

### 2. 强度与防御

```text
S = floor(4 × RL / 5) + E

status = （目标已被劝诱？1：0）
       + （目标已被斥责？1：0）
       + （目标被迷惑时的 Beguiled.LevelApplied，否则 0）

D = MA + floor(4 × Lt / 5) + status
```

其中 `S` 是攻击强度，`D` 是机器人防御值。

当前代码把目标的 `Beguiled.LevelApplied` 也计入 `status`。这一点与部分旧版 Wiki 描述不同，应以当前本地程序集为准。

### 3. 三骰多阶段穿透

每一阶段投掷三个相互独立的 `X`：

```text
X = 1d10 - 2
```

基础范围是 `-1` 到 `8`。自然骰为 10 时，按 `+8` 后继续爆骰，所以 `X` 没有严格上限。

阶段惩罚依次为：

```text
p = 0, 2, 4, 6, ...
```

每个单骰的成功条件是严格大于：

```text
X + S - p > D
```

每一阶段的处理方式：

- 0 个骰成功：停止，不增加穿透。
- 1 或 2 个骰成功：增加 1 次穿透，然后停止。
- 3 个骰全部成功：增加 1 次穿透，下一阶段惩罚再增加 2，并继续投掷。

斥责结果取决于总穿透数：

| 穿透数 | 结果 |
|---:|---|
| 0 | 无效果 |
| 1–2 | 机器人被中和，清除敌意和当前攻击目标，但不会成为追随者 |
| ≥ 3 | 斥责成功，机器人被永久招募 |

因此，“让机器人不再敌对”比“把机器人招入队伍”容易得多。

### 4. 精确招募概率表达式

设 `qₚ` 为惩罚 `p` 阶段中，单个 `X` 满足 `X + S - p > D` 的概率，则至少得到三次穿透、完成招募的概率是：

```text
P(招募) = q₀³ × q₂³ × [1 - (1 - q₄)³]
```

解释：

1. 第一阶段必须三个骰全部成功，才能进入第二阶段。
2. 第二阶段也必须三个骰全部成功，才能进入第三阶段。
3. 第三阶段只需三个骰中至少一个成功，即可取得第三次穿透；无需再继续。

一个很实用的保证成功条件是：

```text
S >= D + 6
```

因为第三阶段有 `p=4` 惩罚，而单骰最低为 `X=-1`；在该条件下，前三阶段的每一个骰都必然满足严格大于判定，所以招募概率为 100%。

### 5. 目标和失败后果

- 目标必须具有 `Robot` 部件及判定需要的等级等数据；正常机器人也具有 `Brain`。
- 失败不会像迷惑或支配那样自动激怒目标。
- 已被其他方式招募的目标会增加状态惩罚。
- 开启 Recruitment Sifrah 后，改用 `RebukingSifrah(target, S, D)`，上述概率公式不再直接代表最终结果。

## 六、支配（Domination）

支配不是永久招募，而是暂时接管目标身体。

### 基础公式

关闭 Psychic Combat Sifrah 时：

```text
B = La + max(E, R)
D = Lt + MA
成功条件：1d8 心灵穿透至少成功 1 次
```

它与迷惑的基础进攻和防御公式相同，因此可以直接查前面的 `g = D - B` 成功率表。

### 额外规则

- `MentalShield.Check` 会明确拦截 `"Domination"`。
- `CanApplyDomination`、`ApplyDomination` 和 `CheckInfluence` 等事件可否决特殊目标。
- 失败会添加 `OpinionDominate`，可能激怒目标。
- 基础持续时间为：

```text
100 × (R + 1) 回合
```

- 这是临时身体控制，不会把目标永久变成追随者。
- 机器人通常受 Mental Shield 保护；Ganglionic Teleprojector（神经节遥控器）使用另一条专门的 `RoboDom` 路径，不能直接套用普通支配规则。

开启 Psychic Combat Sifrah 后，`PsychicCombatSifrah` 会先改变攻击输入，再进行最终心灵攻击，基础表不能直接视为完整成功率。

## 七、快速对照表

| 技能 | 基础进攻 | 基础难度 | 判定 | 成功结果 | Mental Shield |
|---|---|---|---|---|---|
| 迷惑 | `La + max(E,R)` | `Lt + MA` | 特殊爆骰 1d8 | 永久追随者 | 明确免疫 |
| 劝诱 | `E - 6` | `MA + status` | 特殊爆骰 1d8 | 永久追随者 | 不直接免疫 |
| 斥责机器人 | `floor(4RL/5)+E` | `MA+floor(4Lt/5)+status` | 三骰多阶段穿透 | 1–2 穿透中和；≥3 招募 | 走独立机器人规则 |
| 支配 | `La + max(E,R)` | `Lt + MA` | 特殊爆骰 1d8 | 临时接管身体 | 明确免疫 |

## 八、实战解读

- **迷惑与支配**：提高等级非常有效；自我修正与突变等级只取较高值，并不会相加。
- **劝诱**：自我是核心；等级主要用于消除高等级目标的额外惩罚。面对不高于自己的目标，继续升级不会直接增加攻击加值。
- **斥责机器人**：有效斥责等级、通信接口、Compute Power 和自我共同决定攻击强度。只把机器人中和并不代表招募失败机制出了问题，因为 1–2 次穿透本来就只会中和。
- **已有控制效果会互相干扰**：被迷惑、劝诱或斥责过的目标通常更难被另一种永久招募手段夺走。
- **免疫和事件否决优先于概率**：若目标被 Mental Shield 或专用事件拦截，再高的数值也不会靠爆骰绕过。
- **Sifrah 会改变答案**：若启用了 Recruitment Sifrah 或 Psychic Combat Sifrah，应把小游戏结果视作主要判定，而不是单独依赖本页概率表。

## 九、当前版本与 Wiki 的差异

本地 `Assembly-CSharp 2.0.211.50` 中：

- 迷惑、劝诱和支配的核心公式与 Wiki 描述基本一致。
- 当前斥责机器人代码会把 `Beguiled.LevelApplied` 加进目标的状态防御；部分旧版 Wiki 公式只提到已劝诱和已斥责的固定惩罚。
- 游戏更新可能改变公式、事件钩子或 Sifrah 行为；出现冲突时，应优先以正在运行版本的程序集为准。

## 十、逆向定位

本次调查主要核对了以下类与方法：

- `XRL.World.Capabilities.Mental.PerformAttack`
- `XRL.Rules.Stat.RollPenetratingSuccesses`
- `XRL.Rules.Stat.RollDamagePenetrations`
- `XRL.Rules.Stats.GetCombatMA`
- `XRL.World.Parts.Mutation.Beguiling.Cast`
- `XRL.World.Parts.Mutation.Beguiling.Beguile`
- `XRL.World.Parts.Skill.Persuasion_Proselytize.AttemptProselytization`
- `XRL.World.Parts.Skill.Persuasion_Proselytize.Proselytize`
- `XRL.World.Parts.Skill.Persuasion_RebukeRobot.AttemptRebuke`
- `XRL.World.Parts.Skill.Persuasion_RebukeRobot.Rebuke`
- `XRL.World.Parts.Mutation.Domination.ProcessTarget`
- `XRL.World.Parts.Mutation.Domination.Dominate`

## 十一、Wiki 参考资料

- [Beguiling](https://wiki.cavesofqud.com/wiki/Beguiling)
- [Proselytize](https://wiki.cavesofqud.com/wiki/Proselytize)
- [Rebuke Robot](https://wiki.cavesofqud.com/wiki/Rebuke_Robot)
- [Domination](https://wiki.cavesofqud.com/wiki/Domination)
- [Ganglionic teleprojector](https://wiki.cavesofqud.com/wiki/Ganglionic_teleprojector)

---

本文的逆向结论对应本地程序集版本 `2.0.211.50`；后续游戏补丁可能改变具体实现。
