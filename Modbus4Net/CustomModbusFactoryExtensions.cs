using Modbus4Net.Device;
using Modbus4Net.Interfaces;
using Modbus4Net.IO;

namespace Modbus4Net
{
    public static class CustomModbusFactoryExtensions
    {
        /// <summary>
        /// Creates a custom transport.
        /// </summary>
        /// <param name="factory"></param>
        /// <param name="streamResource"></param>
        /// <returns></returns>
        public static ICustomTransport CreateCustomTransport(this IModbusFactory factory, IStreamResource streamResource)
        {
            return new CustomTransport(streamResource, factory, factory.Logger);
        }

        /// <summary>
        /// Creates a custom master.
        /// </summary>
        /// <param name="factory"></param>
        /// <param name="transport"></param>
        /// <returns></returns>
        public static ICustomMaster CreateCustomMaster(this IModbusFactory factory, ICustomTransport transport)
        {
            return new CustomMaster(transport);
        }
    }
}
