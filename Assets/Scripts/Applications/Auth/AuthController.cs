using System;
using System.IO;
using System.Text;
using Data.CommonData;
using Infrastructure.EventSystem;
using Infrastructure.Network;
using Infrastructure.Common;
using System.Security.Cryptography;
//先简单写写吧，就订阅登录和注册两个事件，然后使用网络发送两个请求就可以了。
namespace Applications.Auth{
    public class AuthController
    {
        public static AuthController Instance { get; } = new AuthController();//有需要就继承单例基类吧，这里怎么简单怎么来
        //这一堆再set里面定义过了不直接用，那set有什么用？
        private const ushort LoginReqMsgId = 101;
        private const ushort LoginRspMsgId = 102;
        private const ushort RegisterReqMsgId = 103;
        private const ushort RegisterRspMsgId = 104;
        private AuthController()
        {
            
        }
        #region 生命周期
        public void Init()
        {
            EventBus.Subscribe<LoginRequestEvent>(this, OnLoginRequest);
            EventBus.Subscribe<RegisterRequestEvent>(this, OnRegisterRequest);

             NetworkManager.Instance.AddMessageListener(LoginRspMsgId, OnLoginResponse);
             NetworkManager.Instance.AddMessageListener(RegisterRspMsgId, OnRegisterResponse);
        }
        public void Destroy()
        {
            EventBus.UnsubscribeAll(this);

            NetworkManager.Instance.RemoveMessageListener(LoginRspMsgId, OnLoginResponse);
            NetworkManager.Instance.RemoveMessageListener(RegisterRspMsgId, OnRegisterResponse);
        }
        #endregion
        #region 请求事件处理
        private void OnLoginRequest(LoginRequestEvent evt)
        {
            LogUtils.Info("受到请求事件");
            if (string.IsNullOrWhiteSpace(evt.Account) || string.IsNullOrWhiteSpace(evt.Password))
            {
                EventBus.Publish(new LoginResultEvent
                {
                    IsSuccess = false,
                    ErrorMsg = "账号或密码不能为空"
                });
                return;
            }
            try
            {
                byte[] bodyData = SerializeLoginRequest(evt);
                LogUtils.Info("发送了");
                NetworkManager.Instance.SendMessage(LoginReqMsgId, bodyData);
            }
            catch(Exception e)
            {
                EventBus.Publish(new LoginResultEvent
                {
                    IsSuccess = false,
                    ErrorMsg = $"登录请求发送失败：{e.Message}"
                });
            }
        }
        private void OnRegisterRequest(RegisterRequestEvent evt)
        {
             // 基础参数校验
            if (string.IsNullOrWhiteSpace(evt.Account) || string.IsNullOrWhiteSpace(evt.Password))
            {
                EventBus.Publish(new RegisterResultEvent
                {
                    IsSuccess = false,
                    ErrorMsg = "账号或密码不能为空"
                });
                return;
            }
            try
            {
                byte[] bodyData = SerializeRegisterRequest(evt);
                NetworkManager.Instance.SendMessage(RegisterReqMsgId, bodyData);
            }
            catch(Exception e)
            {
                EventBus.Publish(new RegisterResultEvent
                {
                    IsSuccess = false,
                    ErrorMsg = $"注册请求发送失败：{e.Message}"
                });
            }
        }
        #endregion
        #region 网络响应处理
        private void OnLoginResponse(byte[] bodyData)
        {
            try
            {
                LoginResultEvent result = DeserializeLoginResponse(bodyData);
                EventBus.Publish(result);
            }
            catch (Exception e)
            {
                //这里如果是中途失败，是不是可能会publish两个resultevent？
                EventBus.Publish(new LoginResultEvent{
                    IsSuccess = false,
                    ErrorMsg = $"登录响应解析失败：{e.Message}"
                });
            }
        }
        private void OnRegisterResponse(byte[] bodyData)
        {
            try
            {
                RegisterResultEvent result = DeserializeRegisterResponse(bodyData);
                EventBus.Publish(result);
            }
            catch (Exception e)
            {
                //这里如果是中途失败，是不是可能会publish两个resultevent？
                EventBus.Publish(new RegisterResultEvent{
                    IsSuccess = false,
                    ErrorMsg = $"注册响应解析失败：{e.Message}"
                });
            }
        }
        #endregion
        #region 序列化与反序列化
        /// 协议格式：账号长度(4byte) + 账号数据 + 密码长度(4byte) + 密码数据
        private byte[] SerializeLoginRequest(LoginRequestEvent evt)
        {
            using (var ms = new MemoryStream())
            using (var writer = new BinaryWriter(ms, Encoding.UTF8))
            {
                byte[] accountBytes = Encoding.UTF8.GetBytes(evt.Account);
                writer.Write(accountBytes.Length);
                writer.Write(accountBytes);

                byte[] passwordBytes = Encoding.UTF8.GetBytes(evt.Password);
                writer.Write(passwordBytes.Length);
                writer.Write(passwordBytes);

                return ms.ToArray();
            }
        }
        //这上下两个逻辑一模一样就不能写在一起吗？
        private byte[] SerializeRegisterRequest(RegisterRequestEvent evt)
        {
            using (var ms = new MemoryStream())
            using (var writer = new BinaryWriter(ms, Encoding.UTF8))
            {
                byte[] accountBytes = Encoding.UTF8.GetBytes(evt.Account);
                writer.Write(accountBytes.Length);
                writer.Write(accountBytes);

                byte[] passwordBytes = Encoding.UTF8.GetBytes(evt.Password);
                writer.Write(passwordBytes.Length);
                writer.Write(passwordBytes);

                return ms.ToArray();
            }
        }
        /// 登录响应反序列化
        /// 协议格式：成功标记(1byte) + 错误信息长度(4byte) + 错误信息数据
        private LoginResultEvent DeserializeLoginResponse(byte[] data)
        {
            using (var ms = new MemoryStream(data))
            using (var reader = new BinaryReader(ms, Encoding.UTF8))
            {
                
                bool isSuccess = reader.ReadBoolean();
                int errorMsgLength = reader.ReadInt32();
                string errorMsg = string.Empty;
                if (errorMsgLength > 0)
                {
                    byte[] msgBytes = reader.ReadBytes(errorMsgLength);
                    errorMsg = Encoding.UTF8.GetString(msgBytes);
                }
                return new LoginResultEvent
                {
                    IsSuccess = isSuccess,
                    ErrorMsg = errorMsg
                };
            }
        }
        private RegisterResultEvent DeserializeRegisterResponse(byte[] data)
        {
            using (var ms = new MemoryStream(data))
            using (var reader = new BinaryReader(ms, Encoding.UTF8))
            {
                
                bool isSuccess = reader.ReadBoolean();
                int errorMsgLength = reader.ReadInt32();
                LogUtils.Info($"大小是：{errorMsgLength}");
                string errorMsg = string.Empty;
                if (errorMsgLength > 0)
                {
                    byte[] msgBytes = reader.ReadBytes(errorMsgLength);
                    errorMsg = Encoding.UTF8.GetString(msgBytes);
                }
                return new RegisterResultEvent
                {
                    IsSuccess = isSuccess,
                    ErrorMsg = errorMsg
                };
            }
        }
        #endregion
    }
}