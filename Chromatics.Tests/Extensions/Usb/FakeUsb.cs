using Chromatics.Extensions.RGB.NET.Devices;
using Chromatics.Helpers;
using HidSharp;

namespace Chromatics.Tests.Extensions.Usb;

/// <summary>USB ports that exist only in memory.</summary>
internal sealed class FakeUsbBus(FakeUsbBus.Ports ports) : UsbBus(ports)
{
    public FakeUsbBus() : this(new Ports()) { }

    public override TimeSpan SettleTime => TimeSpan.FromMilliseconds(20);

    public override TimeSpan RetryInterval => TimeSpan.FromMilliseconds(300);

    public void Plug(params FakeUsbDevice[] devices) => ports.Change(list => list.AddRange(devices));

    public void Unplug(FakeUsbDevice device)
    {
        device.PullCable();
        ports.Change(list => list.Remove(device));
    }

    public override bool TryReadCapabilities(HidDevice device, out HidCapabilities.HIDP_CAPS capabilities)
    {
        capabilities = ((FakeUsbDevice)device).Capabilities;
        ((FakeUsbDevice)device).Reads++;
        return !((FakeUsbDevice)device).IsUnreadable;
    }

    public override IHidControl? OpenControl(HidDevice device) => ((FakeUsbDevice)device).OpenControl();

    internal sealed class Ports : DeviceList
    {
        private readonly List<FakeUsbDevice> _devices = [];

        public override bool AreDriversBeingInstalled => false;

        public override IEnumerable<Device> GetAllDevices()
        {
            lock (_devices) return [.. _devices];
        }

        public void Change(Action<List<FakeUsbDevice>> change)
        {
            lock (_devices) change(_devices);
            RaiseChanged();
        }
    }
}

/// <summary>One USB interface. What it does with a report is up to the simulator of the hardware.</summary>
internal abstract class FakeUsbDevice(string path, int vendorId, int productId, string maker, string product) : HidDevice
{
    private readonly List<FakeStream> _streams = [];
    private int _controls;
    private bool _isGone;

    public abstract HidCapabilities.HIDP_CAPS Capabilities { get; }

    /// <summary>How often an app opened it.</summary>
    public int Opens { get; private set; }

    public int OpenNow
    {
        get { lock (_streams) return _streams.Count + _controls; }
    }

    /// <summary>Another app holds it.</summary>
    public bool IsBlocked { get; set; }

    /// <summary>Windows does not say what the interface is for.</summary>
    public volatile bool IsUnreadable;

    /// <summary>How often it was asked what it is for.</summary>
    public volatile int Reads;

    /// <summary>Thrown by the next writes, one each. Null lets a write through.</summary>
    public Queue<Exception?> WriteErrors { get; } = new();

    public override string DevicePath => path;
    public override int VendorID => vendorId;
    public override int ProductID => productId;
    public override int ReleaseNumberBcd => 0;
    public override string GetManufacturer(GetStringFlags flags) => maker;
    public override string GetProductName(GetStringFlags flags) => product;
    public override string GetSerialNumber(GetStringFlags flags) => "";
    public override string GetFriendlyName() => product;
    public override string GetFileSystemName() => path;
    public override int GetMaxInputReportLength() => Capabilities.InputReportByteLength;
    public override int GetMaxOutputReportLength() => Capabilities.OutputReportByteLength;
    public override int GetMaxFeatureReportLength() => Capabilities.FeatureReportByteLength;

    /// <returns>The answer, or null for none. Both with the report id in front.</returns>
    protected abstract byte[]? Receive(byte[] report);

    /// <summary>The same for a feature report, which Windows sends another way.</summary>
    protected virtual void ReceiveFeature(byte[] report) => throw new IOException("This interface takes no feature reports.");

    /// <summary>What the device says when it is asked for an input report.</summary>
    protected virtual byte[]? ReadInput() => null;

    protected virtual byte[]? ReadFeature() => null;

