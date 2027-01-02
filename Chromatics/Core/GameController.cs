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
        private static CancellationTokenSource _GameConnectionCancellationTokenSource = new CancellationTokenSource();
        private static CancellationTokenSource _GameLoopCancellationTokenSource = new CancellationTokenSource();
        private static CancellationTokenSource _masterCancellationToken = new CancellationTokenSource();
        private static volatile Actor.Job _currentJob;
        private static SharlayanConfiguration _configuration;
        private static readonly int _loopInterval = 200;
        // Poll quickly for the first minute, then back off - if the user hasn't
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
        private static bool _tickFaultReported;
        // How often the loop gave up on the running game. A fault that stays would
        // otherwise scan the game's memory again every two seconds.
        private static int _giveUps;
        private static long _lastTickFault;

        // After this long without a fault, the next one is a new problem.
        private static readonly TimeSpan _faultMemory = TimeSpan.FromMinutes(5);
        private static int _attachFailureLoggedFor = -1;
        private static bool gameSetup;
        private static bool _isInGame;
        private static bool _onTitle;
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
        // The game has no player while a teleport loads, which can take half a minute.
        private const int TeleportDebounceTicks = 150;
        // Held for one tick of the game loop, so Exit does not take the game's memory
        // and the surface away from under it.
        private static readonly System.Threading.Lock _tickLock = new();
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

        // (Re)build the title-screen starfield. Idempotent - first clears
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
                // it's safe to re-apply this filter at the initial build -
                // the title animation actually runs long enough now for the
                // filter to matter.
                var deviceGuid = RGBController.GetDeviceGuid(device);
                if (deviceGuid != Guid.Empty
                    && !MappingLayers.IsDeviceEffectsEnabled(deviceGuid))
                    continue;

                var ledgroup = new EffectLedGroup(surface, device.Leds);

                // numberOfLeds = ceil(count/4) with a floor of 1 - makes the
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

                bool tickDone = _tickLock.TryEnter(TimeSpan.FromSeconds(1));
                try
                {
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
                finally
                {
                    if (tickDone) _tickLock.Exit();
                }
            }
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

        /// <summary>The player's job, or Unknown while nobody is logged in.</summary>
        public static Actor.Job GetCurrectJob() => _currentJob;

        private static void SetJob(Actor.Job job)
        {
            if (job == _currentJob) return;
            _currentJob = job;
            jobChanged?.Invoke();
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

        private static void StopGameLoop(bool reconnect = false, TimeSpan retryDelay = default)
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

                // Same rationale as `_configuration` - Setup() may not have run if the
                // user exits from the first-run wizard or during early startup errors.
                _layerProcessorFactory?.DisposeAll();

                if (reconnect && !_isShuttingDown)
                {
                    try { _GameConnectionCancellationTokenSource.Dispose(); } catch (ObjectDisposedException) { }
                    _GameConnectionCancellationTokenSource = new CancellationTokenSource();
                    var reconnectToken = _GameConnectionCancellationTokenSource.Token;

                    RGBController.StopEffects();
                    RGBController.RunStartupEffects();
                    Task.Run(() => GameConnectionLoop(reconnectToken, retryDelay))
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
                // Ten failures in a row means the fault stays, so the connection is
                // dropped and tried again later. Sentry gets the first failure and
                // the first time the loop gives up.
                try
                {
                    if (IsAttachedGameRunning())
                    {
                        lock (_tickLock) GameProcessLayers();
                        _consecutiveTickFaults = 0;
                        if (_giveUps != 0 && Environment.TickCount64 - _lastTickFault > _faultMemory.TotalMilliseconds) _giveUps = 0;
                    }
                    else
                    {
                        gameConnected = false;
                        _isInGame = false;
                        _onTitle = false;
                        _consecutiveTickFaults = 0;
                        _giveUps = 0;
                        SetJob(Actor.Job.Unknown);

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
                // Closing the app takes the game data away from a running tick.
                catch (Exception) when (_isShuttingDown || cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _consecutiveTickFaults++;
                    _lastTickFault = Environment.TickCount64;
                    bool givingUp = _consecutiveTickFaults >= 10;
                    Logger.WriteConsole(LoggerTypes.Error,
                        $"GameLoop tick failed ({_consecutiveTickFaults} consecutive): {ex}",
                        forwardToSentry: givingUp ? _giveUps == 0 : !_tickFaultReported);
                    _tickFaultReported = true;

                    if (givingUp)
                    {
                        var retryDelay = RetryDelay(++_giveUps);
                        Logger.WriteConsole(LoggerTypes.Error,
                            $"The connection to FFXIV keeps failing. Chromatics will try again in {retryDelay.TotalSeconds:0} seconds.",
                            forwardToSentry: false);
                        _consecutiveTickFaults = 0;
                        gameConnected = false;
                        _isInGame = false;
                        _onTitle = false;

                        if (!_isShuttingDown)
                            StopGameLoop(true, retryDelay);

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

        internal static TimeSpan RetryDelay(int giveUps) =>
            TimeSpan.FromSeconds(Math.Min(600, 30 * Math.Pow(2, Math.Min(giveUps - 1, 10))));

        private static async Task GameConnectionLoop(CancellationToken cancellationToken, TimeSpan firstDelay = default)
        {
            await Task.Delay(firstDelay, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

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

        // With two game clients open, the name alone would match the other one.
        private static bool IsAttachedGameRunning()
        {
            var process = _configuration?.ProcessModel?.Process;
            return process != null && !process.HasExited;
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
                    var installPath = GameHealth.InstallPathOf(process);
                    var configuration = new SharlayanConfiguration
                    {
                        GameInstallPath = installPath,
                        ProcessModel = new ProcessModel { Process = process },
                        GameLanguage = GameLanguage.English,
                    };
                    var processId = process.Id;

                    MemoryHandler memoryHandler;
                    try
                    {
                        memoryHandler = SharlayanMemoryManager.Instance.AddHandler(configuration);
                        GameHealth.Watch(memoryHandler, installPath);
                    }
                    catch (Exception ex)
                    {
                        process.Dispose();
                        if (_attachFailureLoggedFor == processId) return;

                        // Once per start of the game, or the log fills up.
                        _attachFailureLoggedFor = processId;
                        bool denied = ex is UnauthorizedAccessException or System.ComponentModel.Win32Exception;
                        Logger.WriteConsole(denied ? LoggerTypes.FFXIV : LoggerTypes.Error, denied
                            ? $"Cannot read FFXIV: {ex.Message}. Run Chromatics as administrator to light your devices from the game."
                            : $"Cannot attach to FFXIV: {ex}");
                        return;
                    }

                    lock (_shutdownLock)
                    {
                        if (_isShuttingDown)
                        {
                            SharlayanMemoryManager.Instance.RemoveHandler(processId);
                            process.Dispose();
                            return;
                        }

                        _configuration = configuration;
                        _memoryHandler = memoryHandler;
                        activeProcessId = processId;
                        gameConnected = true;
                    }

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
                Logger.WriteConsole(LoggerTypes.Error, $"Cannot connect to FFXIV: {ex}", forwardToSentry: _connectionAttempts <= 1);
            }

        }

        /// <summary>
        /// How many ticks without a player it takes to count as the title screen. During
        /// a zone change the game has none for a moment, and the layers have to stay.
        /// </summary>
        internal static int TitleTicksNeeded(bool isInGame, bool isTeleporting) =>
            !isInGame ? 1 : isTeleporting ? TeleportDebounceTicks : TitleStateDebounceTicks;

        private static void GameProcessLayers()
        {
            if (!gameConnected || _isShuttingDown) return;

            var reader = _memoryHandler?.Reader;
            if (reader == null) return;

            var frame = new LiveFrame(reader);

            // Until the player's place in memory is found, nobody knows who is logged in.
            if (reader.CanGetActors())
            {
                if (frame.Player == null && !frame.IsLoggedIn)
                {
                    if (++_titleStateConsecutiveTicks < TitleTicksNeeded(_isInGame, frame.IsTeleporting)) return;

                    if (!_onTitle)
                    {
                        RGBController.StopEffects();
                        _layerProcessorFactory.DisposeAll();

                        BuildTitleScreenAnimation();

                        Debug.WriteLine(@"User on title or character screen");
                        SetJob(Actor.Job.Unknown);
                        GC.Collect();

                        _onTitle = true;
                    }

                    _isInGame = false;
                }
                else
                {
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

            if (frame.Player is { } player) SetJob(player.Job);
            ProcessLayers(MappingLayers.GetLayers().Values, frame);
        }

        /// <summary>Takes every layer through one tick, lowest first.</summary>
        internal static void ProcessLayers(IEnumerable<IMappingLayer> allLayers, GameFrame frame)
        {
            var processors = LayerProcessorFactory.Instance;
            List<IMappingLayer> layers = [.. allLayers.OrderBy(layer => layer.zindex)];
            processors.ForgetDeletedLayers(layers);
            RaidEffectProcessor.Instance.Update(frame);

            foreach (var layer in layers)
            {
                layer.BeginFrame();

                // A layer that changed starts over. Whatever its last type painted comes off.
                if (layer.requestUpdate) RGBController.RemoveLayerGroup(layer.layerID);

                switch (layer.rootLayerType)
                {
                    case LayerType.BaseLayer:
                        ProcessOwnType(layer, frame, processors.GetProcessor((BaseLayerType)layer.layerTypeindex), processors.GetActiveBaseProcessors());

                        // A raid effect covers the background, whichever one the user picked.
                        RaidEffectProcessor.Instance.Process(layer, frame);
                        break;

                    case LayerType.DynamicLayer:
                        var type = (DynamicLayerType)layer.layerTypeindex;
                        ProcessOwnType(layer, frame, processors.GetProcessor(type), processors.GetActiveDynamicProcessors());
                        if (layer.Enabled) AttachGroups(layer.layerID);
                        else layer.requestUpdate = false;

                        // Only highlights take the raid's key colour. On a bar it would hide the value.
                        if (type is DynamicLayerType.Highlight or DynamicLayerType.JobClassesHighlight or DynamicLayerType.ReactiveWeatherHighlight)
                            RaidEffectHighlightProcessor.Instance.Process(layer, frame);
                        else
                            RaidEffectHighlightProcessor.Instance.CleanupLayer(layer.layerID);
                        break;

                    case LayerType.EffectLayer:
                        foreach (var effect in EffectLayerProcessorFactory.GetProcessors().Values) effect.Process(layer, frame);
                        layer.requestUpdate = false;
                        break;
                }
            }
        }

        private static void ProcessOwnType(IMappingLayer layer, GameFrame frame, LayerProcessor processor, IEnumerable<LayerProcessor> active)
        {
            if (layer.requestUpdate)
                foreach (var other in active)
                    if (other != processor) other.CleanupLayer(layer.layerID);

            processor.Process(layer, frame);
        }

        // Something else can take a group off the surface while its layer keeps it.
        private static void AttachGroups(int layerId)
        {
            if (RGBController.GetLiveSurfaces() is not { } surface || !RGBController.GetLiveLayerGroups().TryGetValue(layerId, out var groups)) return;
            foreach (var group in groups)
                if (group is { Surface: null }) group.Attach(surface);
        }
    }
}
