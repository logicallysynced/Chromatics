using Chromatics.Core;
using Sentry;
using Sentry.Protocol;

namespace Chromatics.Tests.Core;

public class TelemetryFilterTests
{
    private static SentryEvent Event(string? kind = null, Exception? exception = null)
    {
        var evt = new SentryEvent(exception) { Message = "text" };
        if (kind != null) evt.SetTag(TelemetryFilter.KindTag, kind);
        return evt;
    }

    [Theory]
    [InlineData(null, true, true)]
    [InlineData(null, false, false)]
    [InlineData("other", false, false)]
    [InlineData("crash", false, true)]
    [InlineData("user_feedback", false, true)]
    public void OnlyWhatTheUserSentLeavesWithoutConsent(string? kind, bool consent, bool sent) =>
        Assert.Equal(sent, TelemetryFilter.Filter(Event(kind), consent) != null);

    [Fact]
    public void HarmlessBackgroundErrorsAreDroppedUnlessTheUserSendsThem()
    {
        var harmless = new OperationCanceledException();

        Assert.Null(TelemetryFilter.Filter(Event(null, harmless), true));
        Assert.NotNull(TelemetryFilter.Filter(Event("crash", harmless), false));
    }

    [Theory]
    [InlineData(@"Access to C:\Users\Someone\AppData\Roaming\x is denied", @"Access to %USERPROFILE%\AppData\Roaming\x is denied")]
    [InlineData(@"c:\\users\\someone\\file", @"%USERPROFILE%\\file")]
    [InlineData("No answer from 192.168.1.20:8443.", "No answer from [ip]:8443.")]
    [InlineData("Light d0:73:d5:01:02:03 is gone", "Light [mac] is gone")]
    [InlineData("Light D0-73-D5-01-02-03 is gone", "Light [mac] is gone")]
    [InlineData("Bulb 00:17:88:01:02:03:04:05-0b", "Bulb [mac]-0b")]
    [InlineData("Host fe80::1c2d:3e4f%12 refused", "Host [ip] refused")]
    [InlineData("Host 2001:db8::1 refused", "Host [ip] refused")]
    [InlineData("Could not load 'Lumina, Version=7.1.2.0, Culture=neutral'", "Could not load 'Lumina, Version=7.1.2.0, Culture=neutral'")]
    [InlineData("Update to v4.5.57.0 or version 10.0.0.1", "Update to v4.5.57.0 or version 10.0.0.1")]
    [InlineData("Frame 2024:10 was late", "Frame 2024:10 was late")]
    [InlineData("Windows 10.0.26300 at 12:34:56", "Windows 10.0.26300 at 12:34:56")]
    [InlineData("", "")]
    public void PersonalDetailsAreTakenOut(string text, string expected) =>
        Assert.Equal(expected, TelemetryFilter.Redact(text, @"C:\Users\Someone"));

    [Fact]
    public void MessagesAndExceptionsAreBothCleaned()
    {
        var evt = Event();
        evt.Message = new SentryMessage { Message = "a 10.0.0.1", Formatted = "b 10.0.0.1" };
        evt.SentryExceptions = [new SentryException { Value = "c 10.0.0.1" }];

        var sent = TelemetryFilter.Filter(evt, true);

        Assert.Equal(("a [ip]", "b [ip]"), (sent.Message!.Message, sent.Message.Formatted));
        Assert.Equal("c [ip]", Assert.Single(sent.SentryExceptions!).Value);
    }

    [Fact]
    public void BreadcrumbsAreCleaned()
    {
        var crumb = TelemetryFilter.Filter(new Breadcrumb("at 10.0.0.1", "log", new Dictionary<string, string> { ["host"] = "10.0.0.2" }, "Error", BreadcrumbLevel.Error));

        Assert.Equal(("at [ip]", "[ip]", "Error", BreadcrumbLevel.Error), (crumb.Message, crumb.Data!["host"], crumb.Category, crumb.Level));
    }

    [Fact]
    public void NothingIsSentBeforeTheSettingsAreKnown() => Assert.False(SentryService.HasConsent);
}
