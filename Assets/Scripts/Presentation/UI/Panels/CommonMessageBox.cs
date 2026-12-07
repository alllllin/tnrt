using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Infrastructure.Common;
using Data.CommonData;

namespace Presentation.UI {
/// <summary>
/// 通用确认弹窗
/// 全局复用，支持动态配置标题、内容、按钮文字与回调
/// 纯表现零业务逻辑，仅负责交互转发
/// </summary>
public class CommonMessageBox : UIBase {
    [Header("控件引用")]
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _contentText;
    [SerializeField] private Button _confirmBtn;
    [SerializeField] private TMP_Text _confirmBtnText;
    [SerializeField] private Button _cancelBtn;
    [SerializeField] private TMP_Text _cancelBtnText;

    /// <summary>
    /// 确认按钮回调
    /// </summary>
    private System.Action _onConfirmCallback;
    /// <summary>
    /// 取消按钮回调
    /// </summary>
    private System.Action _onCancelCallback;

    // 日志标签由基类自动生成，无需重复定义
    protected override void OnOpen(IProcedureContext context) {
        base.OnOpen(context);

        // 绑定按钮事件
        _confirmBtn?.onClick.AddListener(OnConfirmClick);
        _cancelBtn?.onClick.AddListener(OnCancelClick);

        // 重置交互状态
        SetInteractable(true);

        LogInfo("通用弹窗初始化完成");
    }

    /// <summary>
    /// 设置弹窗整体交互开关
    /// </summary>
    private void SetInteractable(bool enable) {
        if (_confirmBtn != null) _confirmBtn.interactable = enable;
        if (_cancelBtn != null) _cancelBtn.interactable = enable;
    }
    /// <summary>
    /// 确认按钮点击
    /// </summary>
    private void OnConfirmClick() {
        // 防重复点击
        SetInteractable(false);

        LogInfo("点击确认按钮");

        // 触发业务回调
        _onConfirmCallback?.Invoke();

        // 自动关闭弹窗
        UIManager.Instance.CloseTopPopupUI();
    }

    /// <summary>
    /// 取消按钮点击
    /// </summary>
    private void OnCancelClick() {
        SetInteractable(false);

        LogInfo("点击取消按钮");

        _onCancelCallback?.Invoke();

        UIManager.Instance.CloseTopPopupUI();
    }
    /// <summary>
    /// 设置弹窗内容与回调
    /// 由调用方在打开前/打开后调用，动态配置弹窗内容
    /// </summary>
    public void SetContent(string title, string content,
                           string confirmText = "确认", string cancelText = "取消",
                           System.Action onConfirm = null, System.Action onCancel = null) {
        if (_titleText != null) _titleText.text = title;
        if (_contentText != null) _contentText.text = content;
        if (_confirmBtnText != null) _confirmBtnText.text = confirmText;
        if (_cancelBtnText != null) _cancelBtnText.text = cancelText;

        _onConfirmCallback = onConfirm;
        _onCancelCallback = onCancel;

        // 单按钮模式：无取消回调则隐藏取消按钮
        if (_cancelBtn != null) {
            _cancelBtn.gameObject.SetActive(onCancel != null);
        }
    }

    protected override void OnClose() {
        base.OnClose();

        // 清空回调，避免引用泄漏
        _onConfirmCallback = null;
        _onCancelCallback = null;

        // 重置文本状态，为下次复用做准备
        if (_titleText != null) _titleText.text = string.Empty;
        if (_contentText != null) _contentText.text = string.Empty;
    }
}
}