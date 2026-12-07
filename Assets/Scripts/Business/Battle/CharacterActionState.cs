namespace Business.Battle
{
    /// <summary>
    /// 角色当前正在执行的主要动作状态。
    /// </summary>
    public enum CharacterActionState
    {
        Idle,
        Run,
        Attack
    }

    /// <summary>
    /// 角色当前所处的空间状态，与动作状态相互独立。
    /// </summary>
    public enum CharacterBodyState
    {
        Grounded,
        Airborne
    }

    /// <summary>
    /// 角色的生命状态，与动作、空间和受击反应状态相互独立。
    /// </summary>
    public enum CharacterLifeState
    {
        Alive,
        Dead
    }

    /// <summary>
    /// 角色当前的受击反应状态。
    /// </summary>
    public enum CharacterReactionState
    {
        None,

        // 当前阶段实现地面受击和基础击飞。
        Hurt,

        // 空中受击落地后进入倒地，后续由起身逻辑离开该状态。
        Knockdown,

        // 起身期间锁定输入，起身结束后才恢复 Idle / Run / Attack。
        Getup
    }

    /// <summary>
    /// 空中受击时的表现阶段。Jifei3 会持续到角色落地。
    /// </summary>
    public enum AirborneHurtPhase
    {
        None,
        Jifei0,
        Jifei1,
        Jifei2,
        Jifei3
    }
}
