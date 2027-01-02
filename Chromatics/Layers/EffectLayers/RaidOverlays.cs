#nullable enable

using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Chromatics.Layers
{
    /// <summary>
    /// Paints raid scenes over the background of each device. The groups are its
    /// own and not in RGBController.GetLiveLayerGroups(), so changing a layer's
    /// type leaves them alone.
    /// </summary>
    public sealed class RaidOverlays(RGBSurface surface) : IDisposable
    {
        // Above the highlighted keys of a raid (600) and below the whole-device
        // effects in EffectZIndex.
        private const int FlashZIndex = 700;

        private readonly Dictionary<int, Overlay> _overlays = new();

        // Base processors attach their group again every tick, so it is taken off
        // before every render too. Otherwise the background flickers through.
        private readonly HashSet<int> _suppressedLayerIds = new();
        private readonly Lock _suppressLock = new();
        private bool _hookedUpdating;

        private sealed class Overlay(EffectLedGroup group)
        {
            public EffectLedGroup Group { get; } = group;
            public RaidScene Scene { get; set; }
            public RunningEffect? Running { get; set; }
        }

        /// <summary>Shows a scene on one layer's lights, and leaves it alone if it already does.</summary>
        public void Show(int layerId, int zIndex, Led[] leds, RaidScene scene)
        {
            // The device is unplugged.
            if (leds.Length == 0)
            {
                Hide(layerId);
                return;
            }

            if (!_overlays.TryGetValue(layerId, out var overlay))
            {
                var group = new EffectLedGroup(surface, leds);
                group.Detach();
                _overlays[layerId] = overlay = new Overlay(group);
            }
            else if (!overlay.Group.SequenceEqual(leds))
            {
                // A device that was plugged in again has new lights, and some effects
                // keep painting the ones they started with.
                Stop(overlay);
                overlay.Group.SetLeds(leds);
            }

            if (overlay.Scene != scene || overlay.Running is { IsOnGroup: false })
            {
                Stop(overlay);
                Start(overlay, scene);
            }

            // An effect that paints lights itself leaves the group detached. A brush
            // on it would cover the layers under it.
            if (overlay.Group.Decorators.IsEmpty)
            {
                overlay.Group.ZIndex = scene.Kind == RaidSceneKind.RedFlash ? FlashZIndex : zIndex;
                if (overlay.Group.Surface == null) overlay.Group.Attach(surface);
            }

            SuppressBaseLayerGroups(layerId);
        }

        private void Start(Overlay overlay, RaidScene scene)
        {
            overlay.Scene = scene;
            if (scene.Effect is not { } effect)
            {
                overlay.Group.Brush = new SolidColorBrush(Rgb.Of(scene.Kind == RaidSceneKind.RedFlash ? 255 : 0, 0, 0));
                return;
            }

            overlay.Running = effect.Recipe.Start(overlay.Group, surface, effect.Colors(RGBController.GetActivePalette()));
            RGBController.AddRunningEffect(overlay.Group);
        }

        private static void Stop(Overlay overlay)
        {
            overlay.Running?.Stop();
            overlay.Running = null;
            overlay.Scene = default;
            RGBController.RemoveRunningEffect(overlay.Group);
        }

        public void Hide(int layerId)
        {
            bool wasSuppressed;
            lock (_suppressLock) wasSuppressed = _suppressedLayerIds.Remove(layerId);
            if (wasSuppressed) ResumeBackground(layerId);

            if (!_overlays.TryGetValue(layerId, out var overlay)) return;
            Stop(overlay);
            overlay.Group.Detach();
        }

        private void SuppressBaseLayerGroups(int layerId)
        {
            if (!_hookedUpdating)
            {
                surface.Updating += OnSurfaceUpdating;
                _hookedUpdating = true;
            }

            lock (_suppressLock) _suppressedLayerIds.Add(layerId);
            SuspendBackground(layerId);
        }

        /// <summary>Takes a background off the device and pauses animations that paint the lights themselves.</summary>
        internal static void SuspendBackground(int layerId)
        {
            if (!RGBController.GetLiveLayerGroups().TryGetValue(layerId, out var groups)) return;
            foreach (var group in groups)
            {
                group.Detach();
                foreach (var decorator in group.Decorators) decorator.IsEnabled = false;
            }
        }

        /// <summary>Lets the animations go on. The background attaches its own group on its next turn.</summary>
        internal static void ResumeBackground(int layerId)
        {
            if (!RGBController.GetLiveLayerGroups().TryGetValue(layerId, out var groups)) return;
            foreach (var group in groups)
                foreach (var decorator in group.Decorators) decorator.IsEnabled = true;
        }

        private void OnSurfaceUpdating(object? sender, SurfaceUpdateEventArgs args)
        {
            lock (_suppressLock)
                foreach (var id in _suppressedLayerIds) SuspendBackground(id);
        }

        public void Dispose()
        {
            if (_hookedUpdating) surface.Updating -= OnSurfaceUpdating;
            _hookedUpdating = false;
            foreach (var id in _overlays.Keys) Hide(id);
            _overlays.Clear();
        }
    }
}
