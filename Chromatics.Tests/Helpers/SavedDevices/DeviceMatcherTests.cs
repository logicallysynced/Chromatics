using Chromatics.Helpers;
using Chromatics.Helpers.SavedDevices;

namespace Chromatics.Tests.Helpers.SavedDevices;

public class DeviceMatcherTests
{
    private readonly DeviceRecords _records = new();

    private static Guid N(string name) => DeviceHelper.GenerateDeviceGuid(name);
    private static SavedDevice Saved(string name, string maker = "Razer", string type = "Mouse", int layers = 9) => new(N(name), type, layers, name, maker);
    private static SeenDevice Seen(string id, string name, string maker = "Razer", string type = "Mouse") => new(id, name, maker, type, [name]);
    private static Dictionary<Guid, string> Pick(string saved, string id) => new() { [N(saved)] = id };

    // Each call is a new launch with the same records file.
    private DeviceMatcher Matcher(params SavedDevice[] saved) => new(_records, saved);

    private DeviceRecord Record(string id) => _records.devices.Single(record => record.hardwareId == id);

    [Fact]
    public void ANameMatchIsAutomaticAndSurvivesARename()
    {
        Assert.Equal(N("Desk"), Matcher(Saved("Desk")).Find(Seen("a", "Desk")));
        Assert.Equal(N("Desk"), Matcher(Saved("Desk")).Find(Seen("a", "Lamp")));
        Assert.False(Record("a").isNew);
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

    // 4.4 added "1" to the id of a repeated name. RGB.NET 3.2 added " (2)" to the name.
    [Theory]
    [InlineData("Desk1", "Desk")]
    [InlineData("Desk2", "Desk")]
    [InlineData("Desk32", "Desk")]
    [InlineData("Desk (2)", "Desk")]
    [InlineData("Desk (3)", "Desk")]
    [InlineData("Desk1", "Desk (2)")]
    public void TheSecondDeviceWithANameGetsTheNumberedLayers(string savedAs, string foundAs)
    {
        var matcher = Matcher(Saved("Desk"), Saved(savedAs));

        Assert.Equal(N("Desk"), matcher.Find(Seen("a", "Desk")));
        Assert.Equal(N(savedAs), matcher.Find(Seen("b", foundAs)));
    }

    [Theory]
    [InlineData("Desk1")]
    [InlineData("Desk (2)")]
    public void NumberedLayersWaitUntilThePlainNameIsTaken(string savedAs) =>
        Assert.Equal(N("Desk"), Matcher(Saved(savedAs)).Find(Seen("a", "Desk")));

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

    // 3.2 kept stray spaces that 4.0 trims. The log still has them.
    [Fact]
    public void StraySpacesInALoggedNameStillMatch()
    {
        Assert.Equal(N("ASUS  Board "), Matcher(Saved("ASUS  Board ")).Find(Seen("a", "ASUS Board")));
        Assert.NotEqual(N("ASUS Boards"), Matcher(Saved("ASUS Boards")).Find(Seen("b", "ASUS Board")));
    }

    [Fact]
    public void AReplacementIsOfferedButNeverMatchedSilently()
    {
        var matcher = Matcher(Saved("Razer A"));
        var replacement = Seen("b", "Razer B");

        var own = matcher.Find(replacement);

        Assert.Equal(N("Razer B"), own);
        Assert.True(matcher.ShouldAsk);
        Assert.Same(replacement, Assert.Single(matcher.Questions()).Suggested);

        var move = Assert.Single(matcher.Answer(Pick("Razer A", "b")));

        Assert.Equal((own, N("Razer A")), (move.From, move.To));
        Assert.Equal(N("Razer A"), matcher.Find(replacement));
        Assert.Empty(matcher.Questions());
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

    // Converted layers have the 4.0 type.
    [Theory]
    [InlineData("LedMatrix")]
    [InlineData("Art")]
    public void AReplacementIsOfferedWhicheverTypeTheLayersHave(string savedType)
    {
        var matcher = Matcher(Saved("Wall", "Nanoleaf", savedType));
        matcher.Find(Seen("b", "New wall", "Nanoleaf", "LedMatrix") with { NewType = "Art" });

        Assert.Single(matcher.Questions());
    }

    [Fact]
    public void UnpluggedAndBrandNewDevicesRaiseNoQuestion()
    {
        var matcher = Matcher(Saved("A"), Saved("Only a brightness", type: "Keyboard", layers: 0));

        Assert.Equal(N("K"), matcher.Find(Seen("k", "K", type: "Keyboard")));

        Assert.False(matcher.ShouldAsk);
    }

    // The light was unplugged during the update and comes back a week later.
    [Fact]
    public void ALateDeviceStillFindsItsLayers()
    {
        Matcher(Saved("A")).Find(Seen("k", "K", type: "Keyboard"));

        Assert.Equal(N("A"), Matcher(Saved("A")).Find(Seen("a", "A")));
    }

    [Fact]
    public void ANewDeviceHasItsOwnIdStraightAwayAndKeepsIt()
    {
        var first = Matcher(Saved("A"));
        var guid = first.Find(Seen("b", "B"));
        first.Answer(new Dictionary<Guid, string>());

        // A second new device, long after the window was shown.
        var second = Matcher(Saved("A"), Saved("B"));
        var other = second.Find(Seen("c", "C"));

        Assert.Equal(guid, second.Find(Seen("b", "B")));
        Assert.Equal(other, Matcher(Saved("A"), Saved("B"), Saved("C")).Find(Seen("c", "C")));
        Assert.False(second.ShouldAsk);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NotConnectedAndAskMeLaterCanBothBeChangedFromSettings(bool later)
    {
        var first = Matcher(Saved("A"));
        first.Find(Seen("b", "B"));
        if (later) first.AskLater();
        else Assert.Empty(first.Answer(new Dictionary<Guid, string>()));

        var nextStart = Matcher(Saved("A"), Saved("B"));
        nextStart.Find(Seen("b", "B"));

        Assert.False(nextStart.ShouldAsk);
        Assert.Equal(N("A"), Assert.Single(nextStart.Questions()).Saved.Guid);
        Assert.Single(nextStart.Answer(Pick("A", "b")));
        Assert.Equal(N("A"), Record("b").guid);
    }

    // Some hardware ids change with the USB port.
    [Fact]
    public void AChangedHardwareIdIsOfferedItsOldLayers()
    {
        Matcher(Saved("Pad")).Find(Seen("port 1", "Pad"));

        var moved = Matcher(Saved("Pad"));
        Assert.NotEqual(N("Pad"), moved.Find(Seen("port 2", "Pad")));
        Assert.Equal("port 2", Assert.Single(moved.Questions()).Suggested!.Id);

        moved.Answer(Pick("Pad", "port 2"));

        Assert.Equal(N("Pad"), Assert.Single(_records.devices).guid);
        Assert.Equal("port 2", _records.devices[0].hardwareId);
    }

    [Fact]
    public void OneDeviceIsNotSuggestedForTwoSetsOfLayers()
    {
        Matcher(Saved("Pad")).Find(Seen("port 1", "Pad"));

        var matcher = Matcher(Saved("Pad"), Saved("Other pad"));
        matcher.Find(Seen("port 2", "Pad"));

        Assert.Equal(N("Pad"), Assert.Single(matcher.Questions(), question => question.Suggested != null).Saved.Guid);
        Assert.Equal(2, matcher.Questions().Count);
    }

    // Past the numbers it looks for, a new device must still not land on saved layers.
    [Fact]
    public void ANewDeviceNeverTakesAnIdThatHasLayers()
    {
        var matcher = Matcher([.. Enumerable.Range(0, 34).Select(i => Saved(i == 0 ? "Desk" : "Desk" + i))]);

        var found = Enumerable.Range(0, 34).Select(i => matcher.Find(Seen("id" + i, "Desk"))).ToList();

        Assert.Equal(34, found.Distinct().Count());
        Assert.NotEqual(N("Desk33"), found[33]);
    }

    [Fact]
    public void AConnectedDeviceNeverLosesItsLayersToASecondOne()
    {
        Matcher(Saved("Pad")).Find(Seen("port 1", "Pad"));

        var both = Matcher(Saved("Pad"));
        both.Find(Seen("port 2", "Pad"));
        both.Find(Seen("port 1", "Pad"));

        Assert.Empty(both.Questions());
        Assert.Empty(both.Answer(Pick("Pad", "port 2")));
        Assert.Equal(N("Pad"), Record("port 1").guid);
    }

    [Fact]
    public void OneDeviceCannotAnswerTwice()
    {
        var matcher = Matcher(Saved("A"), Saved("B"));
        matcher.Find(Seen("c", "C"));

        Assert.Throws<ArgumentException>(() => matcher.Answer(new Dictionary<Guid, string> { [N("A")] = "c", [N("B")] = "c" }));
        Assert.Equal(N("C"), Record("c").guid);
    }

    // The window can be open while another device arrives and claims the layers.
    [Fact]
    public void AnswersThatNoLongerFitAreLeftOut()
    {
        var matcher = Matcher(Saved("A"));
        matcher.Find(Seen("b", "B"));
        matcher.Find(Seen("a", "A"));
        matcher.Find(Seen("k", "K", type: "Keyboard"));

        Assert.Empty(matcher.Answer(Pick("A", "b")));
        Assert.Empty(matcher.Answer(Pick("Never saved", "b")));
        Assert.Empty(matcher.Answer(Pick("A", "unknown")));
        Assert.Equal([N("B"), N("A"), N("K")], _records.devices.Select(record => record.guid));
    }

    [Fact]
    public void ADeviceOfAnotherTypeCannotBeChosen()
    {
        var matcher = Matcher(Saved("A"));
        matcher.Find(Seen("b", "B"));
        matcher.Find(Seen("k", "K", type: "Keyboard"));

        Assert.Empty(matcher.Answer(Pick("A", "k")));
    }

    [Fact]
    public void ASecondStartChangesNothing()
    {
        SeenDevice[] devices = [Seen("a", "A"), Seen("b", "B"), Seen("c", "C"), Seen("d", "C")];
        var first = Matcher(Saved("A"), Saved("B"));
        var before = devices.Select(first.Find).ToList();
        Assert.Equal(before, devices.Select(first.Find));
        var records = _records.devices.ToList();

        var second = Matcher(Saved("A"), Saved("B"), Saved("C"));

        Assert.Equal(before, devices.Reverse().Select(second.Find).Reverse());
        Assert.Equal(records, _records.devices);
    }

    // Each provider loads on a thread of its own.
    [Fact]
    public void ProvidersCanReportDevicesAtTheSameTime()
    {
        var matcher = Matcher([.. Enumerable.Range(0, 200).Select(i => Saved("S" + i))]);

        Parallel.For(0, 400, i =>
        {
            matcher.Find(Seen("id" + i, i % 2 == 0 ? "S" + i / 2 : "New"));
            matcher.Questions();
            matcher.Snapshot();
        });

        Assert.Equal(400, _records.devices.Select(record => record.guid).Distinct().Count());
        Assert.All(Enumerable.Range(0, 200), i => Assert.Equal(N("S" + i), Record("id" + 2 * i).guid));
    }

    [Fact]
    public void ASnapshotDoesNotChangeLater()
    {
        var matcher = Matcher(Saved("A"));
        matcher.Find(Seen("b", "B"));
        var before = matcher.Snapshot();

        matcher.Answer(Pick("A", "b"));

        Assert.False(before.asked);
        Assert.Equal(N("B"), Assert.Single(before.devices).guid);
    }

    [Fact]
    public void ARecordsFileThatListsADeviceTwiceStillLoads()
    {
        _records.devices = [new() { hardwareId = "a", guid = N("A") }, new() { hardwareId = "a", guid = N("B") }, new() { hardwareId = "b", guid = N("A") }, null!];

        var matcher = Matcher(Saved("A"));

        Assert.Equal(N("A"), matcher.Find(Seen("a", "A")));
        Assert.Empty(matcher.Questions());
    }
}
