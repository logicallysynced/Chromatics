using Chromatics.Helpers;
using Chromatics.Helpers.SavedDevices;

namespace Chromatics.Tests.Helpers.SavedDevices;

public class DeviceMatcherTests
{
    private readonly DeviceRecords _records = new();

    private static Guid N(string name) => DeviceHelper.GenerateDeviceGuid(name);
    private static SavedDevice Saved(string name, string maker = "Razer", string type = "Mouse") => new(N(name), type, 9, name, maker);
    private static SeenDevice Seen(string id, string name, string maker = "Razer", string type = "Mouse") => new(id, name, maker, type, [name]);
    private DeviceMatcher Matcher(params SavedDevice[] saved) => new(_records, saved);

    [Fact]
    public void ANameMatchIsAutomaticAndSurvivesARename()
    {
        Assert.Equal(N("Desk"), Matcher(Saved("Desk")).Find(Seen("a", "Desk")));
        Assert.Equal(N("Desk"), Matcher(Saved("Desk")).Find(Seen("a", "Lamp")));
    }

    [Fact]
    public void TwoDevicesNeverShareLayers()
    {
        var matcher = Matcher(Saved("Desk"));
        matcher.Find(Seen("a", "Desk"));

        var second = matcher.Find(Seen("b", "Desk"));

        Assert.NotEqual(N("Desk"), second);
        Assert.NotEqual(second, matcher.Find(Seen("c", "Desk")));
    }

    [Fact]
    public void TheSecondDeviceWithANameGetsTheNumberedLayers()
    {
        var matcher = Matcher(Saved("Desk"), Saved("Desk1"));

        Assert.Equal(N("Desk"), matcher.Find(Seen("a", "Desk")));
        Assert.Equal(N("Desk1"), matcher.Find(Seen("b", "Desk")));
    }

    [Fact]
    public void IdenticalDevicesStayPutWhenFoundInTheOtherOrder()
    {
        var saved = new[] { Saved("K"), Saved("K (2)") };
        var first = Matcher(saved);
        first.Find(Seen("a", "K"));
        first.Find(Seen("b", "K (2)"));

        var second = Matcher(saved);

        Assert.Equal(N("K (2)"), second.Find(Seen("b", "K")));
        Assert.Equal(N("K"), second.Find(Seen("a", "K (2)")));
    }

    [Fact]
    public void AReplacementIsOfferedButNeverMatchedSilently()
    {
        var matcher = Matcher(Saved("Razer A"));
        var replacement = Seen("b", "Razer B");

        var temporary = matcher.Find(replacement);
        matcher.Settle();

        Assert.True(matcher.IsTemporary(temporary));
        Assert.True(matcher.ShouldAsk);
        Assert.Same(replacement, Assert.Single(matcher.Questions()).Suggested);

        var move = Assert.Single(matcher.Answer(new Dictionary<Guid, string> { [N("Razer A")] = "b" }));

        Assert.Equal((temporary, N("Razer A")), (move.From, move.To));
        Assert.Equal(N("Razer A"), matcher.Find(replacement));
        Assert.False(matcher.ShouldAsk);
    }

    [Fact]
    public void NothingIsPreselectedWhenUnclear()
    {
        var two = Matcher(Saved("A"), Saved("B"));
        two.Find(Seen("c", "C"));
        Assert.Equal(2, two.Questions().Count);
        Assert.All(two.Questions(), question => Assert.Null(question.Suggested));

        var otherMaker = Matcher(Saved("A", "Logitech"));
        otherMaker.Find(Seen("c", "C"));
        Assert.Null(Assert.Single(otherMaker.Questions()).Suggested);
    }

    [Fact]
    public void UnpluggedAndBrandNewDevicesRaiseNoQuestion()
    {
        var matcher = Matcher(Saved("A"));
        var keyboard = matcher.Find(Seen("k", "K", type: "Keyboard"));
        Assert.True(matcher.IsTemporary(keyboard));

        matcher.Settle();

        Assert.False(matcher.ShouldAsk);
        Assert.False(matcher.IsTemporary(keyboard));
        Assert.Equal(N("K"), keyboard);
    }

    // The light was unplugged during the update and comes back a week later.
    [Fact]
    public void ALateDeviceStillFindsItsLayers()
    {
        var first = Matcher(Saved("A"));
        first.Settle();

        Assert.Equal(N("A"), Matcher(Saved("A")).Find(Seen("a", "A")));
    }

    [Fact]
    public void NotConnectedKeepsTheLayersAndAcceptsTheNewDevice()
    {
        var matcher = Matcher(Saved("A"));
        var guid = matcher.Find(Seen("b", "B"));

        Assert.Empty(matcher.Answer(new Dictionary<Guid, string>()));

        Assert.False(matcher.IsTemporary(guid));
        Assert.Equal(guid, Matcher(Saved("A")).Find(Seen("b", "B")));
        Assert.DoesNotContain(_records.devices, record => record.guid == N("A"));
    }

    [Fact]
    public void AskMeLaterDoesNotOpenByItselfAgainButCanBeReopened()
    {
        var first = Matcher(Saved("A"));
        first.Find(Seen("b", "B"));
        first.AskLater();

        var nextStart = Matcher(Saved("A"));
        var guid = nextStart.Find(Seen("b", "B"));
        nextStart.Settle();

        Assert.False(nextStart.ShouldAsk);
        Assert.Single(nextStart.Questions());
        Assert.True(nextStart.IsTemporary(guid));
    }

    [Fact]
    public void OneDeviceCannotAnswerTwice()
    {
        var matcher = Matcher(Saved("A"), Saved("B"));
        matcher.Find(Seen("c", "C"));

        Assert.Throws<ArgumentException>(() => matcher.Answer(new Dictionary<Guid, string> { [N("A")] = "c", [N("B")] = "c" }));
        Assert.Empty(_records.devices);
    }

    [Fact]
    public void ASecondStartChangesNothing()
    {
        SeenDevice[] devices = [Seen("a", "A"), Seen("b", "B"), Seen("c", "C")];
        var first = Matcher(Saved("A"), Saved("B"));
        var before = devices.Select(first.Find).ToList();
        first.Settle();
        var count = _records.devices.Count;

        var second = Matcher(Saved("A"), Saved("B"));

        Assert.Equal(before, devices.Reverse().Select(second.Find).Reverse());
        Assert.Equal(count, _records.devices.Count);
    }
}
