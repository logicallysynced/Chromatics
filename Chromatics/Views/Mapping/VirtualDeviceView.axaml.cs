using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Layers;
using Chromatics.Localization;
using Chromatics.ViewModels.Mapping;
using Chromatics.Views.Dialogs;
using System;

namespace Chromatics.Views.Mapping
{
    // Drag-to-reposition for non-keyboard keycaps. Keyboards use a fixed row
    // layout and don't allow drag. For other device types we stash the start
    // pointer position + initial X/Y on PointerPressed, update X/Y live on
    // PointerMoved, then commit to MappingLayers on PointerReleased so the
    // position survives app restart.
    //
    // Handlers are registered via AddHandler with handledEventsToo:true because
    // the keycap Button marks PointerPressed as handled during its own click
    // tracking — XAML-attached handlers with the default handledEventsToo=false
    // never fire. Catching on the UserControl also lets us observe the move
    // and release events that Avalonia routes through the captured Button's
    // ancestor chain.
    public partial class VirtualDeviceView : UserControl
    {
        private KeycapViewModel _dragKeycap;
        private KeycapViewModel _clickedKeycap;
        private Point _dragStartPoint;
        private double _dragStartKeycapX;
        private double _dragStartKeycapY;
        private bool _dragged;
        private bool _firstAttach = true;

        public VirtualDeviceView()
        {
            InitializeComponent();

            AddHandler(PointerPressedEvent,  OnAnyPointerPressed,  RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
            AddHandler(PointerMovedEvent,    OnAnyPointerMoved,    RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
            AddHandler(PointerReleasedEvent, OnAnyPointerReleased, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);

            AddHandler(KeyDownEvent, OnAnyKeyDown, RoutingStrategies.Tunnel);

            AttachedToVisualTree += OnAttached;
        }

        // See LayerListView.OnAttached: force the keycap ItemsControl to
        // regenerate its containers on first visual-tree attach. Same class of
        // Avalonia bug — an ItemsControl bound to a pre-populated collection
        // inside an initially-deselected TabItem can come up with empty
        // containers until a full re-realisation.
        private void OnAttached(object sender, VisualTreeAttachmentEventArgs e)
        {
            if (!_firstAttach) return;
            _firstAttach = false;

            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                var items = this.FindControl<ItemsControl>("KeycapItems");
                if (items == null) return;
                if (DataContext is not VirtualDeviceViewModel vm) return;
                items.ItemsSource = null;
                items.ItemsSource = vm.Keycaps;
            }, Avalonia.Threading.DispatcherPriority.Background);
        }

        private VirtualDeviceViewModel DeviceVm => DataContext as VirtualDeviceViewModel;

        private static Button FindKeycapButton(object source)
        {
            if (source is not Visual v) return null;
            var candidate = v as Button ?? v.FindAncestorOfType<Button>();
            return candidate != null && candidate.Classes.Contains("keycap") ? candidate : null;
        }

        private void OnAnyPointerPressed(object sender, PointerPressedEventArgs e)
        {
            if (_dragKeycap != null) return;

            var btn = FindKeycapButton(e.Source);
            if (btn == null) return;
            if (btn.DataContext is not KeycapViewModel keycap) return;

            // Track the pressed keycap for pick-mode click delivery regardless
            // of whether this device supports drag repositioning.
            _clickedKeycap = keycap;

            var device = DeviceVm;
            if (device == null || device.IsIdentifying || !device.SupportsDragReposition || !device.IsDraggable) return;

            var items = this.FindControl<ItemsControl>("KeycapItems");
            if (items == null) return;

            _dragKeycap = keycap;
            _dragStartPoint = e.GetPosition(items);
            _dragStartKeycapX = keycap.X;
            _dragStartKeycapY = keycap.Y;
            _dragged = false;
        }

