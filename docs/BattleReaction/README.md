# 战斗受击系统设计约定

## 1. 文档目的

本文记录战斗模块后续接入受击系统时已经确定的设计方向、当前阶段边界和未来扩展方式。

本文重点解决以下问题：

- 命中后的扣血、僵直、受击位移应该放在哪一层；
- `BattleTickResult` 应该如何被消费；
- 受击状态和 Animator 状态如何协作；
- 地面受击、击飞、空中追击、倒地和起身无敌如何区分；
- 状态机是否继续使用 `switch` 和 `if`；
- 当前阶段应该实现哪些内容，哪些内容必须暂缓。

本文不替代普通攻击设计和配置模块接入设计。相关背景分别见：

- `docs/BattleNormalAttack/README.md`
- `docs/BattleConfigIntegration/README.md`

## 2. 当前阶段边界

当前攻击框和受击框的调试工作已经基本完成，命中事件也可以被 `BattleSession` 检测并返回。

当前下一阶段只实现一条最小可用闭环：

```text
攻击命中
    -> 目标扣血
    -> 目标进入地面受击僵直
    -> 目标产生受击位移
    -> 目标暂时不能接收操作者输入
    -> Animator 播放一个地面受击动作
    -> 僵直结束
    -> 恢复 Idle 或 Run
```

当前阶段明确不实现：

- 击飞；
- 空中移动和重力；
- 空中受击；
- 落地；
- 二次弹地；
- 倒地；
- 扫地攻击；
- 起身动画；
- 起身无敌；
- 完整受击状态机对象化重构。

没有对应逻辑的未来状态不应提前加入当前枚举。占位状态会造成角色进入了一个暂时无法正确推进的状态，增加调试歧义。

## 3. 分层职责

### 3.1 推荐依赖方向

```text
Unity / Addressables
        |
        v
Data.Config.ConfigManager
        |
        v
BattleConfigAssembler
        |
        v
Applications.Battle.BattleSession
        |
        v
Business.Battle.CharacterBattleLogic
        |
        v
Business.Battle.BattleState
        |
        v
Presentation.BattlePresentation.CharacterView
```

表现层直接引用业务层并不天然错误。这里的关键是依赖方向，而不是“只能引用相邻层”。外层可以读取内层提供的契约，内层不能反向依赖外层的 Unity 组件。

例如下面的引用是合理的：

```csharp
using Business.Battle;
```

`CharacterView` 需要读取 `BattleState`、`CharacterDefinition` 和角色状态枚举，因此可以引用业务层。

以下依赖必须避免：

- `Business.Battle` 引用 `UnityEngine`；
- `Business.Battle` 引用 `Animator` 或 `SpriteRenderer`；
- 业务逻辑通过 `ConfigManager` 查询配置；
- 业务逻辑直接查找场景对象；
- `CharacterView` 修改 `BattleState` 来实现受击规则。

当前 `BattleState` 的字段是公开可写的，表现层理论上可以修改它。现阶段先通过职责约定保证表现层只读；以后如果模块规模扩大，可以引入只读状态接口或状态快照，暂不为了这个问题提前重构。

### 3.2 命中检测、命中处理和表现消费

这三个概念必须分开：

```text
BattleHitDetectionLogic
    判断攻击框和受击框是否重叠

BattleSession / 命中处理逻辑
    根据命中结果扣血、设置受击状态和受击位移

BattleSceneController
    接收 Tick 结果，负责场景级编排和调试输出

CharacterView / HealthBarView
    读取状态，播放 Animator 和更新血条
```

扣血、僵直、击退距离、是否无敌和是否允许输入都属于业务规则，不能放在表现层。

`BattleSceneController` 接收 `BattleTickResult` 是合理的，但它不应该根据命中事件自行计算伤害或位移。它是组合和消费层，不是受击规则的拥有者。

### 3.3 屏幕空间血条的归属

血条不是角色头顶的场景对象，而是固定在屏幕左上角和右上角的屏幕空间 UI。因此它不应放在 `Presentation.BattlePresentation` 的角色表现脚本中，而应放在现有的 `Presentation.UI` 模块中。

推荐的职责划分如下：

```text
BattleSceneController
    创建 BattleSession
    将 PlayerState / OpponentState 绑定给 BattleHUD

Presentation.UI.Panels.BattleHUD
    管理左上角和右上角的血条布局

BattleHealthBarView
    读取 BattleState.Health 和 MaxHealth
    更新 Slider 或 Image.fillAmount
```

战斗场景控制器只负责完成状态绑定，不负责血条布局和刷新细节。血条脚本可以放在：

```text
Assets/Scripts/Presentation/UI/Panels/BattleHUD.cs
```

`BattleHUD` 可以读取业务层提供的 `BattleState`，但不能计算伤害，也不能修改 `BattleState`。这样屏幕 UI 仍然属于 UI 模块，同时保持“业务层决定状态、表现层负责显示”的边界。

## 4. 当前受击状态模型

当前阶段的角色动作状态只需要加入一个实际使用的状态：

```csharp
public enum CharacterActionState
{
    Idle,
    Run,
    Attack,
    GroundHurt
}
```

`GroundHurt` 的含义是“角色在地面受到非击飞攻击后的受击僵直”。它不是所有受击情况的总称。

当前阶段的优先级为：

```text
GroundHurt > Attack > Run > Idle
```

含义如下：

- `GroundHurt` 期间忽略操作者的移动和攻击输入；
- `Attack` 期间使用攻击逻辑，不执行普通移动；
- 没有攻击和受击锁定时，处理 `Run` 或 `Idle`；
- 受击僵直结束后，根据当前移动意图恢复 `Run` 或 `Idle`。

这里的优先级是逻辑调度优先级，不是 Animator Controller 的 Transition 优先级。

## 5. 当前阶段的运行时数据

### 5.1 `BattleState` 计划增加的数据

基础受击闭环至少需要以下运行时字段：

```text
MaxHealth
Health
HitStunRemaining
KnockbackVelocityX
KnockbackVelocityZ
ReactionInstanceId
```

字段职责：

| 字段 | 作用 |
| --- | --- |
| `MaxHealth` | 血量上限，通常由角色定义初始化 |
| `Health` | 当前实时血量，由业务逻辑修改 |
| `HitStunRemaining` | 地面受击僵直剩余时间 |
| `KnockbackVelocityX/Z` | 受击期间的水平位移速度 |
| `ReactionInstanceId` | 每次受击递增，用于通知表现层重新播放同类受击动画 |

