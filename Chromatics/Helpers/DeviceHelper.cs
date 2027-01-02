using Chromatics.Core;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Chromatics.Helpers
{
    /// <summary>A device whose saved layers belong to a name other than the one users see.</summary>
    public interface IIdentityNamed
    {
        string IdentityName { get; }
    }

    public static class DeviceHelper
    {
        /// <summary>The name a device's id is made from.</summary>
        public static string IdentityName(IRGBDeviceInfo info) =>
            info is IIdentityNamed named ? named.IdentityName : info.DeviceName;

        public static Guid GenerateDeviceGuid(string deviceName)
        {
            // Use MD5 hash to get a 16-byte hash of the string
            using (var provider = System.Security.Cryptography.MD5.Create())
            {
                byte[] inputBytes = System.Text.Encoding.Default.GetBytes(deviceName);
                byte[] hashBytes = provider.ComputeHash(inputBytes);
                // Generate a new Guid from the hash bytes
                return new Guid(hashBytes);
            }
        }

    }
}
