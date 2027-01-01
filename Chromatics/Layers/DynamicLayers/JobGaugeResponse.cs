using RGB.NET.Core;

namespace Chromatics.Layers
{
    /// <summary>A gauge value and the colours to show it in.</summary>
    public class JobGaugeResponse
    {
        public int minValue { get; set; } = 0;
        public int maxValue { get; set; }
        public int currentValue { get; set; }
        public Color fullColor { get; set; }
        public Color emptyColor { get; set; }
        public bool direction { get; set; }
        public int offset { get; set; } = 0;
    }
}
