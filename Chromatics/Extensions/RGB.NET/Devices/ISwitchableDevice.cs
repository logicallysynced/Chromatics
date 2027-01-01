using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices
{
    /// <summary>
    /// A device of ours that the user can turn off and on by itself in the
    /// Mappings tab. <see cref="Core.RGBController"/> calls these in order.
    /// </summary>
    public interface ISwitchableDevice
    {
        /// <summary>
        /// Stops painting. Comes before the restore, so a late frame cannot
        /// land on top of it.
        /// </summary>
        void Pause();

        /// <summary>Puts back what the device showed before Chromatics.</summary>
        Task RestoreAsync() => Task.CompletedTask;

        /// <summary>
        /// Starts painting again. Comes before the first new frame, which the
        /// queue would drop while paused.
        /// </summary>
        void Resume();

        /// <summary>Whatever the device needs to show that first frame.</summary>
        Task WakeAsync() => Task.CompletedTask;
    }
}
