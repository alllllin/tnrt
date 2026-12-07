using System;

namespace Presentation.BattlePresentation
{
    /// <summary>
    /// 角色 Animator 状态映射。
    /// 只保存表现名称，不负责播放动画。
    /// </summary>
    public sealed class CharacterAnimationDefinition
    {
        public string IdleStateName = "Idle";
        public string RunStateName = "Run";

        // 角色倒地时使用的 Animator 状态名。
        public string KnockdownStateName = "Knockdown";

        // 角色起身时使用的 Animator 状态名。
        public string GetupStateName = "Getup";

        // 顺序与角色攻击段一致。
        public string[] AttackStateNames = Array.Empty<string>();

        // 四个地面受击表现变体。
        public string[] GroundHurtStateNames = Array.Empty<string>();

        // 顺序固定为 Jifei0、Jifei1、Jifei2、Jifei3。
        public string[] AirborneHurtStateNames = Array.Empty<string>();
    }
}
