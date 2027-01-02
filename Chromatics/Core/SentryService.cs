using Chromatics.Models;
using Sentry;
using System;
using System.Diagnostics;
using System.Reflection;

namespace Chromatics.Core
{
    /// <summary>
    /// Starts and stops Sentry. Two kinds of data leave the PC: telemetry, which
    /// follows the setting for it, and the crash report the user
    /// sends from the crash window, which always goes out.
    /// </summary>
    public static class SentryService
    {
        // DSN: public ingestion key for the Chromatics project (ID 4511267934437376,
        // slug "chromatics"). Sentry DSNs are not secrets — they are write-only
        // event-ingest tokens that must be embedded in client builds. Exposing
        // them in OSS source is the documented Sentry pattern.
        private const string Dsn = "https://281bff0891576e4f10d8722ce3bf6837@o4511267928735744.ingest.us.sentry.io/4511267934437376";

        private static IDisposable _sdkHandle;
        private static bool _initialized;

        // Reports memory and CPU use every few minutes, so a leak shows up
        // without a crash.
        private static System.Threading.Timer _heartbeatTimer;
        private const double HeartbeatIntervalSeconds = 300.0;
        // Skips launches that only last a moment, such as Velopack's own.
        private const double HeartbeatInitialDelaySeconds = 60.0;

        // CPU usage is computed from deltas between heartbeats, so we keep
        // the last-sampled values here. Initial call returns 0% (no baseline
        // to diff against).
        private static TimeSpan _lastProcessorTime;
        private static DateTime _lastSampleTime;

        // False until the settings are loaded, so nothing leaves the PC of a user
        // who opted out.
        private static volatile bool _consent;

        internal static bool HasConsent => _consent;

        public static bool IsActive => _initialized && SentrySdk.IsEnabled;

        /// <summary>
        /// Bootstraps Sentry as early as possible — BEFORE AppSettings.Startup
        /// runs — so that a crash in settings deserialization itself can still
        /// be reported. Uses defaults from a fresh SettingsModel for the
        /// init-locked options (environment, release). Real user settings are
        /// layered on after AppSettings loads via ApplySettings().
        /// </summary>
        public static void Initialize()
        {
            if (_initialized) return;
            if (string.IsNullOrWhiteSpace(Dsn))
                return;

            // The IDE handles exceptions during a debug session.
            if (Debugger.IsAttached)
                return;

            var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";

            _sdkHandle = SentrySdk.Init(o =>
            {
                o.Dsn = Dsn;

                // Release health: ties events, sessions, and crash-free rates to
                // a specific build. Format "<slug>@<version>" is the Sentry
                // convention and lets the dashboard group beta vs stable.
                o.Release = $"chromatics@{version}";

                // Environment can only be set at init time. Default to
                // production here; ApplySettings switches the per-event
                // "channel" tag to "beta" if the user is on the beta channel,
                // which is what the dashboard groups by once we filter on it.
                o.Environment = "production";

                // Sessions power the Release Health UI. Automatic tracking would
                // start one here, before settings load, and count users who have
                // opted out. ApplyConsent starts the session instead.
                o.AutoSessionTracking = false;

                // Only startup and the heartbeat start a transaction.
                o.TracesSampleRate = 1.0;

                // One failed send would otherwise thin out the few transactions
                // for the rest of the session.
                o.EnableBackpressureHandling = false;

                // CrashHandler asks the user about these two. Sentry would send
                // them without asking, and then drop the user's own report as a
                // duplicate.
                o.DisableAppDomainUnhandledExceptionCapture();
                o.DisableUnobservedTaskExceptionCapture();

                o.SendDefaultPii = false;
                o.AttachStacktrace = true;

                o.MaxBreadcrumbs = 100;

                // Turn on to find out why nothing arrives. It fills the log.
                o.Debug = false;

                o.SetBeforeSend((evt, _) => TelemetryFilter.Filter(evt, _consent));
                o.SetBeforeSendTransaction((tx, _) => _consent ? tx : null);
                o.SetBeforeBreadcrumb((crumb, _) => TelemetryFilter.Filter(crumb));
            });

            _initialized = true;

            StartHeartbeat();
        }

