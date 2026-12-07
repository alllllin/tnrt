namespace Business.Battle
{
    /// <summary>
    /// 战斗输入意图 - 业务层数据契约
    /// 职责：统一描述玩家的战斗输入意图，是输入层和逻辑层的唯一交互协议
    /// 扩展：后续加攻击、技能、闪避，直接新增字段即可
    /// </summary>
    public struct BattleInput
    {
        // 移动意图：-1~1 的轴值，0 表示无输入
        public float moveDirX;
        public float moveDirZ;

        /// <summary>
        /// 攻击键是否在本次逻辑 Tick 前按下。
        /// 这是一次性事件，不是持续按住状态。
        /// </summary>
        public bool attackPressed;

        /// <summary>
        /// 替身按键是否在本次逻辑 Tick 前按下。
        /// 这是一次性意图，不是持续按住状态。
        /// </summary>
        public bool substitutePressed;

        /// <summary>
        /// 攻击键按下瞬间的水平输入。
        ///
        /// 大于 0：下一段攻击向右。
        /// 小于 0：下一段攻击向左。
        /// 等于 0：保持当前朝向。
        /// </summary>
        public float attackDirectionX;
    }
}