`BattleState` 保存的是本场战斗的实时状态，不保存 `UnityEngine.Sprite`、`Animator` 或配置表对象引用。

### 5.2 攻击窗口的受击参数

当前 `HitWindowDefinition` 已经保存攻击框和时间窗口。后续应在配置转换为运行时定义时增加基础受击参数：

```text
Damage
HitStunSeconds
KnockbackDistanceX
KnockbackDistanceZ
KnockbackDurationSeconds
```

当前设计明确将受击位移时间和受击僵直时间分开。它们表达的含义是：

```text
HitStunSeconds
    目标不能接收操作者输入的总时间

KnockbackDistanceX/Z
    本次受击最终要完成的总位移

KnockbackDurationSeconds
    受击位移实际持续的时间
```

例如：

```text
KnockbackDistanceX = 3f
KnockbackDurationSeconds = 0.15f
HitStunSeconds = 0.35f
```

表示目标在 `0.15` 秒内逐步移动 `3` 个单位，之后仍然保持 `0.20` 秒的受击僵直。命中瞬间不能直接执行 `PositionX += 3f`；逻辑层应根据剩余位移时间逐 Tick 推进，并在移动边界处进行限制。

如果未来需要更复杂的曲线位移，可以把“总位移”改为受击位移时间轴或速度曲线，但当前基础阶段先使用持续时间加总位移即可。

这些数据属于攻击配置，不属于场景控制器，也不属于 Animator。

未来实现击飞后，再增加与击飞相关的配置，例如：

```text
LaunchVelocityX
LaunchVelocityY
LaunchVelocityZ
AirHitStunSeconds
IsSweepAttack
BounceDamageThreshold
KnockdownDurationSeconds
GetUpInvulnerableSeconds
```

这些字段应在真正实现对应规则时再加入，不在当前基础闭环中预留无效逻辑。

## 6. 受击逻辑模块划分

不建议把所有受击规则直接堆进 `CharacterBattleLogic`。

### 6.1 `CharacterBattleLogic`

保留为单角色战斗逻辑的协调者，负责根据当前状态选择推进路径：

```text
如果处于 GroundHurt
    推进受击逻辑，忽略输入
否则如果正在 Attack
    推进攻击逻辑
否则
    推进普通移动逻辑
```

它可以包含这一层简单调度，但不应在其中展开所有击飞、倒地和起身细节。

### 6.2 `CharacterReactionLogic`

新增独立的业务逻辑模块，第一阶段只负责：

- 应用一次命中的伤害；
- 设置 `GroundHurt` 状态；
- 设置僵直计时器；
- 设置受击位移；
- 在僵直期间锁定输入；
- 推进受击位移；
- 僵直结束后恢复普通状态。

后续击飞、倒地和起身规则也应优先扩展这个职责边界，必要时再拆出更细的模块，而不是不断扩大 `BattleSceneController`。

### 6.3 `BattleSession`

`BattleSession` 负责双方角色的运行时编排：

1. 推进双方当前逻辑；
2. 收集攻击框和受击框的命中；
3. 对命中执行一次命中处理；
4. 修改目标的 `BattleState`；
5. 返回当前 Tick 对应的业务结果。

它不引用 Unity，也不访问场景组件。

## 7. `BattleTickResult` 的职责

当前 `BattleTickResult` 主要承载 `BattleHitEvent`，供场景控制器输出调试日志。

后续命中处理接入后，应让结果表达“命中实际造成的业务结果”，而不是让表现层重新推导。例如结果可以逐步扩展为：

```text
BattleHitEvent
    攻击框与受击框发生了有效重叠

BattleHitResult
    目标是否被无敌抵抗
    实际扣除的血量
    目标进入的受击类型
    是否产生击飞或倒地
```

当前阶段可以先保留 `BattleHitEvent`，并在 `BattleSession` 内部立即应用基础受击。以后如果需要伤害飘字、音效、特效、震屏或网络同步，再把已经确定的结果加入 `BattleTickResult`。

表现层消费的是业务层已经确定的结果，不能自己判断“这次是否应该扣血”。

## 8. Animator 表现方案

### 8.1 统一使用 Animator

受击表现统一使用 Animator，不在受击时临时切换 `SpriteRenderer.sprite`。

每张受击图片制作成一个单帧动画，并在 Animator 中配置对应状态。单帧动画设置为循环，作用是让它在僵直期间保持显示；动画何时结束仍然由业务状态控制。

```text
BattleState.ActionState = GroundHurt
    -> CharacterView 播放 GroundHurt Animator 状态

GroundHurt 僵直结束
    -> CharacterView 播放 Idle 或 Run Animator 状态
```

Animator 的播放进度不能反过来决定僵直结束时间。

### 8.2 四个地面受击动作

当前准备了四张不同动作的地面受击图片。它们都是 `GroundHurt` 的表现变体，不应该被设计成四个业务状态：

```text
GroundHurt_01
GroundHurt_02
GroundHurt_03
GroundHurt_04
```

角色配置可以提供一个 Animator 状态名数组：

```text
GroundHurtAnimatorStateNames
```

`CharacterView` 在一次新的受击实例开始时选择一次动画，随后在整个受击期间保持该选择。不能在 `Update` 中每帧随机，否则会不断重启动画。

可以记录上一次使用的下标，尽量避免连续两次播放同一个动作。随机选择只影响表现，不影响命中、伤害、僵直或位移，因此可以暂时放在表现层。

如果未来加入回放、确定性网络同步或战斗录制，动画变体选择可以改为由业务结果提供一个确定的 `ReactionVariantIndex`。在当前本地调试阶段，不需要为了随机动画引入业务随机数。

### 8.3 `ReactionInstanceId`

如果角色连续受击，`ActionState` 可能一直是 `GroundHurt`。只比较状态枚举时，表现层无法知道是否需要重新播放动画。

因此每次新的受击生效时递增：

```text
ReactionInstanceId = ReactionInstanceId + 1
```

`CharacterView` 同时比较：

```text
ActionState 是否变化
ReactionInstanceId 是否变化
```

这样同一个 `GroundHurt` 状态被重新命中时，也能重新选择并播放四个受击动作之一。

## 9. 未来完整受击系统的状态边界

当前不加入以下状态。等基础闭环稳定后，再正式设计它们：

### 9.1 `Airborne`

角色被击飞后处于上升或下落过程。直到落地前：

- 不接收操作者输入；
- 由受击位移和重力推进；
- 不应回到普通 `Idle`、`Run` 或 `Attack`。

### 9.2 `AirborneHurt`

