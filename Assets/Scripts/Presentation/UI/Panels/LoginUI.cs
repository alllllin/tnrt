using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Infrastructure.EventSystem;
using Infrastructure.Common;
using Data.CommonData;

//继承基类UIBase
namespace Presentation.UI{
public class LoginUI: UIBase
{
    [Header("输入组件")]
    [SerializeField] private TMP_InputField _accountInput;
    [SerializeField] private TMP_InputField _passwordInput; 

    [Header("按钮组件")]
    [SerializeField] private Button _loginBtn;
    [SerializeField] private Button _goregisterBtn;
    [SerializeField] private Button _closeBtn;

    private bool _isInteractable;
    protected override void Awake()
    {
        base.Awake();
        _loginBtn.onClick.AddListener(OnLoginClick);
        _goregisterBtn.onClick.AddListener(OnGoRegisterClick);
        _closeBtn.onClick.AddListener(OnCloseClick);
    }
    protected override void OnOpen(IProcedureContext context)
    {   
        base.OnOpen(context);
        // 1. 订阅登录结果事件
        EventBus.Subscribe<LoginResultEvent>(this, OnLoginResult);
        EventBus.Subscribe<RegisterResultEvent>(this, OnRegisterResult);

        // 2. 重置输入框：清空所有内容
        _accountInput.text = string.Empty;
        _passwordInput.text = string.Empty;
        _isInteractable = true;
        LogInfo("登录弹窗打开完成");
    }
    private void OnLoginClick()
    {
        if (!_isInteractable) return;  
        string account = _accountInput.text.Trim();
        string password = _passwordInput.text;
        if (string.IsNullOrEmpty(account))
        {
            UIManager.Instance.ShowToast("请输入账号");
            return;
        }
        if (string.IsNullOrEmpty(password))
        {
            UIManager.Instance.ShowToast("请输入密码");
            return;
        }
        // 锁定交互，防止重复提交
        _isInteractable = false;
        UIManager.Instance.ShowGlobalMask(clickable: false);
        LogInfo($"发起登录请求，账号: {account}");
        // 发布登录请求事件，业务层订阅处理
        EventBus.Publish(new LoginRequestEvent
        {
            Account = account,
            Password = password
        });
    }
    private void OnGoRegisterClick()
    {
        if(!_isInteractable) return;
        string account = _accountInput.text.Trim();
        string password = _passwordInput.text;
        if (string.IsNullOrEmpty(account))
        {
            UIManager.Instance.ShowToast("请输入注册账号");
            return;
        }
        if (string.IsNullOrEmpty(password))
        {
            UIManager.Instance.ShowToast("请输入注册密码");
            return;
        }     
        _isInteractable = false;
        UIManager.Instance.ShowGlobalMask(clickable: false);
        LogInfo($"发起注册请求，账号: {account}");
        // 发布登录请求事件，业务层订阅处理
        EventBus.Publish(new RegisterRequestEvent
        {
            Account = account,
            Password = password
        }); 
    }
    private void OnCloseClick()
    {
        if(!_isInteractable) return ;
        _isInteractable = false;
        UIManager.Instance.CloseTopPopupUI();
    }
    private void OnLoginResult(LoginResultEvent evt)
    {
        if (evt.IsSuccess)
        {
        LogInfo("登录成功");
        UIManager.Instance.ShowToast("登录成功");
        UIManager.Instance.CloseTopPopupUI();
        }
        else
        {
            LogWarning($"登录失败: {evt.ErrorMsg}");
            _isInteractable = true;
            //弹窗出来的时候本身就有一个可以点击的globalmask，而之前又设置了一个不可以点击的globalmask，在这里又隐藏，是否容易造成问题？globalmask不是只有一个吗？那原来的可点击的globalmask是不是就被覆盖或者销毁了？
            UIManager.Instance.ShowGlobalMask(clickable:true);
            UIManager.Instance.ShowToast(evt.ErrorMsg);
        }
    }
    private void OnRegisterResult(RegisterResultEvent evt)
    {
        if (evt.IsSuccess)
        {
            LogInfo("注册成功");
            UIManager.Instance.ShowToast("注册成功");
        }
        else
        {
           LogWarning($"注册失败: {evt.ErrorMsg}");
           UIManager.Instance.ShowToast(evt.ErrorMsg);
        }
        _isInteractable = true;
        UIManager.Instance.ShowGlobalMask(clickable:true);
        
    }
    protected override void OnClose()
    {
        base.OnClose(); 
        _isInteractable = false;
        LogInfo("登录弹窗关闭完成");
    }
}
}