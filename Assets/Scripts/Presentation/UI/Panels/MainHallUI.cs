using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
using Infrastructure.EventSystem;
using Infrastructure.Common;
using Data.CommonData;
using Applications.PlayerAsset;

namespace Presentation.UI
{
    /// <summary>
    /// 主大厅主界面
    /// 常驻主界面：背景展示、功能入口分发、顶部资源信息展示
    /// 纯表现零业务逻辑，所有操作通过事件总线派发
    /// </summary>
    public class MainHallUI : UIBase
    {
        [Header("背景组件")]
        [SerializeField] private VideoPlayer _bgVideo;

        [Header("顶部信息栏")]
        //这有啥用？
        [SerializeField] private Image _headIcon;
        [SerializeField] private TMP_Text _playerNameText;
        [SerializeField] private TMP_Text _moneyNumText;
        [SerializeField] private Button _addMoneyBtn;
        [SerializeField] private Button _setButton;

        [Header("功能按钮")]
        [SerializeField] private Button _startMatchBtn;
        [SerializeField] private Button _friendBtn;
        [SerializeField] private Button _characterBtn;
        [SerializeField] private Button _bagBtn;
        [SerializeField] private Button _gachaBtn;

        // 交互状态锁
        private bool _isInteractable;

        protected override void Awake()
        {
            base.Awake();

            // 顶部按钮绑定
            _addMoneyBtn.onClick.AddListener(OnAddMoneyClick);
            _setButton.onClick.AddListener(OnSetClick);

            // 功能按钮绑定
            _startMatchBtn.onClick.AddListener(OnStartMatchClick);
            _friendBtn.onClick.AddListener(OnFriendClick);
            _characterBtn.onClick.AddListener(OnCharacterClick);
            _bagBtn.onClick.AddListener(OnBagClick);
            _gachaBtn.onClick.AddListener(OnGachaClick);
        }

        protected override void OnOpen(IProcedureContext context)
        {
            base.OnOpen(context);

            EventBus.Subscribe<PlayerAssetGoldChangedEvent>(this, OnGoldChanged);
            EventBus.Subscribe<PlayerAssetGoldChangeFailedEvent>(this, OnGoldChangeFailed);
            EventBus.Subscribe<PlayerAssetGachaCompletedEvent>(
                this,
                OnGachaCompleted);
            PlayerAssetStore store = PlayerAssetController.Instance.Store;
            if (_moneyNumText != null && store.IsLoaded)
            {
                _moneyNumText.text = store.Gold.ToString();
            }

            // 订阅玩家信息更新事件
            //在这里订阅吗？
            //EventBus.Subscribe<PlayerInfoUpdateEvent>(this, OnPlayerInfoUpdate);

            // 重置交互状态
            _isInteractable = true;

            // 播放背景视频
            if (_bgVideo != null)
            {
                _bgVideo.isLooping = true;
                _bgVideo.Play();
            }

            LogInfo("主大厅界面打开完成");
        }

        #region 按钮点击处理
        /// <summary>
        /// 金币加号按钮
        /// </summary>
        private void OnAddMoneyClick()
        {
            if (!_isInteractable) return;
            LogInfo("点击获取金币");
            if (!PlayerAssetController.Instance.RequestAddGold())
            {
                UIManager.Instance.ShowToast("暂时无法获取金币");
            }
        }

        /// <summary>
        /// 设置按钮
        /// </summary>
        private void OnSetClick()
        {
            if (!_isInteractable) return;
            LogInfo("点击设置");
            UIManager.Instance.ShowToast("设置功能开发中");
        }

        /// <summary>
        /// 开始匹配
        /// </summary>
        private void OnStartMatchClick()
        {
            if (!_isInteractable) return;
            LogInfo("点击开始匹配");
            UIManager.Instance.OpenPopupUI<MatchUI>();
            // 发布匹配请求事件，业务层处理
        }

        /// <summary>
        /// 好友按钮
        /// </summary>
        private void OnFriendClick()
        {
            if (!_isInteractable) return;
            LogInfo("点击好友");
            UIManager.Instance.ShowToast("好友功能开发中");
        }

        /// <summary>
        /// 角色按钮
        /// </summary>
        private void OnCharacterClick()
        {
            if (!_isInteractable) return;
            LogInfo("点击角色");
            UIManager.Instance.OpenFullScreenUI<CharacterUI>();
        }

        /// <summary>
        /// 背包按钮
        /// </summary>
        private void OnBagClick()
        {
            if (!_isInteractable) return;
            LogInfo("点击背包");
            UIManager.Instance.OpenFullScreenUI<BagUI>();
        }

        /// <summary>
        /// 抽卡按钮
        /// </summary>
        private void OnGachaClick()
        {
            if (!_isInteractable) return;
            UIManager.Instance.OpenFullScreenUI<GachaUI>();
        }
        #endregion

        #region 事件响应
        private void OnGoldChanged(PlayerAssetGoldChangedEvent evt)
        {
            if (_moneyNumText != null)
            {
                _moneyNumText.text = evt.Gold.ToString();
            }

            UIManager.Instance.ShowToast("金币已更新");
        }

        private void OnGachaCompleted(PlayerAssetGachaCompletedEvent evt)
        {
            if (_moneyNumText != null)
            {
                _moneyNumText.text = evt.Gold.ToString();
            }
        }

        private void OnGoldChangeFailed(PlayerAssetGoldChangeFailedEvent evt)
        {
            UIManager.Instance.ShowToast(
                string.IsNullOrWhiteSpace(evt.ErrorMessage)
                    ? "获取金币失败"
                    : evt.ErrorMessage);
        }
        //还不存在这个事件
        /*
        private void OnPlayerInfoUpdate(PlayerInfoUpdateEvent evt)
        {
            _playerNameText.text = evt.PlayerName;
            _moneyNumText.text = evt.Gold.ToString();
            // 头像、等级后续有数据再扩展
        }
        */
        
        #endregion

        protected override void OnClose()
        {
            base.OnClose();

            // 停止背景视频
            if (_bgVideo != null)
            {
                _bgVideo.Stop();
            }

            _isInteractable = false;

            LogInfo("主大厅界面关闭完成");
        }
    }
}