角色已经处于空中，又被新的攻击命中时，需要表现出空中受击动作。它和普通 `Airborne` 的区别主要是受击表现及受击响应。

不能把“空中”和“空中再次受击”混成一个没有明确语义的 `Hurt` 状态。

### 9.3 `Knockdown`

角色落地后倒地。倒地期间：

- 不接收操作者输入；
- 可以被具有扫地属性的攻击再次击飞；
- 到达倒地恢复时间后，进入起身流程。

### 9.4 `GetUp`

角色执行起身动作。起身无敌不只是动画播放期间，而是一个独立的无敌时间窗口：

- 起身过程中无敌；
- 起身后的一段移动时间无敌；
- 起身后的一段攻击时间也无敌；
- 无敌时间结束后才恢复正常受击。

无敌时间更适合作为运行时计时器或受击属性，而不是完全依赖 Animator 的播放状态。

## 10. 单一枚举还是组合状态

当前阶段用枚举加集中调度即可，不需要马上引入每个状态一个类的复杂状态模式。

但完整受击系统不建议无限扩张一个枚举。若把所有组合都塞进单一枚举，状态很快会膨胀为：

```text
AirborneHurt
AirborneHurtInvulnerable
KnockdownHurt
GetUpInvulnerable
```

更适合的长期方向是拆分状态维度：

```text
动作状态：
Idle / Run / Attack / GroundHurt / GetUp

身体状态：
Grounded / Airborne / Knockdown

受击表现状态：
None / GroundHurt / AirborneHurt
```

例如：

```text
BodyState = Airborne
ReactionState = AirborneHurt
```

这样可以同时表达“角色正在空中”和“角色在空中再次受到攻击”，避免为每种组合创建越来越多的枚举值。

是否最终采用组合状态，要等空中、倒地和起身规则实际开始实现时决定。当前基础阶段不提前引入这些字段。

## 11. 状态机实现方式

状态机不等于必须使用状态对象模式。使用 `enum + switch` 也可以实现正式的有限状态机。

当前阶段推荐：

- 使用枚举表示少量明确的业务状态；
- 使用一层简单的优先级调度；
- 将攻击、移动和受击细节分别放在独立逻辑模块；
- 避免在一个方法中写完整的所有状态规则。

当状态数量和状态内逻辑明显增加后，再考虑提取：

```text
GroundHurtState
AirborneState
AirborneHurtState
KnockdownState
GetUpState
```

无论采用哪种形式，真正的战斗状态机都应该位于业务逻辑层。Animator 状态机只是它的视觉投影，不能成为僵直、重力、倒地或无敌的裁决者。

## 12. 推荐实现顺序

### 第一阶段：基础地面受击闭环

1. 扩展 `CharacterActionState`，加入 `GroundHurt`；
2. 扩展角色运行时定义，加入基础受击参数和四个受击 Animator 状态名；
3. 扩展 `BattleState`，加入血量、僵直时间、受击位移和 `ReactionInstanceId`；
4. 新建 `CharacterReactionLogic`；
5. 让 `CharacterBattleLogic` 在受击期间屏蔽输入；
6. 让 `BattleSession` 在命中检测后应用一次命中结果；
7. 让 `CharacterView` 根据配置映射并随机选择一个 `GroundHurt` Animator 状态；
8. 在 `Presentation/UI/Panels` 中新增战斗 HUD，只读取当前血量；
9. 增加基础受击逻辑测试和场景调试日志。

### 第二阶段：击飞和空中受击

1. 增加 `Airborne` 身体状态；
2. 增加重力和空中位移推进；
3. 增加 `AirborneHurt` 表现和受击响应；
4. 定义空中追击的命中规则；
5. 定义落地后的状态转换。

### 第三阶段：倒地、弹地和扫地

1. 增加 `Knockdown`；
2. 增加受击累计阈值；
3. 实现落地二次弹地；
4. 实现超过阈值后的直接倒地；
5. 实现扫地攻击对倒地目标的处理。

### 第四阶段：起身和无敌

1. 增加 `GetUp`；
2. 接入起身 Animator 状态；
3. 增加起身无敌计时器；
4. 确定移动、攻击和受击对无敌窗口的规则；
5. 增加起身过程与连续攻击的回归测试。

## 13. 第一阶段验收标准

基础地面受击闭环完成后，应满足：

- 每个攻击窗口对同一目标只生效一次；
- 命中后血量只在业务层扣除；
- 受击期间移动输入和攻击输入不会改变角色动作；
- 受击位移由业务逻辑计算，不由表现层补位；
- 受击僵直结束时间由逻辑计时器决定；
- 受击位移在配置的位移持续时间内逐 Tick 完成，而不是命中瞬间跳变；
- 四个受击 Animator 状态可以被配置映射；
- 连续受击时可以重新播放受击动画；
- 角色恢复后能正确回到 `Idle` 或 `Run`；
- Animator、场景对象和血条不会参与命中判断；
- 不需要击飞、倒地和起身逻辑即可完成当前阶段。

## 14. 总结

当前最合理的边界是：

```text
业务层决定发生了什么
表现层决定如何显示
Animator 负责播放，不负责裁决
```

因此，`BattleSceneController` 接收 `BattleTickResult` 没有架构问题，但扣血、受击位移、僵直和输入锁定必须在 `BattleSession` 与业务逻辑模块中完成。

当前只实现 `GroundHurt`，四张受击图片作为同一业务状态的 Animator 表现变体。`Airborne`、`AirborneHurt`、`Knockdown` 和 `GetUp` 不作为当前阶段的占位代码，而是在基础受击闭环稳定后，按照完整规则正式加入。

## 15. 状态机规则补充（2026）

本节记录后续实现击飞、空中受击、二次弹地、倒地和起身前已经确认的规则。除非后续讨论明确修改，否则实现应以本节为准。

### 15.1 先区分三个概念

“角色在什么空间位置”“角色正在做什么动作”“角色是否受到受击控制”不是同一个状态，不能只用一个 `ActionState` 推导全部规则。

```text
空间状态：
    Grounded       位于地面高度
    Airborne       PositionY > 0，正在空中运动

动作状态：
    Idle / Run / Attack

受击与控制状态：
    None
    GroundHurt
    AirbornePhase   jifei0 / jifei1 / jifei2 / jifei3
    Knockdown
    Getup

独立效果：
    Invincible      起身期间开始，并可覆盖起身结束后的 Idle / Run / Attack
```

这里的列表是业务语义模型，不代表现在就要把所有名称加入现有枚举。实现时应保证：

