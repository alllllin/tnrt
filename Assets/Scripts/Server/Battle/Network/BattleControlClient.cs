#if UNITY_SERVER

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using BattleControlProtocol;
using UnityEngine;

namespace Server.Battle
{
    /// <summary>
    /// BattleServer 到 GameServer 的控制连接客户端。
    /// 只负责发送生命周期控制消息，不承载 Fusion 战斗数据。
    /// </summary>
    public sealed class BattleControlClient : IDisposable
    {
        private const int HeaderLength = 6;
        private const int MaxBodyLength = 4 * 1024 * 1024;

        private readonly TcpClient _client = new TcpClient();
        private readonly ConcurrentQueue<ReceivedMessage> _receivedMessages = new();
        private readonly List<byte> _receiveBuffer = new List<byte>();
        private readonly byte[] _receiveTempBuffer = new byte[4096];
        private Thread _receiveThread;
        private volatile bool _isReceiving;

        private readonly struct ReceivedMessage
        {
            public readonly ushort MessageId;
            public readonly byte[] Body;

            public ReceivedMessage(ushort messageId, byte[] body)
            {
                MessageId = messageId;
                Body = body;
            }
        }

        public bool TrySendControlHello(
            string endpoint,
            int port,
            ControlHello hello)
        {
            try
            {
                _client.Connect(endpoint, port);

                byte[] body = BattleControlCodec.EncodeControlHello(hello);
                byte[] packet = BuildPacket(
                    BattleControlMessageId.ControlHello,
                    body);

                NetworkStream stream = _client.GetStream();
                stream.Write(packet, 0, packet.Length);
                stream.Flush();
                StartReceiveLoop();

                Debug.Log(
                    $"[BattleControl] ControlHello 已发送：matchId={hello.MatchId}，serverInstanceId={hello.ServerInstanceId}");

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BattleControl] ControlHello 发送失败：{ex.Message}");
                Dispose();
                return false;
            }
        }

        /// <summary>
        /// 发送已经建立控制连接后的生命周期消息。
        /// 实时战斗输入和状态仍然由 Fusion 承载，不经过这里。
        /// </summary>
        public bool TrySendControlMessage(ushort messageId, byte[] body)
        {
            try
            {
                if (!_client.Connected)
                {
                    Debug.LogError("[BattleControl] 控制连接尚未建立");
                    return false;
                }

                byte[] packet = BuildPacket(messageId, body);
                NetworkStream stream = _client.GetStream();
                stream.Write(packet, 0, packet.Length);
                stream.Flush();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BattleControl] 控制消息发送失败：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 在后台线程接收数据，主线程通过 TryDequeueMessage 消费完整消息。
        /// </summary>
        private void StartReceiveLoop()
        {
            if (_isReceiving)
            {
                return;
            }

            _isReceiving = true;
            _receiveThread = new Thread(ReceiveLoop)
            {
                IsBackground = true
            };
            _receiveThread.Start();
        }

        private void ReceiveLoop()
        {
            try
            {
                NetworkStream stream = _client.GetStream();

                while (_isReceiving)
                {
                    int bytesRead = stream.Read(
                        _receiveTempBuffer,
                        0,
                        _receiveTempBuffer.Length);

                    if (bytesRead == 0)
                    {
                        break;
                    }

                    _receiveBuffer.AddRange(
                        new ArraySegment<byte>(
                            _receiveTempBuffer,
                            0,
                            bytesRead));

                    while (TryReadNextMessage(
                        out ushort messageId,
                        out byte[] body))
                    {
                        _receivedMessages.Enqueue(
                            new ReceivedMessage(messageId, body));
                    }
                }
            }
            catch (Exception ex)
            {
                if (_isReceiving)
                {
                    Debug.LogError($"[BattleControl] 接收控制消息失败：{ex.Message}");
                }
            }
            finally
            {
                _isReceiving = false;
            }
        }

        /// <summary>
        /// 由 Unity 主线程读取已完成拆包的控制消息。
        /// </summary>
        public bool TryDequeueMessage(
            out ushort messageId,
            out byte[] body)
        {
            if (_receivedMessages.TryDequeue(out ReceivedMessage message))
            {
                messageId = message.MessageId;
                body = message.Body;
                return true;
            }

            messageId = 0;
            body = Array.Empty<byte>();
            return false;
        }

        private bool TryReadNextMessage(
            out ushort messageId,
            out byte[] body)
        {
            messageId = 0;
            body = Array.Empty<byte>();

            if (_receiveBuffer.Count < HeaderLength)
            {
                return false;
            }

            byte[] header = _receiveBuffer.GetRange(0, HeaderLength).ToArray();
            messageId = BitConverter.ToUInt16(header, 0);
            int bodyLength = BitConverter.ToInt32(header, 2);

            if (bodyLength < 0 || bodyLength > MaxBodyLength)
            {
                throw new InvalidDataException("BattleServer 控制消息长度非法");
            }

            int totalLength = HeaderLength + bodyLength;
            if (_receiveBuffer.Count < totalLength)
            {
                return false;
            }

            body = new byte[bodyLength];
            _receiveBuffer.CopyTo(HeaderLength, body, 0, bodyLength);
            _receiveBuffer.RemoveRange(0, totalLength);
            return true;
        }

        private static byte[] BuildPacket(ushort messageId, byte[] body)
        {
            int bodyLength = body?.Length ?? 0;
            byte[] packet = new byte[6 + bodyLength];

            BitConverter.GetBytes(messageId).CopyTo(packet, 0);
            BitConverter.GetBytes(bodyLength).CopyTo(packet, 2);

            if (bodyLength > 0)
            {
                Array.Copy(body, 0, packet, 6, bodyLength);
            }

            return packet;
        }

        public void Dispose()
        {
            _isReceiving = false;
            _client.Dispose();
        }
    }
}

#endif
