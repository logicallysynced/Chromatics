using Chromatics.Extensions.RGB.NET;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Sharlayan;
using Sharlayan.Enums;
using Sharlayan.Models;
using Chromatics.Helpers;
using Chromatics.Layers;
using Chromatics.Interfaces;
using Chromatics.Enums;
using System.Threading;
using RGB.NET.Core;
using RGB.NET.Rendering;
using Chromatics.Extensions.RGB.NET.Decorators;
using Sharlayan.Core.Enums;

namespace Chromatics.Core
{
    public delegate void JobChanged();

    public static class GameController
    {
        private static LayerProcessorFactory _layerProcessorFactory;
        private static MemoryHandler _memoryHandler;
        public static event JobChanged jobChanged;
        private static LayerComparer comparer = new();
        private static CancellationTokenSource _GameConnectionCancellationTokenSource = new CancellationTokenSource();
        private static CancellationTokenSource _GameLoopCancellationTokenSource = new CancellationTokenSource();
        private static CancellationTokenSource _masterCancellationToken = new CancellationTokenSource();
        private static Actor.Job _currentJob;
        private static SharlayanConfiguration _configuration;
        private static readonly int _loopInterval = 200;
        // Poll quickly for the first minute, then back off — if the user hasn't
        // launched FFXIV yet, they're unlikely to launch in the next few seconds,
        // and scanning the full OS process list 6 times a minute forever is waste.
        private static readonly int _connectionInterval = 10000;       // first minute
        private static readonly int _connectionIntervalSlow = 30000;   // after first minute
        private static readonly int _fastAttemptThreshold = 6;         // ~60s at 10s cadence
        private static int _connectionAttempts = 0;
        // `-1` is the sentinel meaning "no active FFXIV process". Default-int `0`
        // would slip past the `!= -1` guard in StopGameLoop and call into Sharlayan
        // before a connection was ever established.
        private static int activeProcessId = -1;
        private static bool gameConnected;
        private static int _consecutiveTickFaults;
        private static bool gameSetup;
        private static bool _isInGame;
        private static bool _onTitle;
        private static bool wasPreviewed;
        // Title-screen detection debounce. The Sharlayan 9.0.36+ login-state
        // latch was expected to handle this upstream, but in practice the
        // title-detect branch below still trips during a zone transition
        // ("User on title or character screen" / "User logging in to FFXIV.."
        // fire back-to-back on a teleport). Belt-and-braces: require N
        // consecutive game-loop ticks of the title condition before flipping
        // state, so brief Entity-null windows during zone-in don't tear down
        // the in-game layer stack and fire BuildTitleScreenAnimation mid-
        // zone. A genuine logout / disconnect holds the condition for many
        // ticks so the debounce passes through.
        private static int _titleStateConsecutiveTicks;
        private const int TitleStateDebounceTicks = 5;
        // Set to true by Exit() before any teardown, so that concurrent loops on
        // the thread pool bail out before touching disposed CancellationTokenSources.
        private static volatile bool _isShuttingDown;
        // Serializes all CTS lifecycle operations (Cancel/Dispose/reassign) and
        // memory-handler teardown. Without this, GameLoop (thread pool) and Exit()
        // (UI thread) can race on StopGameLoop and hit ObjectDisposedException.
        private static readonly System.Threading.Lock _shutdownLock = new();
        public static System.Action OnGameExited { get; set; }

        // State predicate exposed so the Effects-tab Title Screen toggle
        // can decide whether re-enabling should immediately re-fire the
        // starfield (only meaningful when the user is currently on title).
        // For the game-connected check, use the existing IsGameConnected()
        // method below.
        public static bool IsOnTitle => _onTitle && !_isInGame;