- 自身攻击曲线把角色带到空中时，动作仍然是 `Attack`；
- 自身攻击造成的空中状态允许按输入窗口接下一段平A，但不允许普通移动；
- 被外部攻击打到空中时，攻击会被取消，不能移动，也不能攻击；
- 空中自由下落和空中再次受击必须能被表现层区分；
- 倒地虽然通常满足 `PositionY == 0`，但不能因此当成普通站立状态处理。

因此，`Airborne + None` 不是一个足够完整的业务描述。至少需要额外记录空中来源或控制权，例如“自身攻击空中”和“受击击飞空中”。这不是为了增加无意义的组合，而是为了让输入处理、受击处理和动画选择有明确依据。

### 15.2 已确认的状态转移

```text
Idle / Run
    └─ 输入攻击
        └─ Attack
            ├─ 攻击曲线 PositionY > 0
            │   └─ Attack + Airborne（允许接下一段攻击，不允许普通移动）
            └─ 攻击结束时按曲线回到地面

普通地面状态 ── 被可击飞攻击命中 ──> Airborne + jifei0
倒地状态     ── 被扫地攻击命中   ──> Airborne + jifei0

Airborne + jifei0 ── 时间到且未再次受击 ──> Airborne + jifei1
Airborne + jifei1 ── 时间到且未再次受击 ──> Airborne + jifei2
Airborne + jifei2 ── 时间到且未再次受击 ──> Airborne + jifei3
Airborne + jifei3 ── 继续运动直到落地

Airborne 任意阶段 ── 再次被攻击命中 ──> Airborne + jifei1

Airborne ── PositionY 到达地面 ──> 判断是否二次弹地
    ├─ 可以二次弹地 ──> Airborne + jifei0
    └─ 不可以二次弹地 ──> Knockdown

Knockdown ── 倒地时间结束 ──> Getup
Getup ── 起身动作结束 ──> Idle / Run（控制恢复，但无敌仍可能持续）
```

攻击是否接下一段由攻击配置的输入窗口决定，不增加“攻击结束后仍悬空”的额外状态。4A 不衔接 5A 时，已有攻击位移曲线负责让角色自然回到地面；后续实现只需把攻击曲线的 `PositionY` 正确写入逻辑状态，并在攻击结束时验证曲线的终点约束。

### 15.3 jifei0 到 jifei3 的表现规则

四个击飞动作由逻辑计时驱动，Animator 只负责播放对应的单帧循环动画或动画状态：

```text
地面状态切换到受击空中：播放 jifei0
jifei0 持续时间结束：切换 jifei1
jifei1 持续时间结束：切换 jifei2
jifei2 持续时间结束：切换 jifei3
jifei3：持续到落地
```

击飞期间再次受击，无论当前是 `jifei0`、`jifei1`、`jifei2` 还是 `jifei3`，都重置空中表现阶段为 `jifei1`。这次切换同时需要刷新空中受击表现计时，但不会直接修改 `PositionY`。

`jifei0` 只表示“从地面进入击飞”的过渡，不表示所有空中受击。倒地被扫地攻击重新击飞时，由于它也是从地面高度进入空中，同样进入 `jifei0`。

### 15.4 命中配置和速度刷新

命中配置要根据目标在命中检测时的合法状态选择：

```text
普通站立地面目标：GroundReaction
空中目标：AirborneReaction
倒地目标：需要单独定义扫地命中规则
```

空中再次受击时采用“替换当前受击运动”的语义，而不是把多次攻击的位移速度叠加：

- 保留当前 `PositionX / PositionY / PositionZ`；
- 用新命中结果替换 X、Z 方向受击速度；
- 用新命中结果替换 `VelocityY`，即使新值为 `0` 也表示清空上一次垂直速度；
- 不在命中瞬间直接写入新的垂直位置；
- 后续 Tick 再使用新的 `VelocityY` 和重力推进位置。

`VelocityY` 的定义是 Tick 结束时的瞬时垂直速度，同时也是下一 Tick 的起点速度。垂直积分应遵循以下语义：

```text
startVelocityY = 当前 BattleState.VelocityY
endVelocityY = startVelocityY + gravity * deltaTime
PositionY += startVelocityY * deltaTime
             + 0.5 * gravity * deltaTime * deltaTime
BattleState.VelocityY = endVelocityY
```

如果本 Tick 穿过地面，则将 `PositionY` 修正为 `0`，并将 `VelocityY` 清零，再进入落地判断。水平受击位移仍使用独立的持续时间和水平运动逻辑；水平位移和僵直时间互不绑定。

### 15.5 二次弹地规则

二次弹地不是固定次数的全局计数，而是当前连续受击过程中的一次可用机会：

- 第一次被击飞后，默认拥有一次落地弹起机会；
- 落地时若机会可用且累计受击伤害未超过阈值，则消耗机会并再次进入 `jifei0`；
- 没有再次受击时，已经消耗的机会不会自动恢复；
- 空中再次受击会刷新一次可用弹地机会；
- 每次空中命中都继续增加本次连段的累计受击伤害；
- 累计伤害达到阈值后清理弹地机会，之后不能继续二次弹地；
- 没有可用机会时不再弹地，直接进入 `Knockdown`；
- 不设置固定的全局最大弹地次数，因为再次受击可以刷新机会；
- 角色起身并重新获得操控权时，清零累计受击伤害和弹地机会。

“二次弹地失败”不作为独立状态。判断结果只有“弹地”或“进入倒地”，避免为同一个落地结果增加没有业务意义的中间状态。

### 15.6 倒地、扫地和起身

倒地是独立的业务状态，即使它的空间高度也是地面高度：

- 倒地期间不接受移动和攻击输入；
- 倒地期间的普通攻击是否只扣血、是否完全无效，需要单独确定；
- 具有扫地属性的攻击可以命中倒地目标并重新进入空中；
- 扫地命中重新进入空中时，使用扫地攻击对应的受击位移，并从 `jifei0` 开始；
- 倒地持续时间结束后进入 `Getup`，不会直接回到 `Idle`。

`Getup` 的职责是起身动作和控制锁定：

- 起身过程中不允许移动和攻击；
- 进入 `Getup` 时立即获得无敌；
- 起身动作结束后恢复输入，可以根据输入进入 `Idle` 或 `Run`，也可以开始攻击；
- 起身动作结束不代表无敌结束；
- 无敌效果可以覆盖起身后的 Idle、Run 和 Attack；
- 无敌计时结束后才恢复正常受击；
- `GetupInvincible` 不必作为独立动作状态，推荐把无敌作为独立计时效果。

