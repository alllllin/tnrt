using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Infrastructure.EventSystem;
using Infrastructure.Common;
using Data.CommonData;

namespace Presentation.UI
{
    /// <summary>
    /// 匹配中弹窗
    /// 轻量化透明弹窗：加载动画、计时展示、取消操作
    /// 纯表现层，所有业务请求通过事件总线派发
    /// </summary>
    public class MatchUI : UIBase
    {
        [Header("匹配组件")]
        [SerializeField] private Transform _loadingIcon;
        [SerializeField] private TMP_Text _timeText;
        [SerializeField] private Button _cancelBtn;

        // 本地计时与交互状态
        private float _matchTime;
        private bool _isInteractable;
        public override bool IsPopupMaskClickable => false;
        protected override void Awake()
        {
            base.Awake();
            _cancelBtn.onClick.AddListener(OnCancelClick);
        }

        protected override void OnOpen(IProcedureContext context)
        {
            base.OnOpen(context);

            // 订阅匹配结果事件
            EventBus.Subscribe<MatchResultEvent>(this, OnMatchResult);
            // 重置初始状态
            _matchTime = 0f;
            _isInteractable = true;
            _timeText.text = "0s";

            // 弹窗打开即发起匹配请求
            EventBus.Publish(new MatchStartRequestEvent());

            LogInfo("匹配弹窗打开，已发起匹配请求");
        }

        private void Update()
        {
            if (!IsOpened) return;

            // 加载图标匀速旋转
            if (_loadingIcon != null)
            {
                _loadingIcon.Rotate(0, 0, -180f * Time.deltaTime);
            }

            // 本地计时累加
            //time的使用，deltatime不是现实时间。
            _matchTime += Time.unscaledDeltaTime;
            if (_timeText != null)
            {
                _timeText.text = $"{Mathf.FloorToInt(_matchTime)}s";
            }
        }

        #region 交互处理
        /// <summary>
        /// 取消按钮点击
        /// </summary>
        private void OnCancelClick()
        {
            if (!_isInteractable) return;

            _isInteractable = false;
            LogInfo("点击取消匹配");

            // 发布取消匹配请求
            EventBus.Publish(new MatchCancelRequestEvent());

            // 关闭自身弹窗
            UIManager.Instance.CloseTopPopupUI();
        }

        /// <summary>
        /// 匹配结果事件响应
        /// </summary>
        private void OnMatchResult(MatchResultEvent evt)
        {
            if (evt.IsSuccess)
            {
                LogInfo("匹配成功");
                UIManager.Instance.ShowToast("匹配成功");

                // 先关闭匹配弹窗，再显示战斗加载页，避免加载页覆盖弹窗关闭过程。
                UIManager.Instance.CloseTopPopupUI();
                EventBus.Publish(new BattleLoadingRequestedEvent());
                return;
            }
            else
            {
                LogWarning($"匹配失败：{evt.ErrorMsg}");
                UIManager.Instance.ShowToast(evt.ErrorMsg);
            }
            // 匹配结束，关闭弹窗
            UIManager.Instance.CloseTopPopupUI();
        }
        #endregion

        protected override void OnClose()
        {
            base.OnClose();

            // 重置状态
            _matchTime = 0f;
            _isInteractable = false;

            LogInfo("匹配弹窗关闭");
        }
    }
}