        // (Re)build the title-screen starfield. Idempotent — first clears
        // any prior "title" tagged groups so re-calling stacks no
        // duplicates. Used by both the inline title-state transition (in
        // GameLoop) and the Effects-tab Title Screen toggle when the user
        // re-enables it while the game is still on title.
        public static void BuildTitleScreenAnimation()
        {
            if (!RGBController.GetEffectsSettings().effect_titlescreen) return;

            RGBController.StopTaggedEffects("title");

            var surface = RGBController.GetLiveSurfaces();
            if (surface == null) return;

            var devices = surface.GetDevices(RGBDeviceType.All);
            var palette = RGBController.GetActivePalette();
            var baseColor = ColorHelper.ColorToRGBColor(palette.MenuBase.Color);
            var highlightColors = new Color[] {
                ColorHelper.ColorToRGBColor(palette.MenuHighlight1.Color),
                ColorHelper.ColorToRGBColor(palette.MenuHighlight2.Color),
                ColorHelper.ColorToRGBColor(palette.MenuHighlight3.Color)
            };

            foreach (var device in devices)
            {
                // Per-device EffectLayer toggle from the Mappings tab silences
                // the title-screen animation on devices the user has unticked.
                // The earlier title-detection bug (chat-log race) is gone, so
                // it's safe to re-apply this filter at the initial build —
                // the title animation actually runs long enough now for the
                // filter to matter.
                var deviceGuid = RGBController.GetDeviceGuid(device);
                if (deviceGuid != Guid.Empty
                    && !MappingLayers.IsDeviceEffectsEnabled(deviceGuid))
                    continue;

                var ledgroup = new EffectLedGroup(surface, device.Leds);

                // numberOfLeds = ceil(count/4) with a floor of 1 — makes the
                // animation actually pick a "star" on 1–3 LED devices (Hue,
                // DualShock 4 lightbar, single-LED accessories) where the
                // old `count/4` rounded down to 0 and no LED ever entered
                // the fade cycle. With 1 star on a 1-LED device, that LED
                // becomes the star and cycles through highlight colours.
                int starCount = Math.Max(1, ledgroup.Count() / 4);
                var starfield = new StarfieldDecorator(ledgroup, starCount, 10, 500, highlightColors, surface, false, baseColor);
                ledgroup.ZIndex = EffectZIndex.TitleScreen;

                ledgroup.Brush = new SolidColorBrush(baseColor);
                ledgroup.AddDecorator(starfield);

                RGBController.RegisterTaggedEffect("title", deviceGuid, ledgroup);
            }
        }

        // Per-device builder used by RGBController.SyncTaggedEffectsForDevice
        // when the user re-enables effects on a specific device while the
        // title-screen animation is currently running. Mirrors the foreach
        // body of BuildTitleScreenAnimation but for one device only.
        internal static void BuildTitleEffectForDeviceInternal(RGB.NET.Core.IRGBDevice device, Guid deviceGuid)
        {
            if (!RGBController.GetEffectsSettings().effect_titlescreen) return;

            var surface = RGBController.GetLiveSurfaces();
            if (surface == null || device == null) return;

            var palette = RGBController.GetActivePalette();
            var baseColor = ColorHelper.ColorToRGBColor(palette.MenuBase.Color);
            var highlightColors = new Color[] {
                ColorHelper.ColorToRGBColor(palette.MenuHighlight1.Color),
                ColorHelper.ColorToRGBColor(palette.MenuHighlight2.Color),
                ColorHelper.ColorToRGBColor(palette.MenuHighlight3.Color)
            };

            var ledgroup = new EffectLedGroup(surface, device.Leds);

            // See BuildTitleScreenAnimation for the floor-of-1 rationale.
            int starCount = Math.Max(1, ledgroup.Count() / 4);
            var starfield = new StarfieldDecorator(ledgroup, starCount, 10, 500, highlightColors, surface, false, baseColor);
            ledgroup.ZIndex = EffectZIndex.TitleScreen;

            ledgroup.Brush = new SolidColorBrush(baseColor);
            ledgroup.AddDecorator(starfield);

            RGBController.RegisterTaggedEffect("title", deviceGuid, ledgroup);
        }

        public static void Setup()
        {
            if (gameSetup) return;

            _layerProcessorFactory = LayerProcessorFactory.Instance;
            comparer = new LayerComparer();


            if (!gameConnected)
            {
                RGBController.StopEffects();
                RGBController.RunStartupEffects();
                Task.Run(() => GameConnectionLoop(_GameConnectionCancellationTokenSource.Token))
                    .ContinueWith(
                        t => Logger.WriteConsole(LoggerTypes.Error, $"GameConnectionLoop faulted: {t.Exception?.GetBaseException()}"),
                        TaskContinuationOptions.OnlyOnFaulted);
            }

            gameSetup = true;
        }