### 15.7 霸体规则

霸体只决定“命中后是否打断当前动作或进入受击控制”，不决定是否扣血：

```text
普通平A霸体 < 技能霸体
高等级攻击可以打断低等级霸体
同等级攻击可以打断同等级霸体
低等级攻击不能打断高等级霸体
无论是否被打断，命中都可以造成伤害
```

当前暂不实现技能，但数据结构不能把“扣血”和“被打断”写成一个不可分离的结果。将来接入技能时，至少要分别判断：

```text
是否造成伤害
是否刷新受击表现
是否取消当前攻击
是否进入受击控制
```

### 15.8 Tick 的确定顺序

战斗逻辑按以下顺序推进：

```text
1. 读取输入意图
2. 推进当前动作、受击状态和位移
3. 根据新的 PositionY 更新空间状态，并处理落地
4. 使用本 Tick 的攻击框和受击框检测命中
5. 按目标在命中时的合法状态选择 GroundReaction、AirborneReaction 或扫地规则
6. 应用伤害、速度替换、受击阶段和控制锁定
7. 输出 BattleState / BattleTickResult
8. 表现层读取结果并驱动角色 Animator、位置和 BattleHUD
```

命中处理必须使用逻辑状态作为裁决依据，Animator、`SpriteRenderer`、场景中的碰撞组件和 HUD 都不能参与伤害或状态判断。

### 15.9 当前还需要最终确认的问题

以下问题会直接影响状态转移或配置结构，目前不应靠代码默认值带过：

1. `jifei0`、`jifei1`、`jifei2` 的具体持续时间是多少，是否全部放入角色配置；`jifei3` 是否始终持续到落地。推荐由逻辑配置计时，Animator 播放完成不参与裁决。
2. 倒地目标被普通非扫地攻击命中时，具体规则是什么：只扣血、扣血并刷新倒地计时、还是完全无效。
3. 扫地攻击是否使用独立的 `KnockdownReaction` 配置。推荐独立配置，因为倒地虽然在地面高度，但它的伤害、位移、能否重新击飞和表现规则不等同于站立目标。
4. 起身无敌期间被攻击是完全不扣血且不产生任何命中反馈，还是只不进入受击状态但仍扣血。通常“无敌”应采用前者，但需要作为项目规则明确下来。
5. 同一 Tick 内双方同时命中，或同一目标同时被多个攻击者命中时，是否全部结算伤害。当前 `BattleSession` 会先收集命中，再统一应用；需要确定这是最终规则，还是需要攻击优先级。
6. 同一 Tick 内角色先落地又被命中时，是否按落地后的状态选择配置。推荐按步骤 3 的结果处理，即落地后再检测命中；若落地进入 `Knockdown`，再按倒地规则判断是否为扫地命中。
7. `CurrentHealth` 降到 `0` 时是否立即进入死亡状态。死亡状态的输入、受击、碰撞和 HUD 行为目前还没有定义。

其中第 2、3、4、5、7 项必须在真正实现完整状态机前确定；第 1 项可以先给出临时数值，但配置归属仍应保持明确。

### 15.10 实现前的状态机验收条件

完整实现开始前，状态机设计应能回答下面每个问题，而不是依赖某个脚本中的隐式 `if`：

- 当前角色是自身攻击带来的空中状态，还是被攻击带来的空中状态；
- 当前是否允许移动、是否允许攻击、是否允许被新的攻击打断；
- 当前命中应该读取哪一组受击配置；
- 当前空中表现处于 `jifei0`、`jifei1`、`jifei2` 还是 `jifei3`，以及何时重置；
- 当前 `VelocityY` 是哪一个 Tick 的起点和终点值；
- 落地后是二次弹地、倒地还是进入起身；
- 当前血量、累计受击伤害、弹地机会和无敌计时器何时清理；
- 任何一个状态变化都能由业务层输出，表现层只负责映射和播放。

在这些问题闭合之前，不进行大规模状态枚举重构。先把规则固定为可画出的转移图，再按“一个转移、一组测试、一次 Unity 验证”的粒度实现。

## 16. 本轮规则决议（2026-09）

本节对第 15 节中列出的待确认项给出最终决议。后续实现以本节为准；第 15.9 节保留为讨论过程记录。

### 16.1 击飞表现阶段的计时

`jifei0`、`jifei1`、`jifei2` 的持续时间属于全局战斗配置，不属于角色配置。`jifei3` 没有独立的结束时间：只要没有再次受击，就持续到角色落地。

```text
全局战斗配置：
    Jifei0Duration
    Jifei1Duration
    Jifei2Duration

角色运行时状态：
    当前击飞表现阶段
    当前阶段已持续时间
```

这些计时由业务逻辑推进。Animator 只根据业务层输出的表现状态播放对应动作，不能通过 Animator 的播放完成事件决定逻辑状态转换。

### 16.2 倒地目标的命中规则

倒地目标被普通非扫地攻击命中时：

- 只扣除生命值；
- 不刷新倒地计时；
- 不改变倒地状态；
- 不产生普通地面受击的移动或僵直。

这意味着“命中检测成功”和“进入受击状态”不是同一个结果。业务层仍然可以输出一次伤害命中结果，但倒地目标的状态处理必须识别该命中不是扫地攻击。

扫地攻击命中倒地目标时，使用独立的 `KnockdownReaction` 配置，并重新进入 `Airborne + jifei0`。不能用普通 `GroundReaction` 代替，因为倒地目标虽然位于地面高度，但命中规则、动画和后续状态转移都不同。

### 16.3 起身无敌

起身无敌期间完全不受攻击影响：

- 不扣血；
- 不刷新受击表现；
- 不修改受击位移；
- 不打断起身或起身后的动作。

`Getup` 负责起身动作和输入锁定，`Invincible` 负责独立的无敌计时。起身动作结束后可以进入 `Idle`、`Run` 或 `Attack`，但只要无敌计时尚未结束，仍不能被攻击影响。

### 16.4 同一 Tick 的相杀

同一 Tick 内双方命中事件全部结算，形成格斗游戏中的相杀：

```text
双方先完成本 Tick 的输入、位移和命中检测
    -> 收集双方全部有效命中
    -> 统一应用双方伤害
    -> 各自根据命中结果打断当前攻击并进入对应受击流程
```

因此不能在应用第一个命中后立即结束整个 Tick，也不能因为一方已经被命中就撤销另一方本 Tick 已经确认的命中。无敌、死亡等在命中检测时已经生效的规则仍然可以使某个命中无效。

