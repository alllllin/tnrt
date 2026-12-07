# 战斗模块架构风险记录

本文只记录当前已经观察到、但暂时不立即重构的耦合风险。

- `CharacterBattleLogic` 不再是 `BattleState` 的唯一实际写入者；当加入起身、无敌、死亡等状态，或出现状态互相覆盖时，需要重点统一状态写入职责。
- `CharacterReactionLogic` 正在变得过重；当起身、扫地、无敌和死亡逻辑继续加入，或测试难以隔离时，需要评估拆分内部模块。
- `AirborneReactionRuleDefinition` 已包含倒地规则；当继续加入起身和恢复规则时，需要改为更宽泛的反应规则定义或拆分配置定义。
- `BattleState` 字段公开可写；当表现层出现误写，或读取者继续增加导致契约难以维护时，需要提供只读状态接口或快照。
- `BattleConfigAssembler` 同时连接 Data 与 Business；当前它承担组合职责是合理的，若开始承载战斗规则或场景流程，应收缩其职责。
- `CharacterView`、`BattleHUD` 直接读取 `BattleState` 是当前约定的只读 seam；若出现表现层反向修改业务状态，需要立即修正依赖方向。
- `BattleSession` 的 `_registeredHitKeys` 会随整场战斗持续增长；当战斗时长或攻击实例数量明显增加时，需要按攻击实例或时间窗口清理。
- `docs` 中部分历史描述与当前源码状态枚举不一致；每次状态模型调整后应同步整理，避免文档成为后续实现的误导来源。
