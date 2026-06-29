using Modbus4Net.Interfaces;
using Modbus4Net.Logging;
using Modbus4Net.Message;
using Modbus4Net.Utility;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Modbus4Net.IO
{
    /// <summary>
    /// Custom non-standard communication transport.
    /// Frame: [Header 2B] [CMD 1B] [R/W 1B] [LEN 2B] [Data NB] [Checksum 2B] [Tail 2B]
    /// Header: B6 A5
    /// Tail: 0D 0A
    /// </summary>
    public class CustomTransport : ModbusTransport, ICustomTransport
    {
        private static readonly byte[] Header = { 0xB6, 0xA5 };
        private static readonly byte[] Tail = { 0x0D, 0x0A };

        public CustomTransport(IStreamResource streamResource, IModbusFactory modbusFactory, IModbusLogger logger)
            : base(streamResource, modbusFactory, logger)
        {
            Debug.Assert(streamResource != null, "Argument streamResource cannot be null.");
        }

        public bool CheckFrame { get; set; } = true;

        public void DiscardInBuffer()
        {
            StreamResource.DiscardInBuffer();
        }

        public override void Write(IModbusMessage message)
        {
            DiscardInBuffer();

            byte[] frame = BuildMessageFrame(message);

            Logger.LogFrameTx(frame);

            StreamResource.Write(frame, 0, frame.Length);
        }

        public override Task WriteAsync(IModbusMessage message)
        {
            DiscardInBuffer();

            byte[] frame = BuildMessageFrame(message);

            Logger.LogFrameTx(frame);

            return StreamResource.WriteAsync(frame, 0, frame.Length);
        }

        public override byte[] BuildMessageFrame(IModbusMessage message)
        {
            // Note: This approach assumes the message property provides the CMD, R/W, and Payload details.
            // Since we're adapting to a non-standard protocol, we might need specific message types.
            // For now, we'll implement the framing logic as described.

            byte[] messageFrame = message.MessageFrame; // This should contain [CMD][R/W][LEN][Payload]

            // Re-calculating/Formatting the frame according to the custom protocol
            // Header (2) + CMD (1) + R/W (1) + LEN (2) + Payload (N) + Checksum (2) + Tail (2)

            using (var stream = new MemoryStream())
            {
                stream.Write(Header, 0, Header.Length);
                stream.Write(messageFrame, 0, messageFrame.Length);

                byte[] frameSoFar = stream.ToArray();
                ushort checksum = CalculateChecksum(frameSoFar);
                byte[] checksumBytes = BitConverter.GetBytes(checksum).Reverse().ToArray(); // Big-Endian

                stream.Write(checksumBytes, 0, checksumBytes.Length);
                stream.Write(Tail, 0, Tail.Length);

                return stream.ToArray();
            }
        }

        public static ushort CalculateChecksum(byte[] data)
        {
            uint sum = 0;
            foreach (byte b in data)
            {
                sum += b;
            }
            return (ushort)(sum & 0xFFFF);
        }

        public bool ChecksumsMatch(IModbusMessage message, byte[] messageFrame)
        {
            // Frame: ... [Checksum 2B] [Tail 2B]
            if (messageFrame.Length < 4) return false;

            ushort messageCks = (ushort)((messageFrame[messageFrame.Length - 4] << 8) | messageFrame[messageFrame.Length - 3]);

            // Sum from Header to Payload
            byte[] dataToVerify = messageFrame.Take(messageFrame.Length - 4).ToArray();
            ushort calculatedCks = CalculateChecksum(dataToVerify);

            return messageCks == calculatedCks;
        }

        public override IModbusMessage ReadResponse<T>()
        {
            byte[] frame = ReadResponse();
            Logger.LogFrameRx(frame);

            IModbusMessage response = CreateResponseInternal<T>(frame);

            if (CheckFrame && !ChecksumsMatch(response, frame))
            {
                string msg = $"Checksums failed to match for custom transport.";
                Logger.Warning(msg);
                throw new IOException(msg);
            }

            return response;
        }

        public override async Task<IModbusMessage> ReadResponseAsync<T>()
        {
            byte[] frame = await ReadResponseAsync();
            Logger.LogFrameRx(frame);

            IModbusMessage response = CreateResponseInternal<T>(frame);

            if (CheckFrame && !ChecksumsMatch(response, frame))
            {
                string msg = $"Checksums failed to match for custom transport.";
                Logger.Warning(msg);
                throw new IOException(msg);
            }

            return response;
        }

        private byte[] ReadResponse()
        {
            // 1. Find Header
            SyncHeader();

            // 2. Read fixed part (CMD 1 + R/W 1 + LEN 2)
            byte[] fixedPart = Read(4);
            ushort payloadLen = (ushort)((fixedPart[2] << 8) | fixedPart[3]);

            // 3. Read Payload + Checksum + Tail
            byte[] rest = Read(payloadLen + 2 + 2);

            return Header.Concat(fixedPart).Concat(rest).ToArray();
        }

        private async Task<byte[]> ReadResponseAsync()
        {
            await SyncHeaderAsync();

            byte[] fixedPart = await ReadAsync(4);
            ushort payloadLen = (ushort)((fixedPart[2] << 8) | fixedPart[3]);

            byte[] rest = await ReadAsync(payloadLen + 2 + 2);

            return Header.Concat(fixedPart).Concat(rest).ToArray();
        }

        private void SyncHeader()
        {
            byte[] buffer = new byte[1];
            while (true)
            {
                StreamResource.Read(buffer, 0, 1);
                if (buffer[0] == Header[0])
                {
                    StreamResource.Read(buffer, 0, 1);
                    if (buffer[0] == Header[1])
                        break;
                }
            }
        }

        private async Task SyncHeaderAsync()
        {
            byte[] buffer = new byte[1];
            while (true)
            {
                await StreamResource.ReadAsync(buffer, 0, 1);
                if (buffer[0] == Header[0])
                {
                    await StreamResource.ReadAsync(buffer, 0, 1);
                    if (buffer[0] == Header[1])
                        break;
                }
            }
        }

        private byte[] Read(int count)
        {
            byte[] buffer = new byte[count];
            int read = 0;
            while (read < count)
            {
                int n = StreamResource.Read(buffer, read, count - read);
                if (n == 0) throw new IOException("Connection closed.");
                read += n;
            }
            return buffer;
        }

        private async Task<byte[]> ReadAsync(int count)
        {
            byte[] buffer = new byte[count];
            int read = 0;
            while (read < count)
            {
                int n = await StreamResource.ReadAsync(buffer, read, count - read);
                if (n == 0) throw new IOException("Connection closed.");
                read += n;
            }
            return buffer;
        }

        private IModbusMessage CreateResponseInternal<T>(byte[] frame)
            where T : IModbusMessage, new()
        {
            // Core frame starts from index 2 (Header skip) 
            // and excludes the last 4 bytes (Checksum + Tail)
            byte[] coreFrame = frame.Skip(2).Take(frame.Length - 6).ToArray();

            // If T is CustomMessage, we can initialize it directly
            if (typeof(T) == typeof(CustomMessage))
            {
                var msg = new CustomMessage();
                msg.Initialize(coreFrame);
                return msg;
            }

            return ModbusMessageFactory.CreateModbusMessage<T>(coreFrame);
        }

        public void IgnoreResponse()
        {
            ReadResponse();
        }

        public override byte[] ReadRequest()
        {
            return ReadResponse(); // Same framing logic
        }

        public override async Task<byte[]> ReadRequestAsync()
        {
            return await ReadResponseAsync();
        }

        public override void OnValidateResponse(IModbusMessage request, IModbusMessage response)
        {
            // Custom validation if needed
        }
    }
}