    /// <summary>Like <see cref="Receive"/>, for reports sent to the control endpoint.</summary>
    protected virtual void ReceiveControl(byte[] report) => throw new IOException("This interface takes no control reports.");

    public bool IsControlBlocked { get; init; }

    public IHidControl? OpenControl()
    {
        if (IsControlBlocked) return null;
        lock (_streams) _controls++;
        return new FakeControl(this);
    }

    /// <summary>An app gave up waiting for an answer.</summary>
    protected virtual void OnTimeout() { }

    private void FailIfAsked()
    {
        if (_isGone) throw new IOException("The device is not connected.");
        lock (WriteErrors)
            if (WriteErrors.TryDequeue(out var error) && error != null) throw error;
    }

    public void PullCable()
    {
        lock (_streams) _isGone = true;
    }

    // Windows gives each app that has the device open a copy of every answer.
    protected void Answer(byte[] report)
    {
        lock (_streams)
            foreach (var stream in _streams) stream.Add(report);
    }

    protected override DeviceStream OpenDeviceDirectly(OpenConfiguration openConfig) => throw new NotSupportedException();

    protected override DeviceStream OpenDeviceAndRestrictAccess(OpenConfiguration openConfig)
    {
        if (IsBlocked || _isGone) throw new IOException("in use");
        Opens++;
        var stream = new FakeStream(this);
        lock (_streams) _streams.Add(stream);
        return stream;
    }

    private sealed class FakeControl(FakeUsbDevice device) : IHidControl
    {
        private bool _isClosed;

        public void SetOutputReport(byte[] report)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            device.FailIfAsked();
            device.ReceiveControl([.. report]);
        }

        public bool TryGetInputReport(byte[] report)
        {
            if (_isClosed || device._isGone || device.ReadInput() is not { } answer) return false;
            answer.CopyTo(report, 0);
            return true;
        }

        public void Dispose()
        {
            if (_isClosed) return;
            _isClosed = true;
            lock (device._streams) device._controls--;
        }
    }

    private sealed class FakeStream(FakeUsbDevice device) : HidStream(device)
    {
        // Windows keeps the newest 32 reports.
        private readonly Queue<byte[]> _inbox = new();
        private volatile bool _isClosed;

        public override int ReadTimeout { get; set; } = 3000;
        public override int WriteTimeout { get; set; } = 3000;

        public void Add(byte[] report)
        {
            lock (_inbox)
            {
                _inbox.Enqueue(report);
                if (_inbox.Count > 32) _inbox.Dequeue();
                Monitor.PulseAll(_inbox);
            }
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            device.FailIfAsked();
            var answer = device.Receive(buffer[offset..(offset + count)]);
            if (answer != null) device.Answer(answer);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            try { return ReadNext(buffer, offset, count); }
            catch (TimeoutException)
            {
                device.OnTimeout();
                throw;
            }
        }

        private int ReadNext(byte[] buffer, int offset, int count)
        {
            lock (_inbox)
            {
                if (_inbox.Count == 0) Monitor.Wait(_inbox, ReadTimeout);
                if (!_inbox.TryDequeue(out var report)) throw new TimeoutException("Operation timed out.");
                var length = Math.Min(count, report.Length);
                report.AsSpan(0, length).CopyTo(buffer.AsSpan(offset));
                return length;
            }
        }

        public override void GetFeature(byte[] buffer, int offset, int count)
        {
            var answer = device.ReadFeature() ?? throw new IOException("This interface has no feature reports to read.");
            answer.AsSpan(0, Math.Min(count, answer.Length)).CopyTo(buffer.AsSpan(offset));
        }

        public override void SetFeature(byte[] buffer, int offset, int count)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            device.FailIfAsked();
            if (count < device.Capabilities.FeatureReportByteLength) throw new IOException("The report is too short.");
            device.ReceiveFeature(buffer[offset..(offset + count)]);
        }

        protected override void Dispose(bool disposing)
        {
            _isClosed = true;
            lock (device._streams) device._streams.Remove(this);
            base.Dispose(disposing);
        }
    }
}