        private static void StartHeartbeat()
        {
            _heartbeatTimer?.Dispose();
            _heartbeatTimer = new System.Threading.Timer(
                _ => RunHeartbeat(),
                null,
                TimeSpan.FromSeconds(HeartbeatInitialDelaySeconds),
                TimeSpan.FromSeconds(HeartbeatIntervalSeconds));
        }

        private static void RunHeartbeat()
        {
            try
            {
                if (!_consent || !SentrySdk.IsEnabled) return;

                // NOTE: requires the Sentry project's "Filter out health
                // check transactions" inbound filter to be DISABLED.
                // That filter regex-matches transaction names containing
                // health / heart / ping / alive / ready and silently
                // drops the entire envelope server-side regardless of
                // transaction shape, scope binding, or measurements.
                // If app.heartbeat events stop arriving, check that
                // filter first (Project Settings → Inbound Filters).
                var tx = SentrySdk.StartTransaction("app.heartbeat", "task");
                tx.Description = "Periodic process-metrics heartbeat";

                var span = tx.StartChild("metrics.collect", "collect process metrics");
                try
                {
                    using var p = System.Diagnostics.Process.GetCurrentProcess();

                    long workingSetMb = p.WorkingSet64 / 1024 / 1024;
                    long privateMb = p.PrivateMemorySize64 / 1024 / 1024;
                    long managedHeapMb = GC.GetTotalMemory(forceFullCollection: false) / 1024 / 1024;
                    int gc0 = GC.CollectionCount(0);
                    int gc1 = GC.CollectionCount(1);
                    int gc2 = GC.CollectionCount(2);
                    int threads = p.Threads.Count;

                    tx.SetMeasurement("working_set_mb", workingSetMb, MeasurementUnit.Information.Megabyte);
                    tx.SetMeasurement("private_memory_mb", privateMb, MeasurementUnit.Information.Megabyte);
                    tx.SetMeasurement("managed_heap_mb", managedHeapMb, MeasurementUnit.Information.Megabyte);
                    tx.SetMeasurement("gc_gen0", gc0, MeasurementUnit.None);
                    tx.SetMeasurement("gc_gen1", gc1, MeasurementUnit.None);
                    tx.SetMeasurement("gc_gen2", gc2, MeasurementUnit.None);
                    tx.SetMeasurement("thread_count", threads, MeasurementUnit.None);

                    // Repeated on the span, where the event page shows them.
                    span.SetData("working_set_mb", workingSetMb);
                    span.SetData("private_memory_mb", privateMb);
                    span.SetData("managed_heap_mb", managedHeapMb);
                    span.SetData("gc_gen0", gc0);
                    span.SetData("gc_gen1", gc1);
                    span.SetData("gc_gen2", gc2);
                    span.SetData("thread_count", threads);

                    // Share of all cores since the last heartbeat.
                    var now = DateTime.UtcNow;
                    var cpuTime = p.TotalProcessorTime;
                    if (_lastSampleTime != DateTime.MinValue)
                    {
                        var cpuDelta = (cpuTime - _lastProcessorTime).TotalMilliseconds;
                        var wallDelta = (now - _lastSampleTime).TotalMilliseconds;
                        if (wallDelta > 0)
                        {
                            var cores = Math.Max(1, Environment.ProcessorCount);
                            var cpuPct = Math.Round(Math.Clamp((cpuDelta / (wallDelta * cores)) * 100.0, 0, 100), 1);
                            tx.SetMeasurement("cpu_percent", cpuPct, MeasurementUnit.Fraction.Percent);
                            span.SetData("cpu_percent", cpuPct);
                        }
                    }
                    _lastProcessorTime = cpuTime;
                    _lastSampleTime = now;
                }
                catch { /* non-critical */ }
                span.Finish(SpanStatus.Ok);
                tx.Finish(SpanStatus.Ok);
            }
            catch { /* heartbeat must never throw */ }
        }

