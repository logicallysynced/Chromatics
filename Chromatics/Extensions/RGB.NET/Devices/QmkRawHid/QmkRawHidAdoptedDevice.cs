namespace Chromatics.Extensions.RGB.NET.Devices.QmkRawHid
{
    /// <summary>A QMK keyboard the user chose, saved by what stays the same in another USB port.</summary>
    public class QmkRawHidAdoptedDevice
    {
        public int VendorId { get; set; }
        public int ProductId { get; set; }
        public string Manufacturer { get; set; }
        public string Product { get; set; }
    }
}