        private void OnAnyPointerMoved(object sender, PointerEventArgs e)
        {
            if (_dragKeycap == null) return;

            var items = this.FindControl<ItemsControl>("KeycapItems");
            if (items == null) return;

            // Only track while the primary button is actually held. In Avalonia
            // a stray PointerMoved can arrive after the Button's click logic
            // has released capture — without this guard we'd "drag" the key
            // around as the cursor wanders.
            var props = e.GetCurrentPoint(items).Properties;
            if (!props.IsLeftButtonPressed)
            {
                CancelDrag();
                return;
            }

            var current = e.GetPosition(items);
            var dx = current.X - _dragStartPoint.X;
            var dy = current.Y - _dragStartPoint.Y;

            // 3px deadzone so a plain click doesn't register as a drag and
            // trigger a persist on every keycap press.
            if (!_dragged && Math.Abs(dx) < 3 && Math.Abs(dy) < 3) return;
            _dragged = true;

            double maxX = Math.Max(0, (DeviceVm?.Width  ?? double.MaxValue) - _dragKeycap.Width);
            double maxY = Math.Max(0, (DeviceVm?.Height ?? double.MaxValue) - _dragKeycap.Height);
            _dragKeycap.X = Math.Clamp(_dragStartKeycapX + dx, 0, maxX);
            _dragKeycap.Y = Math.Clamp(_dragStartKeycapY + dy, 0, maxY);

            // Prevent the Button from treating this as a hover/scroll gesture
            // once we've decided it's a drag.
            e.Handled = true;
        }

        private void OnAnyPointerReleased(object sender, PointerReleasedEventArgs e)
        {
            var clickedKeycap = _clickedKeycap;
            _clickedKeycap = null;

            if (_dragKeycap == null)
            {
                // No drag was in progress — this is a plain click. If a layer is
                // in edit mode, forward the led to MappingViewModel's PickKey.
                if (clickedKeycap != null)
                    DeviceVm?.InvokePickKey(clickedKeycap.LedType);
                return;
            }

            var keycap = _dragKeycap;
            var device = DeviceVm;
            var wasDragged = _dragged;

            _dragKeycap = null;
            _dragged = false;

            if (!wasDragged)
            {
                // Drag tracking started but never left the deadzone — treat as click.
                if (clickedKeycap != null)
                    DeviceVm?.InvokePickKey(clickedKeycap.LedType);
                return;
            }

            if (device == null) return;

            MappingLayers.SetDeviceKeyPosition(device.DeviceId, keycap.LedType, keycap.X, keycap.Y);
            // Save off the UI thread. The first save after a device's layout
            // mutates touches Newtonsoft reflection paths that haven't been
            // JIT'd yet (Dictionary<LedId, DeviceKeyPosition>), producing a
            // visible stutter on the first release. Subsequent saves reuse
            // cached contracts and are instant — and we don't need to block
            // the UI thread for either case since there's no read-back.
            System.Threading.Tasks.Task.Run(() => MappingLayers.SaveMappings());
            e.Handled = true;
        }

        private void CancelDrag()
        {
            _clickedKeycap = null;
            _dragKeycap = null;
            _dragged = false;
        }

        private void OnResetBrightnessClick(object sender, RoutedEventArgs e)
        {
            DeviceVm?.ResetBrightness();
        }

        private async void OnCopyLayersClick(object sender, RoutedEventArgs e)
        {
            var device = DeviceVm;
            if (device == null) return;
            var owner = this.FindAncestorOfType<Window>();
            if (owner == null) return;

            try
            {
                var dlg = new CopyLayersDialog(RGBController.GetLiveDevices(), device.DeviceId);
                await dlg.ShowDialog(owner);
                if (dlg.Applied) (owner.DataContext as Chromatics.ViewModels.MainWindowViewModel)?.Mapping.RefreshLayers();
            }
            catch (Exception ex) { Logger.WriteConsole(LoggerTypes.Error, $"Could not copy layers: {ex.Message}"); }
        }

        private async void OnResetLayoutClick(object sender, RoutedEventArgs e)
        {
            var device = DeviceVm;
            if (device == null) return;

            try
            {
                var loc = LocalizationService.Instance;
                bool confirmed = await DialogService.ConfirmAsync(loc["Reset key positions?"],
                    string.Format(loc["This moves every key of {0} back to where it started. This cannot be undone."], device.DeviceName),
                    loc["Reset"], loc["Cancel"]);
                if (confirmed) device.ResetOverrides();
            }
            catch (Exception ex) { Logger.WriteConsole(LoggerTypes.Error, $"Could not reset the keys: {ex.Message}"); }
        }

        // A click from the keyboard never reaches the pointer handlers.
        private void OnAnyKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is not (Key.Enter or Key.Space)) return;
            if (FindKeycapButton(e.Source)?.DataContext is not KeycapViewModel keycap) return;
            DeviceVm?.InvokePickKey(keycap.LedType);
            e.Handled = true;
        }
    }
}
