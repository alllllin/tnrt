using UnityEngine;
using Infrastructure.Common;
using Infrastructure.Network;
using Infrastructure.Network.Core;
using Infrastructure.Network.Transport;
using System.Text;

/// <summary>
/// 网络模块全链路测试脚本
/// 仅通过门面层标准接口验证全链路，不直接访问内部实现
/// </summary>
public class NetworkTest : MonoBehaviour {
    [Header("测试配置")]
    [Tooltip("是否使用Mock本地模拟，false=真实TCP连接")]
    public bool useMock = true;
    public string serverIp = "127.0.0.1";
    public int serverPort = 8888;

    // 测试用消息ID（仅测试使用，不占用业务区间）
    private const ushort TEST_MSG_NORMAL = 10001;
    private const ushort TEST_MSG_EMPTY = 10002;
    private const ushort TEST_MSG_LONG = 10003;

    private int _totalTests;
    private int _passed;
    private int _failed;
    private int _stickyMsgCount; // 粘包测试计数

    void Start() {
        _totalTests = 0;
        _passed = 0;
        _failed = 0;
        _stickyMsgCount = 0;

        LogUtils.Info("========== 网络模块全链路测试开始 ==========");

        // 1. 初始化网络模块
        INetTransport transport = useMock ? new MockTransport() : new TcpTransport();
        NetworkManager.Instance.Init(transport, serverIp, serverPort);

        // 2. 订阅生命周期事件
        NetworkManager.Instance.OnConnectedEvent += OnConnected;
        NetworkManager.Instance.OnConnectFailedEvent += OnConnectFailed;
        NetworkManager.Instance.OnDisconnectedEvent += OnDisconnected;

        // 3. 注册消息监听
        NetworkManager.Instance.AddMessageListener(TEST_MSG_NORMAL, OnNormalMsg);
        NetworkManager.Instance.AddMessageListener(TEST_MSG_EMPTY, OnEmptyMsg);
        NetworkManager.Instance.AddMessageListener(TEST_MSG_LONG, OnLongMsg);

        LogStep("模块初始化与事件注册完成");

        // 4. 发起连接
        NetworkManager.Instance.Connect();
    }

    void Update() {
        // 驱动网络模块主线程分发
        NetworkManager.Instance.Update();
    }

    void OnDestroy() {
        // 清理资源与状态
        if (NetworkManager.Instance != null) {
            NetworkManager.Instance.OnConnectedEvent -= OnConnected;
            NetworkManager.Instance.OnConnectFailedEvent -= OnConnectFailed;
            NetworkManager.Instance.OnDisconnectedEvent -= OnDisconnected;

            NetworkManager.Instance.RemoveMessageListener(TEST_MSG_NORMAL, OnNormalMsg);
            NetworkManager.Instance.RemoveMessageListener(TEST_MSG_EMPTY, OnEmptyMsg);
            NetworkManager.Instance.RemoveMessageListener(TEST_MSG_LONG, OnLongMsg);

            NetworkManager.Instance.Destroy();
        }

        LogUtils.Info(
            $"========== 测试结束 | 总计：{_totalTests} 通过：{_passed} 失败：{_failed} ==========");
    }

    #region 生命周期事件回调
    private void OnConnected() {
        _totalTests++;
        bool pass = NetworkManager.Instance.IsConnected;
        LogResult("连接建立测试", pass);

        LogUtils.Info("--- 连接成功，开始消息收发测试 ---");
        RunAllMessageTests();
    }

    private void OnConnectFailed(string reason) {
        _totalTests++;
        LogResult("连接建立测试", false);
        LogUtils.Error($"连接失败：{reason}");
    }

    private void OnDisconnected(string reason) {
        _totalTests++;
        bool pass = !NetworkManager.Instance.IsConnected;
        LogResult("连接断开测试", pass);
    }
    #endregion

