# CharacterAnimationDefinition 设计说明

## 1. 文档目的

本文记录角色战斗数据与 Animator 表现映射的边界，以及将表现字段从 `Business.Battle.CharacterDefinition` 中拆出的迁移方案。

本次整理不改变战斗规则，不改变命中判定，不改变 `BattleState` 的职责，也不修改配置模块的加载流程。目标是让业务层只决定角色发生了什么，表现层只决定这些结果如何显示。

## 2. 当前问题

当前 `CharacterDefinition` 位于 `Business.Battle`，但同时保存了以下 Animator 状态名：

```text
IdleAnimatorStateName
RunAnimatorStateName
GroundHurtAnimatorStateNames
AirborneHurtAnimatorStateNames
```

`AttackDefinition` 也保存了 `AnimatorStateName`。

这些字段没有直接引用 `UnityEngine.Animator`，所以不会造成程序集循环依赖，但它们仍然让业务运行时模型知道了 Animator 的命名规则。未来加入倒地、起身、死亡等表现后，业务定义会继续增加表现字段，职责边界会越来越模糊。

## 3. 最终职责划分

```text
BattleCharacterConfig
    原始配置数据，可以同时包含战斗字段和表现字段

BattleConfigAssembler
    查询配置、校验配置，并拆分成两个运行时定义

CharacterDefinition
    业务数据：血量、受击框、攻击规则、伤害、受击位移

CharacterAnimationDefinition
    表现数据：Idle、Run、Attack、GroundHurt、Jifei0~3 等 Animator 名称

BattleSession
    只接收 CharacterDefinition，执行战斗逻辑

CharacterView
    接收 BattleState 和 CharacterAnimationDefinition，播放 Animator
```

依赖方向保持为：

```text
Presentation -> Applications -> Business
Presentation -> Business.Battle.BattleState（只读）
Business -> 不依赖 Animator、SpriteRenderer、UI 或场景对象
```

表现层引用业务层的 `BattleState` 仍然是合理的。真正需要避免的是业务层反向引用表现层，或者业务运行时定义持有 Animator 规则。

## 4. `CharacterAnimationDefinition` 的内容

建议新增纯 C# 类型：

```csharp
public sealed class CharacterAnimationDefinition
{
    public string IdleStateName = "Idle";
    public string RunStateName = "Run";
    public string[] AttackStateNames = Array.Empty<string>();
    public string[] GroundHurtStateNames = Array.Empty<string>();
    public string[] AirborneHurtStateNames = Array.Empty<string>();
}
```

它可以放在：

```text
Assets/Scripts/Presentation/BattlePresentation/CharacterAnimationDefinition.cs
```

它不应包含 `Animator`、`MonoBehaviour` 或 `SpriteRenderer`。这样它只是表现映射数据，具体播放仍由 `CharacterView` 负责。

## 5. 字段迁移规则

### 5.1 保留在原始配置中的字段

`BattleCharacterConfig` 属于 Data 层的原始配置模型，当前可以继续保留：

```text
IdleAnimatorStateName
RunAnimatorStateName
GroundHurtAnimatorStateNames
AirborneHurtAnimatorStateNames
BattleAttackConfig.AnimatorStateName
```

配置表可以同时描述战斗数据和表现数据，这是配置格式的便利，不等于业务层必须持有这些字段。

### 5.2 从业务定义移出的字段

从 `CharacterDefinition` 移除：

```text
IdleAnimatorStateName
RunAnimatorStateName
GroundHurtAnimatorStateNames
AirborneHurtAnimatorStateNames
```

从 `AttackDefinition` 移除：

```text
AnimatorStateName
```

攻击的业务定义仍保留攻击持续时间、连招窗口、伤害窗口和攻击位移。Animator 状态名称由 `CharacterAnimationDefinition.AttackStateNames` 按攻击顺序保存。

## 6. 组装方式

`BattleConfigAssembler` 是拆分边界：

```text
BattleCharacterConfig
    -> CharacterDefinition
    -> CharacterAnimationDefinition
```

`BattleSceneController` 将两者分别传给不同的消费者：

```text
CharacterDefinition
    -> BattleSession

CharacterAnimationDefinition
    -> CharacterView.BindState
```

不要让 `CharacterView` 再次访问 `ConfigManager`，也不要让 `BattleSession` 接收动画定义。

## 7. 迁移顺序

为了降低风险，采用以下顺序：

1. 新增 `CharacterAnimationDefinition`，先不删除旧字段。
2. 组装器同时生成业务定义和动画定义。
3. 修改 `CharacterView.BindState` 使用动画定义。
4. 修改 `BattleSceneController` 传递两个定义。
5. 确认正式配置和临时测试角色都能播放 Idle、Run、Attack、GroundHurt 和 Jifei0~3。
6. 删除 `CharacterDefinition` 和 `AttackDefinition` 中已经没有消费者的 Animator 字段。
7. 更新业务测试，确保测试只构造战斗字段，不需要填写 Animator 名称。

每一步都应先通过 C# 编译和业务测试，再进行 Unity 场景验证。

## 8. 与空中受击落地闭环的关系

动画数据边界整理完成后，下一项业务工作是闭合：

```text
AirborneHurt
    -> PositionY 到达 0
    -> 清零 VelocityY
    -> 判断二次弹地
    -> AirborneHurt + Jifei0 或 Knockdown
```

落地判定和二次弹地属于 `CharacterReactionLogic`，不是 `CharacterView` 的职责。`CharacterView` 只读取状态：

```text
AirborneHurtPhase = Jifei0~Jifei3
BodyState = Airborne / Grounded
ReactionState = 当前受击反应
```

落地是业务状态转换，不需要为了驱动 Animator 而增加表现层事件。只有伤害飘字、音效、特效或震屏等一次性反馈，才需要考虑加入 `BattleTickResult` 或独立反馈事件。

## 9. 验收标准

动画边界整理完成后：

- `Business.Battle` 不再保存 Animator 状态名称；
- `BattleSession` 不依赖动画定义；
- `CharacterView` 不查询配置模块；
- 攻击和受击业务测试不需要 Unity 类型；
- Animator 状态名称变化只影响表现定义和组装代码；
- `Jifei0~3` 的播放仍由 `BattleState.CurrentAirborneHurtPhase` 驱动；
- 连续受击时仍能通过 `ReactionInstanceId` 重播受击表现。

落地闭环完成后还应满足：

- 空中运动穿越地面时 `PositionY` 被修正为 `0`；
- 落地时 `VelocityY` 被清零；
- 落地不会直接恢复 `Idle`；
- 有弹地机会且未达到累计伤害阈值时重新进入 `Jifei0`；
- 没有弹地机会时进入 `Knockdown`；
- 水平击退计时器与僵直计时器继续保持独立。

## 10. 当前不做的内容

本次整理暂不实现：

- 配置模块重构；
- Animator Controller 自动创建；
- `Getup` 和起身无敌；
- `Dead`；
- 扫地攻击；
- 伤害飘字、音效和死亡事件。

这些内容应在动画数据边界稳定、空中受击到落地的业务闭环通过测试后继续实现。
