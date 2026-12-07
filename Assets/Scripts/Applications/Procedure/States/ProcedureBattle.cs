using Infrastructure.Common;
using Infrastructure.EventSystem;
using Data.CommonData;
using Applications.Battle;

namespace Applications.Procedure
{
    /// <summary>
    /// 战斗流程状态
    /// 负责战斗阶段的宏观流程调度
    /// 纯调度零业务逻辑，不介入具体战斗玩法、伤害计算等逻辑
    /// </summary>
    public class ProcedureBattle : ProcedureBase
    {

        private BattleContext _battleContext;
        private bool _returnToMainHallRequested;
        private bool _isReturningToMainHall;

        public BattleContext CurrentBattleContext => _battleContext;
        /// <summary>
        /// 当前状态的类型标识
        /// </summary>
        public override ProcedureType StateType => ProcedureType.Battle;

        /// <summary>
        /// 进入战斗状态
        /// </summary>
        public override void OnEnter(IProcedureContext context)
        {
            base.OnEnter(context);
             _battleContext = context as BattleContext;
             if (_battleContext == null)
            {
                LogUtils.Error("[ProcedureBattle] 进入战斗失败：BattleContext 为空或类型错误。");
                return;
            }
            LogUtils.Info($"[ProcedureBattle] 进入战斗，玩家角色: {_battleContext.PlayerCharacterId}，" + $"对手角色: {_battleContext.OpponentCharacterId}");

            // TODO：后续接入战斗模块后，启用对应事件订阅
            _returnToMainHallRequested = false;
            _isReturningToMainHall = false;
            EventBus.Subscribe<BattleResultBackToMainHallRequestEvent>(
                this,
                OnBattleResultBackToMainHallRequested);

            // EventBus.Subscribe<BattleEndEvent>(OnBattleEnd);
        }

        /// <summary>
        /// 战斗状态帧更新
        /// </summary>
        public override void OnUpdate(float deltaTime)
        {
            base.OnUpdate(deltaTime);

            if (!_returnToMainHallRequested || _isReturningToMainHall)
            {
                return;
            }

            if (ProcedureManager.Instance == null)
            {
                LogUtils.Error(
                    "[ProcedureBattle] ProcedureManager 未初始化，无法返回主菜单。");
                return;
            }

            _isReturningToMainHall = true;
            _returnToMainHallRequested = false;

            // 在流程自己的更新阶段执行切换，避免在事件回调中同步切换流程。
            ProcedureManager.Instance.ChangeState(ProcedureType.MainHall);
        }

        /// <summary>
        /// 退出战斗状态
        /// </summary>
        public override void OnExit()
        {
            EventBus.Unsubscribe<BattleResultBackToMainHallRequestEvent>(
                this,
                OnBattleResultBackToMainHallRequested);
            _returnToMainHallRequested = false;
            _isReturningToMainHall = false;
            _battleContext = null;
            // TODO：与订阅一一对应注销，必须成对出现
            // EventBus.Unsubscribe<BattleEndEvent>(OnBattleEnd);

            base.OnExit();
            LogUtils.Info("[ProcedureBattle] 退出战斗状态");
        }

        /// <summary>
        /// 战斗结束事件回调
        /// 后续接入战斗模块后启用
        /// </summary>
        private void OnBattleResultBackToMainHallRequested(
            BattleResultBackToMainHallRequestEvent evt)
        {
            if (ProcedureManager.Instance == null
                || !ProcedureManager.Instance.IsInState(ProcedureType.Battle))
            {
                return;
            }

            _returnToMainHallRequested = true;
        }

        private void OnBattleEnd(IProcedureContext Context)
        {
            //说了不需要settlement的状态了。
            //ProcedureManager.Instance.ChangeState(ProcedureType.Settlement, settlementContext);
        }
    }
}
