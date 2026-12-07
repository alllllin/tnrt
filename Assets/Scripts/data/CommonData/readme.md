# 通用数据定义集

## 职责
存放所有模块共用的纯数据结构定义，包括：
- 事件数据结构（如 CharacterDamagedEvent）
- 通用枚举（如 ItemType、GameState）
- 跨模块传递的数据载体（如 CharacterInfo、ItemInfo）

## 规则
- 只有字段，没有方法
- 不依赖任何业务模块
- 不包含任何 Unity 组件引用（纯数据）

## 当前状态
加入了场景加载事件、