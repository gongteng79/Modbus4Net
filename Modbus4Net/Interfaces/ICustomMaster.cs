using System;
using System.Threading.Tasks;

namespace Modbus4Net.Interfaces
{
    public interface ICustomMaster : IDisposable
    {
        ICustomTransport Transport { get; }

        /// <summary>
        /// Executes a custom command.
        /// </summary>
        /// <param name="cmd">Command byte.</param>
        /// <param name="rw">Read/Write byte.</param>
        /// <param name="payload">Payload data.</param>
        /// <returns>Response payload.</returns>
        byte[] ExecuteCustomCommand(byte cmd, byte rw, byte[] payload);

        /// <summary>
        /// Executes a custom command asynchronously.
        /// </summary>
        /// <param name="cmd">Command byte.</param>
        /// <param name="rw">Read/Write byte.</param>
        /// <param name="payload">Payload data.</param>
        /// <returns>Response payload.</returns>
        Task<byte[]> ExecuteCustomCommandAsync(byte cmd, byte rw, byte[] payload);
    }
}