### 16.5 落地后的命中判定

同一 Tick 内如果角色先完成落地，再进入命中检测，则按落地后的状态选择命中规则：

- 落地后仍是普通站立地面状态，读取 `GroundReaction`；
- 落地后进入 `Knockdown`，只有扫地攻击读取 `KnockdownReaction`；
- 非扫地攻击命中倒地目标只造成伤害，不改变倒地状态。

这使“命中时的合法状态”成为唯一选择依据，避免使用 Tick 开始时的旧状态造成配置错误。

### 16.6 死亡状态

`CurrentHealth` 降到 `0` 后角色进入死亡状态：

- 不接受输入；
- 不再被攻击；
- 不再产生二次弹地；
- 不再进入普通受击状态；
- 业务层停止会改变生存状态的逻辑处理；
- 表现层仍继续读取并同步已有的空间位置、垂直运动和表现阶段。

例如角色在空中死亡时，不应因为生命值归零而瞬间把 `PositionY` 设为 `0`。它应继续沿当前击飞轨迹运动，直到落地；死亡后的落地表现、死亡动画以及是否停留在倒地姿态，需要由死亡表现规则补充，但不能重新获得操控权。

这里的死亡不是“把当前 `Airborne` 或 `Knockdown` 状态清掉”，而是一个覆盖生存和输入规则的终止状态。实现时应保留表现所需的空间状态，避免使用普通 `FinishReaction` 将死亡角色错误恢复成 `Idle`。

## 17. 当前完整状态机

结合前面的规则，当前状态机可以用以下业务语义表示：

```text
                ┌──────────────────────────────┐
                │          Alive                │
                └──────────────┬───────────────┘
                               │
                 ┌─────────────┼─────────────┐
                 │             │             │
                 v             v             v
              Idle/Run      Attack       GroundHurt
                 │             │             │
                 │             │被普通攻击命中│
                 │             │             │
                 │             └──────┬──────┘
                 │                    v
                 │          Grounded + GroundHurt
                 │                    │ 可击飞命中
                 │                    v
                 │          Airborne + jifei0
                 │                    │
                 │       ┌────────────┼────────────┐
                 │       v            v            v
                 │    jifei1       jifei2       jifei3
                 │       ^            ^            │
                 │       └── 空中再次受击 ─────────┘
                 │                    │
                 │                    v
                 │             落地判断弹地
                 │               │          │
                 │               v          v
                 │        jifei0（弹地）  Knockdown
                 │                              │
                 │                              v
                 │                            Getup
                 │                              │
                 └───────────────┬──────────────┘
                                 v
                              Idle/Run/Attack

Alive 任意可受击状态 ── CurrentHealth == 0 ──> Dead
Dead：保留表现所需的位置和运动，禁止输入、攻击、受击和弹地。
```

上图中的 `GroundHurt` 是地面受击控制状态，`jifei0~3` 是空中受击表现阶段，不应再把每个表现阶段都扩展成一套独立的输入状态。角色自身攻击曲线带来的空中位置仍保持 `Attack`，并由攻击输入窗口决定能否接下一段；只有外部攻击造成的击飞才进入受击控制链。

## 18. 还需要闭合的实现契约

状态机的业务分支现在已经完整，剩余问题主要是实现契约，不再是状态设计方向问题：

1. 全局战斗配置中三个击飞阶段时间的字段名、默认值和非法值处理方式。
2. `GroundReaction`、`AirborneReaction`、`KnockdownReaction` 的字段是否共用水平位移结构，以及三者如何由攻击窗口配置表达。
3. 二次弹地机会的初始化值。当前规则采用“第一次被击飞默认有一次弹地机会；每次空中再次受击刷新一次机会；累计伤害达到阈值后清除机会”的解释，实现前只需把字段名和阈值比较时机固定下来。
4. 死亡角色落地后的最终表现名称，以及死亡角色是否需要单独的死亡动画。该问题不影响“死亡后继续完成当前空中表现”的逻辑规则。
5. 一次 Tick 内同一目标被多个不同攻击命中的伤害累计顺序。伤害应全部结算，但如果未来加入死亡事件、音效或飘字，需要规定反馈事件的稳定排序。

这些契约确定后，状态机就可以进入实现阶段。实现仍应按小步推进：先把空间状态与 `VelocityY` 的定义修正，再实现空中四阶段，然后实现落地与弹地，最后加入倒地、起身、无敌和死亡；每一步配套业务测试和 Unity 验证。

## 19. 当前架构耦合的诚实评估

当前架构没有被破坏，但存在需要控制的耦合面。

### 19.1 当前是合理的依赖

```text
Presentation.BattlePresentation ──读取──> Business.Battle.BattleState
Presentation.UI                  ──读取──> Business.Battle.BattleState
Applications.Battle              ──编排──> Business.Battle
Business.Battle                  ──不依赖──> Animator / SpriteRenderer / UI
```

表现层直接 `using Business.Battle` 本身不是问题。表现层必须知道 `BattleState` 才能同步位置、选择 Animator 状态和显示血量；这是“外层读取内层数据”的正常依赖方向。真正会破坏架构的是让表现层根据命中事件重新计算伤害、击退、僵直或状态转换，或者让业务层反过来引用 Unity 的 `Animator`、UI 组件和场景对象。

### 19.2 当前的风险

现在多个表现脚本都直接持有 `BattleState`，而 `BattleState` 仍然是可写的公开数据类。架构依赖方向没有错，但它依赖代码约定来保证“表现层只读”。随着击飞、倒地、起身和死亡字段增加，直接暴露全部可写字段会扩大误修改风险，也会让表现模块知道过多业务细节。

因此当前结论是：

- 不需要为了消除 `using Business.Battle` 而强行增加一层转发对象；
- 不需要现在重写成复杂的状态对象模式；
- 需要把 `BattleState` 当作业务层输出契约，表现层只读取；
- 需要避免把 `CharacterBattleLogic`、`CharacterReactionLogic` 或 `BattleSession` 注入 UI 和角色视图；
- 当状态字段稳定后，再考虑提供只读状态快照或只读接口，缩小表现层可见面。

知识图谱显示 `Business.Battle` 与多个表现脚本之间存在较多引用，这属于当前数据绑定方案带来的“读取面较宽”，不是依赖反向或循环依赖。图谱中的社区耦合警告还混入了目录、命名空间和资源文件的静态关系，不能单独作为架构损坏证据；源码中的依赖方向和职责才是判断依据。

### 19.3 需要守住的架构原则