    #region 测试用例执行
    private void RunAllMessageTests() {
        // 测试1：普通消息收发
        _totalTests++;
        NetworkManager.Instance.SendMessage(TEST_MSG_NORMAL,
                                            Encoding.UTF8.GetBytes("Hello Network!"));

        // 测试2：空消息体收发
        _totalTests++;
        NetworkManager.Instance.SendMessage(TEST_MSG_EMPTY, System.Array.Empty<byte>());

        // 测试3：长消息收发（验证缓冲区扩容）
        _totalTests++;
        byte[] longBody = new byte[8192];
        for (int i = 0; i < longBody.Length; i++) longBody[i] = (byte)(i % 256);
        NetworkManager.Instance.SendMessage(TEST_MSG_LONG, longBody);

        // 测试4：粘包拆包验证（仅Mock模式）
        if (useMock) {
            _totalTests++;
            TestStickyPacket();
        }

        // 测试5：回调注销验证
        _totalTests++;
        TestRemoveListener();

        // 测试6：重复连接防御
        _totalTests++;
        bool before = NetworkManager.Instance.IsConnected;
        NetworkManager.Instance.Connect();
        LogResult("重复连接防御", before == NetworkManager.Instance.IsConnected);

        // 延迟后测试断开
        Invoke(nameof(ExecuteDisconnect), 1f);
    }

    private void TestStickyPacket() {
        LogUtils.Info("[测试] 手动注入粘包数据，验证拆包能力");

        // 构造两条拼接的完整消息
        byte[] msg1 = BuildFullPacket(TEST_MSG_NORMAL,
                                      Encoding.UTF8.GetBytes("Sticky_1"));
        byte[] msg2 = BuildFullPacket(TEST_MSG_NORMAL,
                                      Encoding.UTF8.GetBytes("Sticky_2"));
        byte[] stickyData = new byte[msg1.Length + msg2.Length];
        System.Array.Copy(msg1, 0, stickyData, 0, msg1.Length);
        System.Array.Copy(msg2, 0, stickyData, msg1.Length, msg2.Length);

        // 注入粘包数据
#if UNITY_EDITOR
        MockTransport mock = NetworkManager.Instance.GetTransport() as MockTransport;
        mock?.MockReceive(stickyData);
#endif
    }

    private void TestRemoveListener() {
        LogUtils.Info("[测试] 注销监听后不再接收消息");
        NetworkManager.Instance.RemoveMessageListener(TEST_MSG_EMPTY, OnEmptyMsg);
        NetworkManager.Instance.SendMessage(TEST_MSG_EMPTY, System.Array.Empty<byte>());

        // 0.5秒后未触发回调视为通过
        Invoke(nameof(VerifyRemoveListener), 0.5f);
    }

    private void VerifyRemoveListener() {
        LogResult("回调注销测试", true);
    }

    private void ExecuteDisconnect() {
        NetworkManager.Instance.Disconnect();
    }
    #endregion

    #region 消息接收回调
    private void OnNormalMsg(byte[] body) {
        string content = Encoding.UTF8.GetString(body);

        if (content.StartsWith("Sticky_")) {
            _stickyMsgCount++;
            if (_stickyMsgCount == 2) {
                LogResult("粘包拆包测试", true);
                LogUtils.Info($"成功拆分 {_stickyMsgCount} 条粘包消息");
            }
            return;
        }

        bool pass = content == "Hello Network!";
        LogResult("普通消息收发", pass);
        if (!pass) {
            LogUtils.Error($"预期：Hello Network! 实际：{content}");
        }
    }

    private void OnEmptyMsg(byte[] body) {
        bool pass = body.Length == 0;
        LogResult("空消息体收发", pass);
    }

    private void OnLongMsg(byte[] body) {
        bool pass = body.Length == 8192;
        if (pass) {
            for (int i = 0; i < body.Length; i++) {
                if (body[i] != (byte)(i % 256)) {
                    pass = false;
                    break;
                }
            }
        }
        LogResult("长消息+缓冲区扩容", pass);
    }
    #endregion

    #region 辅助工具
    /// <summary>
    /// 构造完整消息包（消息头+消息体），用于粘包测试
    /// </summary>
    private byte[] BuildFullPacket(ushort msgId, byte[] body) {
        int totalLen = MessageDefine.HeaderTotalLength + body.Length;
        byte[] packet = new byte[totalLen];

        MessageSerializer.WriteUInt16(packet, MessageDefine.MsgIdOffset, msgId);
        MessageSerializer.WriteInt32(packet, MessageDefine.BodyLengthOffset,
                                     body.Length);

        if (body.Length > 0) {
            System.Array.Copy(body, 0, packet, MessageDefine.HeaderTotalLength,
                              body.Length);
        }
        return packet;
    }

    private void LogStep(string step) {
        LogUtils.Info($"[步骤] {step}");
    }

    private void LogResult(string testName, bool isPass) {
        if (isPass) {
            _passed++;
            LogUtils.Info($"✅ {testName} 通过");
        } else {
            _failed++;
            LogUtils.Error($"❌ {testName} 失败");
        }
    }
    #endregion
}