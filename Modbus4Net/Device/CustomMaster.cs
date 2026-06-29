using Modbus4Net.Interfaces;
using Modbus4Net.Message;
using System;
using System.Threading.Tasks;

namespace Modbus4Net.Device
{
    public class CustomMaster : ICustomMaster
    {
        private readonly ICustomTransport _transport;

        public CustomMaster(ICustomTransport transport)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        }

        public ICustomTransport Transport => _transport;

        public byte[] ExecuteCustomCommand(byte cmd, byte rw, byte[] payload)
        {
            var request = new CustomMessage(cmd, rw, payload);
            var response = _transport.UnicastMessage<CustomMessage>(request);
            return response.Payload;
        }

        public async Task<byte[]> ExecuteCustomCommandAsync(byte cmd, byte rw, byte[] payload)
        {
            var request = new CustomMessage(cmd, rw, payload);
            var response = await _transport.UnicastMessageAsync<CustomMessage>(request);
            return response.Payload;
        }

        public void Dispose()
        {
            _transport.Dispose();
        }
    }
}