```text
BattleSession：编排 Tick、收集命中、统一应用相杀结果
CharacterBattleLogic：协调单个角色的输入、攻击、移动和受击逻辑
CharacterReactionLogic：计算受击、击飞、落地、倒地和起身规则
BattleState：承载业务层输出
CharacterView：把 BattleState 映射到角色位置和 Animator
BattleHUD：把 BattleState 的生命值映射到屏幕 UI
```

如果后续发现 `CharacterBattleLogic` 因为状态分支过多而变长，优先在业务层内部提取受击状态模块或状态转移表；不要把规则移动到 `CharacterView`、`BattleHUD` 或 `BattleSceneController`。这样能保持模块的职责清晰，也能让每次状态转移继续通过业务测试验证。

## 20. 状态机最终决议（2026-09）

本节覆盖前文的开放问题，表示当前版本的状态机设计已经闭合。这里的“完善”指业务规则和状态转移已经可以开始实现；不表示现有脚本已经实现了所有状态。

### 20.1 当前采用的状态维度

当前采用“三个主维度 + 一个覆盖层”的模型：

```text
动作维度 ActionState：
    Idle / Run / Attack

空间维度 BodyState：
    Grounded / Airborne

受击维度 ReactionState：
    None / GroundHurt / AirborneHurt / Knockdown / Getup

生存覆盖层 LifeState：
    Alive / Dead
```

另外有两个不应滥用为状态枚举的运行时信息：

```text
AirborneHurtPhase：Jifei0 / Jifei1 / Jifei2 / Jifei3
InvincibilityRemainingSeconds：起身无敌剩余时间
```

`AirborneHurtPhase` 只有在 `ReactionState == AirborneHurt` 时有意义；它是空中受击表现阶段，不是另一套输入状态。无敌是独立的效果计时器，因为它会从 `Getup` 延续到起身后的 `Idle`、`Run` 或 `Attack`。

这个模型允许表达此前容易混淆的两种空中状态：

```text
Attack + Airborne + None
    自身攻击曲线把角色带到空中。
    可以按照攻击输入窗口接下一段平A，但不能普通移动。

非 Attack + Airborne + AirborneHurt
    角色被外部攻击打到空中。
    不能移动，不能攻击，直到完成落地、弹地、倒地和起身流程。
```

因此不需要增加 `AirborneAttackReady`，也不需要用一个模糊的 `Airborne + None` 代表所有空中情况。组合状态不是任意组合：业务层必须通过合法转移规则限制组合，不能让 `Airborne + Knockdown`、`Airborne + Getup` 等没有语义的组合出现。

### 20.2 合法状态和输入规则

```text
Alive + Grounded + None + Idle/Run
    允许移动和攻击。

Alive + Grounded + None + Attack
    按攻击曲线推进，按照输入窗口决定是否衔接下一段。

Alive + Airborne + None + Attack
    只允许攻击输入窗口相关的处理，不允许普通移动。

Alive + Grounded + GroundHurt
    不允许移动和攻击，直到地面受击规则结束。

Alive + Airborne + AirborneHurt
    不允许移动和攻击，直到落地流程完成。

Alive + Grounded + Knockdown
    不允许移动和攻击；普通非扫地攻击只扣血，扫地攻击可以重新击飞。

Alive + Grounded + Getup
    不允许移动和攻击；已经获得无敌。

Dead + Grounded/Airborne + 任意表现阶段
    不接受输入、不被攻击、不二次弹地、不进入起身。
```

死亡是终止覆盖层。它不会把角色强制切到普通 `Idle`，也不会清除表现所需的空间状态：角色空中死亡时继续当前的空中运动，落地后使用与倒地相同的表现，但仍保持 `Dead`，不能触发倒地计时结束后的 `Getup`。

### 20.3 最终状态转移

```text
Alive + Grounded + None
    ├─ 普通输入移动 ──> Run / Idle
    ├─ 输入攻击 ──────> Attack
    └─ 地面受击 ──────> GroundHurt

Attack + PositionY > 0
    └─ Attack + Airborne + None
       仍由攻击输入窗口决定能否接下一段，不能普通移动。

Grounded + 可击飞命中
    └─ AirborneHurt + Jifei0

Knockdown + 扫地命中
    └─ AirborneHurt + Jifei0

AirborneHurt + Jifei0
    ├─ 时间到且未受击 ──> Jifei1
    └─ 再次受击 ────────> Jifei1

AirborneHurt + Jifei1
    ├─ 时间到且未受击 ──> Jifei2
    └─ 再次受击 ────────> Jifei1

AirborneHurt + Jifei2
    ├─ 时间到且未受击 ──> Jifei3
    └─ 再次受击 ────────> Jifei1

AirborneHurt + Jifei3
    ├─ 再次受击 ────────> Jifei1
    └─ 落地 ────────────> 二次弹地判断

二次弹地判断
    ├─ 有机会且累计伤害未达到阈值 ──> AirborneHurt + Jifei0
    └─ 否则 ──────────────────────> Knockdown

Knockdown ── 倒地时间结束 ──> Getup
Getup ── 起身动作结束 ──> Idle / Run / Attack
        但 InvincibilityRemainingSeconds 仍可能大于 0。

Alive + CurrentHealth <= 0 ──> Dead
```

`Dead` 可以从地面受击、空中受击、倒地或起身前后的任意存活状态进入。进入 `Dead` 后，死亡规则优先于所有其他转移；已有的空中运动可以继续到落地，但不能再次进入弹地、倒地恢复或起身流程。

### 20.4 全局战斗配置字段

击飞表现阶段时间是全局战斗配置，不放到角色配置。字段名和当前占位默认值固定如下，后续可以在 Unity 中调整：

```text
Jifei0DurationSeconds = 0.10f
Jifei1DurationSeconds = 0.12f
Jifei2DurationSeconds = 0.16f
```

`jifei3` 没有持续时间字段，未再次受击时持续到落地。三个时间应限制为不小于 `0` 的有限数值；非法配置按 `0` 处理并记录配置错误。

二次弹地和起身也采用全局战斗配置，当前先使用以下默认值：

```text
InitialAirborneBounceCharges = 1
AirborneHitRefreshCharges = 1
AirborneBounceDamageThreshold = 100f
KnockdownDurationSeconds = 0.80f
GetupDurationSeconds = 0.60f
GetupInvincibilityDurationSeconds = 1.00f
```