        public static void Exit()
        {
            lock (_shutdownLock)
            {
                if (_isShuttingDown) return;
                _isShuttingDown = true;

                // Cancel tokens but do NOT dispose: in-flight background tasks may
                // still observe these CancellationTokenSources briefly after Exit()
                // returns, and Dispose() would make that a hard crash. The CTSes
                // hold no unmanaged resources; the process is exiting, so the GC
                // reclaims them shortly.
                SafeCancel(_GameConnectionCancellationTokenSource);
                SafeCancel(_GameLoopCancellationTokenSource);
                SafeCancel(_masterCancellationToken);

                _memoryHandler?.Dispose();
                _memoryHandler = null;

                if (activeProcessId != -1)
                {
                    SharlayanMemoryManager.Instance.RemoveHandler(activeProcessId);
                    activeProcessId = -1;
                }

                _configuration?.ProcessModel?.Process?.Dispose();
                _configuration = null;

                _layerProcessorFactory?.DisposeAll();
            }
        }

        public static void Stop(bool reconnect = false)
        {
            RGBController.StopEffects();
            Logger.WriteConsole(LoggerTypes.FFXIV, @"Stopping FFXIV Connection..");

            if (jobChanged != null)
            {
                foreach (Delegate d in jobChanged.GetInvocationList())
                {
                    jobChanged -= (JobChanged)d;
                }
            }

            StopGameLoop(reconnect);
            SafeCancel(_GameConnectionCancellationTokenSource);
        }

        public static bool IsGameConnected()
        {
            return gameConnected;
        }

        public static MemoryHandler GetGameData()
        {
            if (gameSetup && gameConnected)
                return _memoryHandler;

            return null;
        }

        public static Process GetGameProcess()
        {
            if (gameSetup && gameConnected)
                return _memoryHandler?.Configuration?.ProcessModel?.Process;

            return null;
        }

        public static Actor.Job GetCurrectJob()
        {
            if (gameSetup && gameConnected)
            {
                var handler = _memoryHandler;
                if (handler?.Reader != null && handler.Reader.CanGetActors())
                {
                    var getCurrentPlayer = handler.Reader.GetCurrentPlayer();
                    if (getCurrentPlayer.Entity != null)
                    {
                        return getCurrentPlayer.Entity.Job;
                    }
                }
            }

            return Actor.Job.Unknown;
        }

        private static void StartGameLoop()
        {
            lock (_shutdownLock)
            {
                if (_isShuttingDown) return;

                try { _GameLoopCancellationTokenSource.Dispose(); } catch (ObjectDisposedException) { }
                _GameLoopCancellationTokenSource = new CancellationTokenSource();
                var loopToken = _GameLoopCancellationTokenSource.Token;
                Task.Run(() => GameLoop(loopToken))
                    .ContinueWith(
                        // Full exception detail, not just the message - the
                        // CHROMATICS-1D report arrived stackless because this
                        // logged GetBaseException().Message alone, which made
                        // the fault undiagnosable.
                        t => Logger.WriteConsole(LoggerTypes.Error, $"GameLoop faulted: {t.Exception?.GetBaseException()}"),
                        TaskContinuationOptions.OnlyOnFaulted);
            }
        }

        private static void StopGameLoop(bool reconnect = false)
        {
            lock (_shutdownLock)
            {
                if (_isShuttingDown && !reconnect)
                {
                    // Exit() owns the final teardown; don't race it from here.
                    return;
                }

                SafeCancel(_GameLoopCancellationTokenSource);

                _memoryHandler?.Dispose();
                _memoryHandler = null;

                if (activeProcessId != -1)
                {
                    SharlayanMemoryManager.Instance.RemoveHandler(activeProcessId);
                    activeProcessId = -1;
                }

                // `_configuration` is only assigned once we've successfully connected to
                // FFXIV, so this can run with it still null (game was never running, or
                // a prior StopGameLoop nulled it out already).
                _configuration?.ProcessModel?.Process?.Dispose();
                _configuration = null;

                // Same rationale as `_configuration` — Setup() may not have run if the
                // user exits from the first-run wizard or during early startup errors.
                _layerProcessorFactory?.DisposeAll();

                if (reconnect && !_isShuttingDown)
                {
                    try { _GameConnectionCancellationTokenSource.Dispose(); } catch (ObjectDisposedException) { }
                    _GameConnectionCancellationTokenSource = new CancellationTokenSource();
                    var reconnectToken = _GameConnectionCancellationTokenSource.Token;

                    RGBController.StopEffects();
                    RGBController.RunStartupEffects();
                    Task.Run(() => GameConnectionLoop(reconnectToken))
                        .ContinueWith(
                            t => Logger.WriteConsole(LoggerTypes.Error, $"GameConnectionLoop (reconnect) faulted: {t.Exception?.GetBaseException()}"),
                            TaskContinuationOptions.OnlyOnFaulted);
                }
            }
        }

