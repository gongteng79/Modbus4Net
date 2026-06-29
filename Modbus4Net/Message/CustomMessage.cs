using System;
using System.Collections.Generic;
using System.Linq;

namespace Modbus4Net.Message
{
    /// <summary>
    /// Custom message for the non-standard protocol.
    /// Frame: [CMD] [R/W] [LenH LenL] [Payload...]
    /// </summary>
    public class CustomMessage : IModbusMessage
    {
        public CustomMessage()
        {
        }

        public CustomMessage(byte cmd, byte rw, byte[] payload)
        {
            Cmd = cmd;
            Rw = rw;
            Payload = payload;
        }

        public byte Cmd { get; set; }

        public byte Rw { get; set; }

        public byte[] Payload { get; set; }

        public byte SlaveAddress
        {
            get => Cmd;
            set => Cmd = value;
        }

        public byte FunctionCode
        {
            get => Rw;
            set => Rw = value;
        }

        public ushort TransactionId { get; set; }

        public byte[] MessageFrame
        {
            get
            {
                var frame = new List<byte> { Cmd, Rw };
                ushort len = (ushort)(Payload?.Length ?? 0);
                frame.AddRange(BitConverter.GetBytes(len).Reverse()); // Big-Endian
                if (Payload != null)
                {
                    frame.AddRange(Payload);
                }
                return frame.ToArray();
            }
        }

        public byte[] ProtocolDataUnit => MessageFrame;

        public void Initialize(byte[] frame)
        {
            if (frame == null) throw new ArgumentNullException(nameof(frame));
            if (frame.Length < 4) throw new FormatException("Frame too short for CustomMessage.");

            Cmd = frame[0];
            Rw = frame[1];
            ushort len = (ushort)((frame[2] << 8) | frame[3]);

            if (frame.Length < 4 + len) throw new FormatException("Frame length mismatch.");

            Payload = frame.Skip(4).Take(len).ToArray();
        }
    }
}