这些数值只是可运行的初始值，不代表最终手感。累计受击伤害在角色完成起身并重新获得操控权时清零；达到 `AirborneBounceDamageThreshold` 时立即清除弹地机会。没有可用机会时直接进入 `Knockdown`，不存在“二次弹地失败”状态。

### 20.5 三类受击配置

每个攻击窗口不再只提供一套不区分目标状态的击飞参数，而是为目标状态提供不同反应配置：

```text
GroundReactionDefinition
    普通站立地面目标使用。

AirborneReactionDefinition
    空中受击目标使用。

KnockdownReactionDefinition
    倒地目标被扫地攻击命中时使用。
```

每类反应配置可以共用以下基础字段，具体是否启用由目标状态和攻击属性决定：

```text
Damage = 0f
HitStunSeconds = 0f
KnockbackDistanceX = 0f
KnockbackDistanceZ = 0f
KnockbackDurationSeconds = 0f
LaunchVelocityY = 0f
```

攻击窗口增加：

```text
IsSweepAttack = false
```

命中选择规则固定为：

```text
普通 Grounded 目标 -> GroundReactionDefinition
Airborne 目标      -> AirborneReactionDefinition
Knockdown 目标     -> 仅 IsSweepAttack == true 时使用 KnockdownReactionDefinition
Knockdown 目标     -> 非扫地攻击只扣 Damage，不改变状态和倒地计时
Getup 且无敌       -> 命中无效，不扣血
Dead               -> 命中无效，不扣血
```

空中再次受击时，`LaunchVelocityY` 是新的完整垂直速度输入：即使为 `0`，也表示清空旧的垂直速度；命中瞬间不修改 `PositionY`。X、Z、Y 的受击运动都采用新命中结果替换旧受击运动，不进行多次攻击位移叠加。

### 20.6 相杀和未来反馈事件

目前不会出现“同一目标同一 Tick 被多个不同攻击命中”的业务场景，因此暂不设计多个受击位移之间的优先级或排序。这个问题应在真正出现多攻击者、多个攻击框或范围技能时再定义；伤害全部结算的相杀规则已经确定。

相杀的当前流程仍固定为：

```text
双方推进本 Tick
    -> 收集双方全部有效命中
    -> 统一应用所有伤害
    -> 分别应用双方受击和攻击打断
    -> 输出本 Tick 结果
```

未来加入死亡事件、伤害飘字和音效时，不应让 `CharacterReactionLogic` 直接调用 UI、音频或特效对象。推荐扩展 `BattleTickResult`，让它同时输出一次性业务反馈事件：

```text
BattleTickResult
    HitEvents
    FeedbackEvents
        DamageApplied
        CharacterDied
        ReactionStarted
        KnockdownStarted
```

`BattleSceneController` 或专门的表现编排模块消费这些事件，再分发给 `BattleHUD`、飘字视图、Animator 和音频表现。`BattleState` 负责持续状态，`FeedbackEvents` 负责一次性事件，两者不能混用。

### 20.7 当前模型是否适合本项目

适合。当前项目的状态数量已经超过单一 `ActionState` 能清晰表达的范围，但还没有大到需要完整的通用状态框架。三个主维度能够解决当前最关键的区别：

- `Attack + Airborne` 表示自身攻击造成的升空；
- `AirborneHurt + Jifei0~3` 表示被攻击后的空中受击表现；
- `Grounded + Knockdown` 表示高度为零但不能当作站立处理；
- `Getup + InvincibilityRemainingSeconds` 表示起身动作和起身后的持续无敌；
- `Dead` 覆盖所有生存状态，但保留表现所需的运动信息。

同时，组合不是自由组合。应由业务层提供合法转移函数或转移表，集中规定哪些组合可以出现、是否允许输入、命中后选择哪一类反应。这样既避免单一枚举不断膨胀，也避免任意组合导致状态含义不清。

### 20.8 商业游戏通常如何实现

商业项目通常不会把所有规则塞进一个巨大的 `switch`，但也不是所有项目都会为每个状态创建一个类。常见做法是几个机制组合：

```text
分层或层级状态机：动作、移动/空间、受击、生命状态分别管理
数据驱动的攻击定义：伤害、窗口、位移、反应类型和打断等级来自数据
标签或优先级：Sweep、SuperArmor、Invincible、Airborne 等作为规则标签
固定 Tick 模拟：业务状态先更新，Animator 只消费结果
一次性事件流：伤害、死亡、受击和音效触发通过事件输出
```

动作游戏或格斗游戏还会特别重视确定性：命中判断、速度积分和状态转换不能依赖 Animator 播放时间；联网格斗游戏则可能进一步使用固定时间步、状态快照、输入缓存和回滚模拟。

我们的实现与商业做法的共同点是：

- 业务逻辑决定命中、伤害、位移、输入权限和状态转换；
- 配置决定攻击窗口、受击结果和表现映射；
- 表现层读取状态并驱动 Animator；
- 事件用于表达死亡、飘字和音效等一次性反馈；
- 逻辑时间与 Animator 时间分离。

区别在于当前项目规模更小：

- 目前只有 `BattleSession` 编排两个角色，没有完整的多角色战斗世界；
- 目前用 `CharacterBattleLogic` 协调移动、攻击和受击，商业项目可能会进一步拆成动作状态机、反应状态机和效果系统；
- 目前 `BattleState` 是公开可写数据，商业项目通常会使用不可变快照或明确的只读视图；
- 目前没有技能霸体、网络回滚、复杂状态标签和多目标结算；
- 目前允许简单的 `enum + switch` 或集中转移逻辑，商业项目会在复杂度足够高时引入层级状态机、数据表或规则图。

因此我们不是在复制商业项目的全部基础设施，而是在采用相同的核心原则，并按当前复杂度保留较小的实现。等状态数量、攻击类型或角色数量显著增长，再提取更深的受击状态模块、只读状态快照和事件流模块；现在提前引入完整通用框架会增加接口成本，不能直接解决当前规则问题。

## 21. 设计结论

状态机设计现在可以视为完整：

```text
动作维度区分 Idle / Run / Attack
空间维度区分 Grounded / Airborne
受击维度区分 GroundHurt / AirborneHurt / Knockdown / Getup
空中受击表现区分 jifei0 / jifei1 / jifei2 / jifei3
无敌作为独立计时效果
死亡作为终止覆盖层
```

实现顺序应为：修正 `VelocityY` 的瞬时速度语义，增加合法状态与输入权限，再实现空中四阶段、落地弹地、倒地扫地、起身无敌和死亡覆盖层。每一步都通过业务测试后再接入 Animator 和 Unity 场景验证。
