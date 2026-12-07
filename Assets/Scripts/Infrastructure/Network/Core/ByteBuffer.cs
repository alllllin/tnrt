using System;
using Infrastructure.Common;

namespace Infrastructure.Network.Core {
/// <summary>
/// 网络接收字节缓冲区
/// 基于长度前缀法实现粘包拆包，处理TCP流式传输的半包、粘包问题
/// </summary>
internal class ByteBuffer {
    // 内部字节缓冲区数组
    private byte[] _buffer;
    // 读取位置指针
    private int _readIndex;
    // 写入位置指针
    private int _writeIndex;

    // 缓冲区默认初始容量（字节）
    private const int DefaultCapacity = 1024;
    #region 构造函数
/// <summary>
/// 创建默认容量的字节缓冲区
/// </summary>
    public ByteBuffer() {
        _buffer = new byte[DefaultCapacity];
        _readIndex = 0;
        _writeIndex = 0;
    }

/// <summary>
/// 创建指定初始容量的字节缓冲区
/// </summary>
/// <param name="capacity">初始容量（字节）</param>
    public ByteBuffer(int capacity) {
        _buffer = new byte[capacity];
        _readIndex = 0;
        _writeIndex = 0;
    }
    #endregion

    #region 基础属性与方法
/// <summary>
/// 当前可读的字节数量
/// </summary>
    public int ReadableBytes => _writeIndex - _readIndex;//？

/// <summary>
/// 清空缓冲区，重置读写指针
/// 复用现有内存空间，不释放数组
/// </summary>
    public void Clear() {
        _writeIndex = 0;
        _readIndex = 0;
    }
    #endregion
    #region 数据写入方法
/// <summary>
/// 向缓冲区末尾写入字节数据
/// 剩余空间不足时自动压缩、扩容
/// </summary>
/// <param name="data">待写入的字节数组</param>
    public void WriteBytes(byte[] data) {
        if (data == null || data.Length == 0)
            return;

        // 确保有足够的写入空间
        EnsureCapacity(data.Length);

        // 批量拷贝数据到缓冲区写入位置
        Array.Copy(data, 0, _buffer, _writeIndex, data.Length);
        _writeIndex += data.Length;
    }

/// <summary>
/// 确保缓冲区有足够的剩余写入空间
/// 优先压缩已读区域复用空间，仍不足则双倍扩容
/// </summary>
/// <param name="needSize">需要的剩余空间大小</param>
    private void EnsureCapacity(int needSize) {
        int remaining = _buffer.Length - _writeIndex;
        if (remaining >= needSize)
            return;

        // 第一步：尝试压缩，把未读数据前移，复用已读区域
        if (_readIndex > 0) {
            int readable = ReadableBytes;
            Array.Copy(_buffer, _readIndex, _buffer, 0, readable);//？
            _writeIndex = readable;
            _readIndex = 0;

            // 压缩后空间足够则无需扩容
            if (_buffer.Length - _writeIndex >= needSize)
                return;
        }

        // 第二步：双倍扩容，直到空间满足需求
        int newCapacity = _buffer.Length * 2;
        while (newCapacity - _writeIndex < needSize) {
            newCapacity *= 2;
        }

        // 创建新缓冲区并拷贝未读数据
        byte[] newBuffer = new byte[newCapacity];
        Array.Copy(_buffer, _readIndex, newBuffer, 0, ReadableBytes);
        _buffer = newBuffer;
        _writeIndex = ReadableBytes;
        _readIndex = 0;
    }
    #endregion
    #region 核心拆包方法
/// <summary>
/// 尝试从缓冲区读取一条完整消息
/// 基于长度前缀法解析，自动处理粘包、半包场景
/// </summary>
/// <param name="header">输出：解析出的消息头</param>
/// <param name="bodyData">输出：解析出的消息体字节数组</param>
/// <returns>true=读取成功；false=数据不足，等待更多数据</returns>
    public bool TryReadMessage(out MessageHeader header, out byte[] bodyData) {
        header = default;
        bodyData = null;

        // 1. 可读数据不足消息头长度，无法解析（半包场景）
        if (ReadableBytes <
                MessageDefine.HeaderTotalLength)//为什么会出现这种情况？
            return false;

        // 2. 解析消息头：读取消息ID与消息体长度
        ushort msgId = MessageSerializer.ReadUInt16(_buffer,
                       _readIndex + MessageDefine.MsgIdOffset);
        int bodyLength = MessageSerializer.ReadInt32(_buffer,
                         _readIndex + MessageDefine.BodyLengthOffset);
        if (msgId == 304)
            LogUtils.Info($"[NetTrace] ByteBuffer识别到304头，BodyLength={bodyLength}, ReadableBytes={ReadableBytes}");
        if (bodyLength < 0 || bodyLength > MessageDefine.MaxBodySize) {
            if (msgId == 304)
                LogUtils.Error($"[NetTrace] 304头的BodyLength非法: {bodyLength}");
            Clear();
            return false;
        }
        // 3. 可读数据不足完整消息长度，等待更多数据（半包场景）
        int totalMsgLength = MessageDefine.HeaderTotalLength + bodyLength;
        if (ReadableBytes < totalMsgLength)
        {
            if (msgId == 304)
                LogUtils.Warning($"[NetTrace] 304数据不完整，需要{totalMsgLength}字节，当前{ReadableBytes}字节");
            return false;
        }

        // 4. 读取完整消息体
        bodyData = new byte[bodyLength];
        if (bodyLength > 0) {
            Array.Copy(
                _buffer,
                _readIndex + MessageDefine.HeaderTotalLength,
                bodyData,
                0,
                bodyLength
            );
        }

        // 5. 填充消息头结构体
        header = new MessageHeader { MsgId = msgId, BodyLength = bodyLength };

        // 6. 前移读取指针，标记该条消息已消费
        _readIndex += totalMsgLength;

        return true;
    }
    #endregion
}
}
