using System.Threading.Tasks;

namespace Modbus4Net.Interfaces
{
    public interface ICustomTransport : IModbusTransport
    {
        void DiscardInBuffer();

        bool CheckFrame { get; set; }

        bool ChecksumsMatch(IModbusMessage message, byte[] messageFrame);

        void IgnoreResponse();
    }
}