        /// <summary>
        /// Layers real user settings onto the bootstrap init: applies consent,
        /// adds tags (beta/stable channel, language, admin elevation), and
        /// starts/ends the Release Health session based on the current consent.
        /// Safe to call multiple times if settings change at runtime.
        /// </summary>
        public static void ApplySettings(SettingsModel settings)
        {
            if (!_initialized)
                return;

            if (settings == null)
                return;

            SentrySdk.ConfigureScope(scope =>
            {
                scope.SetTag("channel", settings.betaChannel ? "beta" : "stable");
                scope.SetTag("language", settings.systemLanguage.ToString());
                scope.SetTag("admin", settings.alwaysRunAsAdmin ? "true" : "false");
                scope.SetExtra("processId", Environment.ProcessId);
            });

            ApplyConsent(settings.enableCrashReports);
        }

        /// <summary>
        /// Follows the telemetry setting. Sessions count users, so one
        /// only runs with consent.
        /// </summary>
        public static void ApplyConsent(bool enabled)
        {
            _consent = enabled;
            if (!_initialized) return;

            if (enabled)
            {
                SentrySdk.StartSession();
            }
            else
            {
                SentrySdk.EndSession();
            }
        }

        /// <summary>
        /// Times <paramref name="work"/> as a Sentry transaction. For rare, slow
        /// operations such as startup, never for anything that runs per tick.
        /// </summary>
        public static void RunInstrumented(string operation, string description, Action work)
        {
            if (!_initialized || !_consent)
            {
                work();
                return;
            }

            var tx = SentrySdk.StartTransaction(operation, description);
            SentrySdk.ConfigureScope(scope => scope.Transaction = tx);
            try
            {
                work();
                tx.Finish(SpanStatus.Ok);
            }
            catch (Exception ex)
            {
                tx.Finish(ex);
                throw;
            }
            finally
            {
                // Later errors would otherwise be filed under startup.
                SentrySdk.ConfigureScope(scope => scope.Transaction = null);
            }
        }

        /// <summary>
        /// Builds the report for a crash without sending it. Returns null when
        /// Sentry is not running. Its id is known before the user decides, so the
        /// crash window can show it.
        /// </summary>
        public static SentryEvent PrepareCrash(Exception ex)
        {
            if (!_initialized || !SentrySdk.IsEnabled) return null;

            if (_consent) SentrySdk.EndSession(SessionEndStatus.Crashed);

            var report = new SentryEvent(ex) { Level = SentryLevel.Fatal };
            report.SetTag(TelemetryFilter.KindTag, TelemetryFilter.CrashKind);
            return report;
        }

        /// <summary>
        /// Sends a prepared report and the user's comment. Waits for both to
        /// leave, because the process ends right after.
        /// </summary>
        public static void SendCrash(SentryEvent report, string comments)
        {
            if (report == null || !_initialized || !SentrySdk.IsEnabled) return;

            var eventId = report.EventId;
            SentrySdk.CaptureEvent(report);

            if (!string.IsNullOrWhiteSpace(comments))
            {
                try { SentrySdk.CaptureFeedback(new SentryFeedback(comments, associatedEventId: eventId)); } catch { }

                // User Feedback is easy to overlook in Sentry, so the comment
                // also gets its own entry in the issue list.
                try
                {
                    SentrySdk.CaptureMessage(
                        $"User feedback: {comments}",
                        scope =>
                        {
                            scope.SetTag("associated_event_id", eventId.ToString());
                            scope.SetTag(TelemetryFilter.KindTag, TelemetryFilter.FeedbackKind);
                        },
                        SentryLevel.Info);
                }
                catch { }
            }

            try { SentrySdk.Flush(TimeSpan.FromSeconds(5)); } catch { }
        }

        /// <summary>
        /// Forces a flush of pending events. Called before shutdown so the
        /// last few breadcrumbs/exceptions actually leave the process.
        /// </summary>
        public static void Shutdown()
        {
            if (!_initialized) return;
            try { _heartbeatTimer?.Dispose(); _heartbeatTimer = null; } catch { }
            try { SentrySdk.Flush(TimeSpan.FromSeconds(3)); } catch { }
            _sdkHandle?.Dispose();
            _initialized = false;
        }

    }

}
