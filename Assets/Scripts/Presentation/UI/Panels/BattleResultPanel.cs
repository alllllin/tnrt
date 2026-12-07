using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Applications.Battle;
using Data.CommonData;
using Infrastructure.EventSystem;

namespace Presentation.UI
{
    /// <summary>
    /// 战斗结算全屏页面。
    /// 只负责显示战斗结果和转发玩家点击，不负责流程切换。
    /// </summary>
    public sealed class BattleResultPanel : UIBase
    {
        [Header("结算页面组件")]
        [SerializeField] private TMP_Text resultText;
        [SerializeField] private Button clickArea;

        private bool _hasSubmittedRequest;

        protected override void Awake()
        {
            base.Awake();

            if (clickArea != null)
            {
                clickArea.onClick.AddListener(OnClickAreaClicked);
            }
        }

        protected override void OnOpen(IProcedureContext context)
        {
            base.OnOpen(context);

            _hasSubmittedRequest = false;

            if (resultText != null)
            {
                resultText.text = string.Empty;
            }
        }

        /// <summary>
        /// 由 BattleSceneController 在页面打开后注入最终战斗结果。
        /// </summary>
        public void BindOutcome(BattleOutcome outcome)
        {
            if (resultText == null)
            {
                return;
            }

            switch (outcome)
            {
                case BattleOutcome.PlayerWin:
                    resultText.text = "玩家胜利";
                    break;

                case BattleOutcome.OpponentWin:
                    resultText.text = "对手胜利";
                    break;

                case BattleOutcome.Draw:
                    resultText.text = "平局";
                    break;

                default:
                    resultText.text = string.Empty;
                    break;
            }
        }

        private void OnClickAreaClicked()
        {
            if (_hasSubmittedRequest)
            {
                return;
            }

            _hasSubmittedRequest = true;

            // UI 只发布请求，不直接调用 ProcedureManager。
            EventBus.Publish(new BattleResultBackToMainHallRequestEvent());

            // 关闭当前结算页，BattleHUD 会在主菜单切换时统一清理。
            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseTopFullScreenUI();
            }
        }

        protected override void OnClose()
        {
            base.OnClose();
            _hasSubmittedRequest = false;
        }
    }
}
