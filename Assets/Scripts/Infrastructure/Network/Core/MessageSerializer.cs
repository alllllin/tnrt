using System;

namespace Infrastructure.Network.Core
{
    /// <summary>
    /// 网络消息序列化工具
    /// 统一收口所有协议字节读写，预留字节序扩展能力
    /// 当前Demo两端均为C# x86平台，原生小端序天然对齐，无需额外转换
    /// </summary>
    internal static class MessageSerializer
    {
        #region 读取方法
        /// <summary>
        /// 从缓冲区读取2字节无符号整数（消息ID）
        /// </summary>
        /// <param name="buffer">源字节数组</param>
        /// <param name="offset">起始偏移量</param>
        /// <returns>解析后的数值</returns>
        public static ushort ReadUInt16(byte[] buffer, int offset)
        {
            // 当前：原生字节序直接读取
            return BitConverter.ToUInt16(buffer, offset);

            // 后续切换网络字节序（大端）时，替换为以下逻辑即可，无需修改其他业务代码
            // ushort value = BitConverter.ToUInt16(buffer, offset);
            // return MessageDefine.IsLittleEndian ? value : (ushort)((value >> 8) | (value << 8));
        }

        /// <summary>
        /// 从缓冲区读取4字节有符号整数（消息体长度）
        /// </summary>
        /// <param name="buffer">源字节数组</param>
        /// <param name="offset">起始偏移量</param>
        /// <returns>解析后的数值</returns>
        public static int ReadInt32(byte[] buffer, int offset)
        {
            // 当前：原生字节序直接读取
            return BitConverter.ToInt32(buffer, offset);

            // 后续切换网络字节序（大端）时，替换为以下逻辑即可
            // int value = BitConverter.ToInt32(buffer, offset);
            // return MessageDefine.IsLittleEndian ? value : System.Net.IPAddress.NetworkToHostOrder(value);
        }
        #endregion

        #region 写入方法
        /// <summary>
        /// 向缓冲区写入2字节无符号整数
        /// </summary>
        /// <param name="buffer">目标字节数组</param>
        /// <param name="offset">起始偏移量</param>
        /// <param name="value">待写入数值</param>
        public static void WriteUInt16(byte[] buffer, int offset, ushort value)
        {
            // 当前：原生字节序直接写入
            BitConverter.GetBytes(value).CopyTo(buffer, offset);
        }

        /// <summary>
        /// 向缓冲区写入4字节有符号整数
        /// </summary>
        /// <param name="buffer">目标字节数组</param>
        /// <param name="offset">起始偏移量</param>
        /// <param name="value">待写入数值</param>
        public static void WriteInt32(byte[] buffer, int offset, int value)
        {
            // 当前：原生字节序直接写入
            BitConverter.GetBytes(value).CopyTo(buffer, offset);
        }
        #endregion
    }
}