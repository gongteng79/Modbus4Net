using Modbus4Net.IO;
using Modbus4Net.Logging;
using Modbus4Net.Message;
using Moq;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Modbus4Net.UnitTests.IO
{
    public class CustomTransportFixture
    {
        /// <summary>
        /// 测试完整的读取过程：包括同步帧头、读取长度、验证校验和以及帧尾。
        /// </summary>
        [Fact]
        public void ReadResponse_ValidFrame_Success()
        {
            // Arrange
            var mockStream = new Mock<IStreamResource>(MockBehavior.Strict);
            var transport = new CustomTransport(mockStream.Object, new ModbusFactory(), NullModbusLogger.Instance);

            // 示例报文：B6 A5 59 02 00 01 01 01 B8 0D 0A
            // B6 A5: 帧头
            // 59: CMD
            // 02: R/W
            // 00 01: 长度 (1)
            // 01: Data
            // 01 B8: Checksum (B6+A5+59+02+00+01+01 = 0x1B8)
            // 0D 0A: 帧尾
            byte[] fullFrame = { 0xB6, 0xA5, 0x59, 0x02, 0x00, 0x01, 0x01, 0x01, 0xB8, 0x0D, 0x0A };

            int readIndex = 0;
            mockStream.Setup(s => s.Read(It.IsAny<byte[]>(), It.IsAny<int>(), It.IsAny<int>()))
                .Returns((byte[] buffer, int offset, int count) =>
                {
                    int toRead = Math.Min(count, fullFrame.Length - readIndex);
                    Array.Copy(fullFrame, readIndex, buffer, offset, toRead);
                    readIndex += toRead;
                    return toRead;
                });

            // Act
            // 这里使用 ReadCoilsInputsResponse 只是为了演示，实际应用中可以定义自己的 CustomMessage
            var response = transport.ReadResponse<ReadCoilsInputsResponse>();

            // Assert
            Assert.NotNull(response);
            // 在 Modbus4Net 的默认实现中，coreFrame 的第一个字节被解析为 SlaveAddress，第二个字节为 FunctionCode
            Assert.Equal(0x59, response.SlaveAddress);
            Assert.Equal(0x02, response.FunctionCode);
            mockStream.VerifyAll();
        }

        /// <summary>
        /// 测试校验和错误的情况。
        /// </summary>
        [Fact]
        public void ReadResponse_InvalidChecksum_ThrowsIOException()
        {
            // Arrange
            var mockStream = new Mock<IStreamResource>();
            var transport = new CustomTransport(mockStream.Object, new ModbusFactory(), NullModbusLogger.Instance);

            // 错误的校验和：最后改成了 FF FF
            byte[] invalidFrame = { 0xB6, 0xA5, 0x59, 0x02, 0x00, 0x01, 0x01, 0xFF, 0xFF, 0x0D, 0x0A };

            int readIndex = 0;
            mockStream.Setup(s => s.Read(It.IsAny<byte[]>(), It.IsAny<int>(), It.IsAny<int>()))
                .Returns((byte[] buffer, int offset, int count) =>
                {
                    int toRead = Math.Min(count, invalidFrame.Length - readIndex);
                    Array.Copy(invalidFrame, readIndex, buffer, offset, toRead);
                    readIndex += toRead;
                    return toRead;
                });

            // Act & Assert
            Assert.Throws<IOException>(() => transport.ReadResponse<ReadCoilsInputsResponse>());
        }

        /// <summary>
        /// 测试帧构建逻辑（发送过程）。
        /// </summary>
        [Fact]
        public void BuildMessageFrame_ValidMessage_ReturnsCustomFrame()
        {
            // Arrange
            var transport = new CustomTransport(new Mock<IStreamResource>().Object, new ModbusFactory(), NullModbusLogger.Instance);

            // 构造一个模拟消息
            var message = new Mock<IModbusMessage>();
            message.SetupGet(m => m.MessageFrame).Returns(new byte[] { 0x59, 0x02, 0x00, 0x01, 0x01 });

            // Act
            byte[] frame = transport.BuildMessageFrame(message.Object);

            // Assert
            // B6 A5 | 59 02 00 01 01 | 01 B8 | 0D 0A
            Assert.Equal(11, frame.Length);
            Assert.Equal(0xB6, frame[0]);
            Assert.Equal(0xA5, frame[1]);
            Assert.Equal(0x59, frame[2]);
            Assert.Equal(0x01, frame[7]); // Checksum High
            Assert.Equal(0xB8, frame[8]); // Checksum Low
            Assert.Equal(0x0D, frame[9]);
            Assert.Equal(0x0A, frame[10]);
        }

        /// <summary>
        /// 测试帧头同步功能（自动跳过垃圾数据）。
        /// </summary>
        [Fact]
        public void SyncHeader_WithGarbage_Success()
        {
            // Arrange
            var mockStream = new Mock<IStreamResource>();
            var transport = new CustomTransport(mockStream.Object, new ModbusFactory(), NullModbusLogger.Instance);

            // 垃圾数据 + 正确帧头 + ...
            byte[] noisyData = { 0x00, 0xFF, 0x12, 0xB6, 0xA5, 0x59, 0x02, 0x00, 0x01, 0x01, 0x01, 0xB8, 0x0D, 0x0A };

            int readIndex = 0;
            mockStream.Setup(s => s.Read(It.IsAny<byte[]>(), It.IsAny<int>(), It.IsAny<int>()))
                .Returns((byte[] buffer, int offset, int count) =>
                {
                    int toRead = Math.Min(count, noisyData.Length - readIndex);
                    Array.Copy(noisyData, readIndex, buffer, offset, toRead);
                    readIndex += toRead;
                    return toRead;
                });

            // Act
            var response = transport.ReadResponse<ReadCoilsInputsResponse>();

            // Assert
            Assert.NotNull(response);
            Assert.Equal(0x59, response.SlaveAddress);
        }

        /// <summary>
        /// 测试通过 CustomMaster 调用高层 API。
        /// </summary>
        [Fact]
        public void CustomMaster_ExecuteCommand_Success()
        {
            // Arrange
            var mockStream = new Mock<IStreamResource>(MockBehavior.Strict);
            var factory = new ModbusFactory();
            var transport = factory.CreateCustomTransport(mockStream.Object);
            var master = factory.CreateCustomMaster(transport);

            // 示例报文：B6 A5 59 02 00 01 01 01 B8 0D 0A
            byte[] responseFrame = { 0xB6, 0xA5, 0x59, 0x02, 0x00, 0x01, 0x01, 0x01, 0xB8, 0x0D, 0x0A };

            int readIndex = 0;
            mockStream.Setup(s => s.Read(It.IsAny<byte[]>(), It.IsAny<int>(), It.IsAny<int>()))
                .Returns((byte[] buffer, int offset, int count) =>
                {
                    int toRead = Math.Min(count, responseFrame.Length - readIndex);
                    Array.Copy(responseFrame, readIndex, buffer, offset, toRead);
                    readIndex += toRead;
                    return toRead;
                });

            mockStream.Setup(s => s.DiscardInBuffer());
            mockStream.Setup(s => s.Write(It.IsAny<byte[]>(), It.IsAny<int>(), It.IsAny<int>()));

            // Act
            byte[] result = master.ExecuteCustomCommand(0x59, 0x02, new byte[] { 0x01 });

            // Assert
            Assert.Single(result);
            Assert.Equal(0x01, result[0]);
            mockStream.VerifyAll();
        }
    }
}
