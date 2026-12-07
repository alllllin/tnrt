using Infrastructure.Common;
using Infrastructure.EventSystem;
using Data.CommonData;

namespace Applications.Procedure
{
    /// <summary>
    /// 战斗结算流程状态
    /// 负责战斗结算阶段的宏观流程调度
    /// 纯调度零业务逻辑，不介入结算数据计算、UI展示
    /// </summary>
    public class ProcedureSettlement : ProcedureBase
    {
        /// <summary>
        /// 当前状态的类型标识
        /// </summary>
        public override ProcedureType StateType => ProcedureType.Settlement;

        /// <summary>
        /// 进入结算状态
        /// </summary>
        public override void OnEnter(IProcedureContext context)
        {
            base.OnEnter(context);
            LogUtils.Info("[ProcedureSettlement] 进入结算状态");

            // TODO：后续接入UI模块后，启用对应事件订阅
            // EventBus.Subscribe<SettlementBackToHallEvent>(OnBackToMainHall);
            // EventBus.Subscribe<SettlementRematchEvent>(OnRematch);
        }

        /// <summary>
        /// 结算状态帧更新
        /// </summary>
        public override void OnUpdate(float deltaTime)
        {
            base.OnUpdate(deltaTime);
        }

        /// <summary>
        /// 退出结算状态
        /// </summary>
        public override void OnExit()
        {
            // TODO：与订阅一一对应注销，必须成对出现
            // EventBus.Unsubscribe<SettlementBackToHallEvent>(OnBackToMainHall);
            // EventBus.Unsubscribe<SettlementRematchEvent>(OnRematch);

            base.OnExit();
            LogUtils.Info("[ProcedureSettlement] 退出结算状态");
        }

        /// <summary>
        /// 返回大厅事件回调
        /// 玩家点击返回大厅时触发，跳转至主大厅状态
        /// 后续接入UI模块后启用
        /// </summary>
        private void OnBackToMainHall()
        {
            ProcedureManager.Instance.ChangeState(ProcedureType.MainHall);
        }

        /// <summary>
        /// 再来一局事件回调
        /// 玩家点击再来一局时触发，重新进入战斗状态
        /// 后续接入UI模块后启用
        /// </summary>
        private void OnRematch()
        {
            ProcedureManager.Instance.ChangeState(ProcedureType.Battle, CurrentContext);
        }
    }
}