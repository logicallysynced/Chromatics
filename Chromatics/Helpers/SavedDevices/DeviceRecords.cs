#nullable enable
using System;
using System.Collections.Generic;

namespace Chromatics.Helpers.SavedDevices
{
    /// <summary>
    /// What <c>devices.chromatics4</c> holds: which saved layers belong to
    /// which physical device.
    /// </summary>
    public sealed class DeviceRecords
    {
        public int schemaVersion { get; set; } = 1;

        /// <summary>The matching window has been shown, so it must not open by itself again.</summary>
        public bool asked { get; set; }

        public List<DeviceRecord> devices { get; set; } = [];
    }

    public sealed record DeviceRecord
    {
        // Can hold a serial number or network address. LogRedactor looks for this name.
        public string hardwareId { get; set; } = "";
        public Guid guid { get; set; }
        public string name { get; set; } = "";
        public string manufacturer { get; set; } = "";
        public string deviceType { get; set; } = "";

        /// <summary>No saved layers matched its name, so it can still take over another device's layers.</summary>
        public bool isNew { get; set; }
    }
}