        private static void SafeCancel(CancellationTokenSource cts)
        {
            if (cts == null) return;
            try { cts.Cancel(); }
            catch (ObjectDisposedException) { }
        }

        private static async Task GameLoop(CancellationToken cancellationToken)
        {
            // Fresh loop, fresh strike count - the field is static, so a
            // count carried over from a previous session would trip the
            // persistent-failure fallback early on reconnect.
            _consecutiveTickFaults = 0;

            while (!cancellationToken.IsCancellationRequested && !_isShuttingDown)
            {
                // One bad iteration must not kill lighting for the whole
                // session. The try covers the WHOLE body - IsGameRunning's
                // process enumeration and the disconnect branch included -
                // because the CHROMATICS-1D fault escaped the task from
                // outside GameProcessLayers (whose own catch now rethrows
                // here so this is the single fault-policy point). GDI+
                // reports many non-memory failures as OutOfMemoryException;
                // that report hit exactly that shape with 25GB of RAM free.
                // The first and final failures forward to Sentry with the
                // full stack; interim retries only log locally. Ten
                // consecutive failures means the fault is persistent: fall
                // back to the disconnect path so the reconnect loop takes
                // over cleanly instead of a dead task.
                try
                {
                    if (IsGameRunning())
                    {
                        GameProcessLayers();
                        _consecutiveTickFaults = 0;
                    }
                    else
                    {
                        gameConnected = false;
                        _isInGame = false;
                        _onTitle = false;
                        _consecutiveTickFaults = 0;

                        Logger.WriteConsole(LoggerTypes.FFXIV, @"Lost connection to FFXIV. Will attempt to reconnect.");

                        if (AppSettings.GetSettings().closeWithGame)
                        {
                            Logger.WriteConsole(LoggerTypes.FFXIV, "Closing Chromatics (Close with Game is enabled).");
                            OnGameExited?.Invoke();
                        }

                        if (!_isShuttingDown)
                            StopGameLoop(true);

                        break;
                    }
                }
                catch (Exception ex)
                {
                    _consecutiveTickFaults++;
                    bool givingUp = _consecutiveTickFaults >= 10;
                    Logger.WriteConsole(LoggerTypes.Error,
                        $"GameLoop tick failed ({_consecutiveTickFaults} consecutive): {ex}",
                        forwardToSentry: givingUp || _consecutiveTickFaults == 1);

                    if (givingUp)
                    {
                        Logger.WriteConsole(LoggerTypes.Error,
                            "GameLoop is failing persistently; dropping the game connection to recover.");
                        _consecutiveTickFaults = 0;
                        gameConnected = false;
                        _isInGame = false;
                        _onTitle = false;

                        if (!_isShuttingDown)
                            StopGameLoop(true);

                        break;
                    }
                }

                if (cancellationToken.IsCancellationRequested || _isShuttingDown)
                    break;

                // Wait for the interval before continuing
                var delay = _loopInterval;

                await Task.Delay(delay, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                if (cancellationToken.IsCancellationRequested || _isShuttingDown) break;

            }
        }

        private static async Task GameConnectionLoop(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested && !_isShuttingDown)
            {
                if (gameConnected)
                {
                    break;
                }
                else
                {
                    ConnectFFXIVClient();

                    // The game can start or close without Chromatics ever attaching.
                    RGBController.Control.Update();
                }

                if (cancellationToken.IsCancellationRequested || _isShuttingDown)
                    break;

                var delay = _connectionAttempts >= _fastAttemptThreshold
                    ? _connectionIntervalSlow
                    : _connectionInterval;

                await Task.Delay(delay, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                if (cancellationToken.IsCancellationRequested || _isShuttingDown) break;
            }
        }

        public static bool IsGameRunning()
        {
            var processes = Process.GetProcessesByName("ffxiv_dx11");
            try
            {
                return processes.Length > 0;
            }
            finally
            {
                foreach (var p in processes) p.Dispose();
            }
        }

        private static void ConnectFFXIVClient()
        {
            try
            {
                if (_isShuttingDown) return;

                if (_connectionAttempts < 1)
                {
                    Logger.WriteConsole(LoggerTypes.FFXIV, @"Attempting to attach to FFXIV..");
                }

                if (_connectionAttempts == 5)
                {
                    Logger.WriteConsole(LoggerTypes.FFXIV, @"Cannot find FFXIV process. Is the game running?");
                    Logger.WriteConsole(LoggerTypes.FFXIV, @"Attempting to attach to FFXIV..");
                }

                _connectionAttempts++;

                Debug.WriteLine(@"Attempting to attach to FFXIV. Attempt: " + _connectionAttempts);

                var processes = Process.GetProcessesByName("ffxiv_dx11");
                if (processes.Length > 0)
                {
                    // Dispose any extra Process handles we won't use. processes[0] is
                    // handed off to Sharlayan below and kept alive for the session.
                    for (int i = 1; i < processes.Length; i++) processes[i].Dispose();

                    var process = processes[0];
                    var processModel = new ProcessModel
                    {
                        Process = process
                    };

                    _configuration = new SharlayanConfiguration
                    {
                        ProcessModel = processModel,
                        GameLanguage = GameLanguage.English,
                    };

                    try
                    {
                        _memoryHandler = SharlayanMemoryManager.Instance.AddHandler(_configuration);
                    }
                    catch (Exception ex)
                    {
                        // Sharlayan throws Win32Exception(5) / UnauthorizedAccessException
                        // when opening FFXIV's process memory without admin rights.
                        // Normally AdminElevationHelper relaunches us as admin, but
                        // that path is skipped under a debugger. Swallow and keep
                        // trying so the UI/effects still work.
                        if (_connectionAttempts <= 1)
                            Logger.WriteConsole(LoggerTypes.FFXIV,
                                $"Cannot attach to FFXIV memory: {ex.Message}. Run Chromatics as Administrator to enable game-state effects.");
                        return;
                    }

                    gameConnected = true;
                    activeProcessId = _configuration.ProcessModel.ProcessID;

                }

                if (gameConnected)
                {
                    Logger.WriteConsole(LoggerTypes.FFXIV, @"Attached to FFXIV.");
                    _connectionAttempts = 0;

                    SafeCancel(_GameConnectionCancellationTokenSource);
                    RGBController.StopEffects(gameFirstConnected: true);
                    RGBController.ResetLayerGroups();
                    StartGameLoop();

                    Debug.WriteLine(@"Scanning memory..");
#if DEBUG
                    Thread.Sleep(1000);
                    foreach (var location in _memoryHandler.Scanner.Locations)
                    {
                        Debug.WriteLine($"Found {location.Key}. Location: {location.Value.GetAddress().ToInt64():X}");
                    }
#endif

                    GC.Collect();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(@"Exception: " + ex.Message);

                if (ex.Message == "Access is denied.")
                {
                    Logger.WriteConsole(LoggerTypes.Error, @"Unable to attach to FFXIV process. Are you running Chromatics as an administrator?");
                    Logger.WriteConsole(LoggerTypes.Error, @"Please restart Chromatics and try again.");
                }
            }

        }

        private static void GameProcessLayers()
        {
            if (!gameConnected || _isShuttingDown) return;

            // Snapshot the handler reference so Dispose() on another thread can't
            // null it between our own reads below. The broad catch at the end is
            // still kept as a belt-and-braces safety net.
            var handler = _memoryHandler;
            if (handler == null) return;

            try
            {
                //Check if game has logged in

                if (handler.Reader != null && handler.Reader.CanGetActors() && handler.Reader.CanGetChatLog())
                {
                    var getCurrentPlayer = handler.Reader.GetCurrentPlayer();
                    var isLoggedIn = handler.Reader.GetGameState().IsLoggedIn;

                    // Title-screen detection: player entity not loaded AND
                    // not logged in. Debounced via _titleStateConsecutiveTicks
                    // so a brief Entity-null window during zone-in doesn't
                    // tear down the in-game layer stack and fire
                    // BuildTitleScreenAnimation mid-zone. A genuine logout
                    // / disconnect holds the condition for many ticks so
                    // the debounce passes through.
                    if (getCurrentPlayer.Entity == null && !isLoggedIn)
                    {
                        _titleStateConsecutiveTicks++;
                        // If we were already in-game and this is a transient
                        // hit (under the debounce threshold), leave state
                        // alone — the rest of Process tolerates a null
                        // Entity on this tick via per-call null checks.
                        if (_isInGame && _titleStateConsecutiveTicks < TitleStateDebounceTicks)
                        {
                            return;
                        }

                        //Game is on Main Menu or Character Screen (cold start
                        //or confirmed sustained title state).
                        if (!_onTitle || wasPreviewed)
                        {
                            RGBController.StopEffects();
                            RGBController.ResetLayerGroups();

                            BuildTitleScreenAnimation();

                            Debug.WriteLine(@"User on title or character screen");

                            _layerProcessorFactory.DisposeAll();
                            GC.Collect();

                            _onTitle = true;
                            wasPreviewed = false;
                        }

                        _isInGame = false;

                    }
                    else
                    {
                        //Character has logged in
                        _titleStateConsecutiveTicks = 0;
                        _isInGame = true;

                        if (_onTitle)
                        {
                            Debug.WriteLine(@"User logging in to FFXIV..");

                            RGBController.StopEffects();
                            RGBController.ResetLayerGroups();
                            _onTitle = false;
                            GC.Collect();
                        }

                    }

                }

                if (!_isInGame) return;

                //Event Delegates
                if (handler.Reader != null && handler.Reader.CanGetActors())
                {
                    var getCurrentPlayer = handler.Reader.GetCurrentPlayer();
                    if (getCurrentPlayer.Entity != null)
                    {
                        if (getCurrentPlayer.Entity.Job != _currentJob)
                        {
                            jobChanged?.Invoke();
                            _currentJob = getCurrentPlayer.Entity.Job;
                        }
                    }
                }

                //Process All Layers
                var _layers = MappingLayers.GetLayers();
                _layerProcessorFactory.ForgetDeletedLayers(_layers.Keys);
                Chromatics.Layers.RaidEffectProcessor.Instance.Update();

                foreach (IMappingLayer layer in _layers.Values.OrderBy(x => x.zindex, comparer))
                {
                    layer.BeginFrame();
                    switch (layer.rootLayerType)
                    {
                        case LayerType.BaseLayer:
                            var baseProcessor = _layerProcessorFactory.GetProcessor((BaseLayerType)layer.layerTypeindex);
                            if (layer.requestUpdate)
                            {
                                var liveGroups = RGBController.GetLiveLayerGroups();
                                if (liveGroups.TryGetValue(layer.layerID, out var prevBaseGroups))
                                {
                                    foreach (var g in prevBaseGroups)
                                    {
                                        g?.RemoveAllDecorators();
                                        g?.Detach();
                                    }
                                    liveGroups.TryRemove(layer.layerID, out _);
                                }
                            }
                            baseProcessor.Process(layer);
                            // Raid effect overlay runs on every base layer regardless of
                            // its subtype. The processor manages its own EffectLedGroup at a
                            // higher ZIndex so it visibly overrides whichever base layer
                            // the user has chosen when the conditions are met.
                            Chromatics.Layers.RaidEffectProcessor.Instance.Process(layer);
                            break;

                        case LayerType.DynamicLayer:
                            var dynamicProcessor = _layerProcessorFactory.GetProcessor((DynamicLayerType)layer.layerTypeindex);
                            if (layer.requestUpdate)
                            {
                                // Generically detach whatever groups the previous processor
                                // registered for this layerID so they don't persist on the
                                // surface after a type switch.
                                var liveGroups = RGBController.GetLiveLayerGroups();
                                if (liveGroups.TryGetValue(layer.layerID, out var prevGroups))
                                {
                                    foreach (var g in prevGroups)
                                        g?.Detach();
                                    liveGroups.TryRemove(layer.layerID, out _);
                                }
                                // Per-processor model cleanup (overridden on JobGaugeA/B/C).
                                foreach (var p in _layerProcessorFactory.GetActiveDynamicProcessors())
                                    if (p != dynamicProcessor)
                                        p.CleanupLayer(layer.layerID);
                            }
                            dynamicProcessor.Process(layer);

                            // Safety net for the "bleed off doesn't re-apply on re-enable"
                            // path. When the user toggles a non-bleed dynamic layer off then
                            // back on, the processor rebuilds its ledgroups and calls
                            // Attach(surface). RGB.NET's RGBSurface.Attach is a no-op when
                            // the group is already attached, so a group that wound up
                            // attached at a stale ZIndex slot (or that another processor's
                            // surface.Updating hook left detached for a frame) stays in the
                            // wrong place and the base layer paints over it. Forcing a
                            // Detach + Attach for every live group of an enabled dynamic
                            // layer this tick re-inserts each group in the correct ZIndex
                            // slot, so the dynamic always wins against the base.
                            if (layer.Enabled)
                            {
                                var liveGroupsPost = RGBController.GetLiveLayerGroups();
                                var surfaceRef = RGBController.GetLiveSurfaces();
                                if (surfaceRef != null && liveGroupsPost.TryGetValue(layer.layerID, out var postGrps))
                                {
                                    foreach (var g in postGrps)
                                    {
                                        if (g == null) continue;
                                        g.Detach();
                                        g.Attach(surfaceRef);
                                    }
                                }
                            }

                            // Raid highlight overlay runs only for highlight-class dynamic
                            // layers so it overrides Highlight, JobClassesHighlight, and
                            // ReactiveWeatherHighlight on the user's selected keys. Other
                            // dynamic types (gauges, trackers, castbars) are left alone —
                            // overlaying them would clobber meaningful gameplay data.
                            var dynamicType = (DynamicLayerType)layer.layerTypeindex;
                            if (dynamicType == DynamicLayerType.Highlight ||
                                dynamicType == DynamicLayerType.JobClassesHighlight ||
                                dynamicType == DynamicLayerType.ReactiveWeatherHighlight)
                            {
                                Chromatics.Layers.RaidEffectHighlightProcessor.Instance.Process(layer);
                            }
                            else
                            {
                                Chromatics.Layers.RaidEffectHighlightProcessor.Instance.CleanupLayer(layer.layerID);
                            }
                            break;

                        case LayerType.EffectLayer:
                            // requestUpdate-driven detach for effect-class
                            // ledgroups. Mirrors the equivalent block on
                            // BaseLayer / DynamicLayer above. Without this,
                            // toggling the per-device EffectLayer enable
                            // checkbox left effect groups (DutyFinderBell,
                            // DamageFlash, Cutscene, Vegas, …) sitting on the
                            // surface with their last brush state — visible
                            // as a "frozen effect" obscuring the underlying
                            // base / dynamic painting until something else
                            // detached them.
                            if (layer.requestUpdate)
                            {
                                var effectLiveGroups = RGBController.GetLiveLayerGroups();
                                if (effectLiveGroups.TryGetValue(layer.layerID, out var prevEffectGroups))
                                {
                                    foreach (var g in prevEffectGroups)
                                    {
                                        g?.RemoveAllDecorators();
                                        g?.Detach();
                                    }
                                    effectLiveGroups.TryRemove(layer.layerID, out _);
                                }
                            }
                            var effectProcessors = EffectLayerProcessorFactory.GetProcessors();
                            foreach (var effectProcessor in effectProcessors)
                            {
                                effectProcessor.Value.Process(layer);
                            }
                            break;
                    }
                }
            }
            catch (Exception)
            {
                // Rethrow so GameLoop's per-tick handler - the single fault
                // policy point - counts, logs the full exception, and decides
                // between retry and reconnect. Swallowing here hid every
                // processing fault in Release builds (the old Debug.WriteLine
                // compiles away), which is how CHROMATICS-1D class failures
                // stayed invisible until one escaped and killed the task.
                throw;
            }


        }

        private static void OnPreviewTriggered()
        {
            if (!gameConnected) return;

            if (!wasPreviewed)
                wasPreviewed = true;
        }
    }
}
