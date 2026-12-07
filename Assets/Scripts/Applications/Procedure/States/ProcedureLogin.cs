using Infrastructure.Common;
using Infrastructure.EventSystem;
using Data.CommonData;

namespace Applications.Procedure
{
    /// <summary>
    /// 登录注册流程状态
    /// 负责登录注册阶段的宏观流程调度
    /// 纯调度零业务实现，不介入具体账号校验、登录逻辑
    /// </summary>
    public class ProcedureLogin : ProcedureBase
    {
        /// <summary>
        /// 当前状态的类型标识
        /// </summary>
        public override ProcedureType StateType => ProcedureType.Login;

        /// <summary>
        /// 进入登录状态
        /// </summary>
        public override void OnEnter(IProcedureContext context)
        {
            base.OnEnter(context);
            LogUtils.Info("[ProcedureLogin] 进入登录状态");

            // TODO：后续接入登录模块后，启用对应事件订阅
            // EventBus.Subscribe<LoginSuccessEvent>(OnLoginSuccess);
        }

        /// <summary>
        /// 登录状态帧更新
        /// </summary>
        public override void OnUpdate(float deltaTime)
        {
            base.OnUpdate(deltaTime);
        }

        /// <summary>
        /// 退出登录状态
        /// </summary>
        public override void OnExit()
        {
            // TODO：与订阅一一对应注销，必须成对出现
            // EventBus.Unsubscribe<LoginSuccessEvent>(OnLoginSuccess);

            base.OnExit();
            LogUtils.Info("[ProcedureLogin] 退出登录状态");
        }

        /// <summary>
        /// 登录成功事件回调
        /// 账号校验通过后触发，跳转至主大厅状态
        /// 后续接入登录模块后启用
        /// </summary>
        private void OnLoginSuccess()
        {
            ProcedureManager.Instance.ChangeState(ProcedureType.MainHall);
        }
    }
}