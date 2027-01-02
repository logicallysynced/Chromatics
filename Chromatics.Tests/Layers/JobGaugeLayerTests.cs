using Chromatics.Enums;
using Chromatics.Layers;
using Chromatics.ViewModels.Mapping;
using Sharlayan.Core;
using Sharlayan.Core.Enums;
using Sharlayan.Core.JobResources.Enums;

namespace Chromatics.Tests.Layers;

/// <summary>Job Gauge A, B and C for every job that has one.</summary>
[Collection("Effects")]
public sealed class JobGaugeLayerTests : LayerBench
{
    private const int Keys = 12;
    private const string Below = TestPalette.Below;

    /// <summary>One gauge of one job: how to give it a value, and the colours it should use.</summary>
    private sealed record Gauge(char Layer, Actor.Job Job, int Max, string Full, Action<FakeGame, int> Set, string? FullAtMax = null, int? From = null)
    {
        public string Empty => $"Job{Job}Negative";

        /// <summary>The colour of the lit keys. Some gauges change colour at their maximum, or from a value below it.</summary>
        public string FullAt(int value) => value >= (From ?? Max) ? FullAtMax ?? Full : Full;

        public DynamicLayerType Type => Layer switch
        {
            'A' => DynamicLayerType.JobGaugeA,
            'B' => DynamicLayerType.JobGaugeB,
            _ => DynamicLayerType.JobGaugeC,
        };
    }

    // The game marks Phoenix as the next summon with this bit. Sharlayan names it otherwise.
    private const AetherFlags PhoenixNext = (AetherFlags)4;

    private static TimeSpan Seconds(int value) => TimeSpan.FromSeconds(value);

    private static void Status(FakeGame game, string name, bool on)
    {
        game.Me.StatusItems.RemoveAll(s => s.StatusNameEnglish == name);
        if (on) game.Me.StatusItems.Add(new StatusItem { StatusID = 1, StatusNameEnglish = name, StatusName = name });
    }

    // The game always reports three drawn cards. An empty place is the card None.
    private static void Cards(FakeGame game, AstrologianCard inPlay, AstrologianCard next) =>
        (game.Gauges.Astrologian.CurrentArcana, game.Gauges.Astrologian.DrawnCards) = (inPlay, [next, AstrologianCard.None, AstrologianCard.None]);

    // A gauge with a maximum of 1 is on or off.
    private static readonly Dictionary<string, Gauge> _gauges = new()
    {
        ["A MNK chakra"] = new('A', Actor.Job.MNK, 5, "JobMNKChakra", (g, v) => g.Gauges.Monk.Chakra = v),
        ["A WAR beast gauge"] = new('A', Actor.Job.WAR, 100, "JobWARBeastGauge", (g, v) => g.Gauges.Warrior.BeastGauge = v, "JobWARBeastGaugeMax"),
        ["A DRG dragon timer"] = new('A', Actor.Job.DRG, 20, "JobDRGBloodDragon", (g, v) => g.Gauges.Dragoon.Timer = Seconds(v)),
        ["A BRD song timer"] = new('A', Actor.Job.BRD, 45, "JobBRDBallad", (g, v) => (g.Gauges.Bard.ActiveSong, g.Gauges.Bard.Timer) = (SongFlags.MagesBallad, Seconds(v))),
        ["A PLD oath gauge"] = new('A', Actor.Job.PLD, 100, "JobPLDOathGauge", (g, v) => g.Gauges.Paladin.OathGauge = v),
        ["A WHM lily timer"] = new('A', Actor.Job.WHM, 20, "JobWHMFlowerCharge", (g, v) => g.Gauges.WhiteMage.Timer = Seconds(v)),
        ["A BLM stance timer"] = new('A', Actor.Job.BLM, 30, "JobBLMAstralFire", (g, v) => (g.Gauges.BlackMage.AstralStacks, g.Gauges.BlackMage.Timer) = (3, Seconds(v))),
        ["A SMN attunement timer"] = new('A', Actor.Job.SMN, 30, "JobSMNIfrit", (g, v) => (g.Gauges.Summoner.Attunement, g.Gauges.Summoner.AttunementTimer) = (1, Seconds(v))),
        ["A SCH faerie gauge"] = new('A', Actor.Job.SCH, 100, "JobSCHFaerieGauge", (g, v) => g.Gauges.Scholar.FaerieGauge = v),
        ["A NIN kazematoi"] = new('A', Actor.Job.NIN, 5, "JobNINHuton", (g, v) => g.Gauges.Ninja.Kazematoi = v),
        ["A MCH heat"] = new('A', Actor.Job.MCH, 100, "JobMCHHeatGauge", (g, v) => g.Gauges.Machinist.Heat = v),
        ["A DRK blood"] = new('A', Actor.Job.DRK, 100, "JobDRKBloodGauge", (g, v) => g.Gauges.DarkKnight.BlackBlood = v),
        ["A AST card in play"] = new('A', Actor.Job.AST, 1, "JobASTBalance", (g, v) => Cards(g, v > 0 ? AstrologianCard.Balance : AstrologianCard.None, AstrologianCard.None)),
        ["A SAM kenki"] = new('A', Actor.Job.SAM, 100, "JobSAMKenki", (g, v) => g.Gauges.Samurai.Kenki = v),
        ["A RDM white mana"] = new('A', Actor.Job.RDM, 100, "JobRDMWhiteMana", (g, v) => g.Gauges.RedMage.WhiteMana = v),
        ["A GNB royal guard"] = new('A', Actor.Job.GNB, 1, "JobGNBRoyalGuard", (g, v) => Status(g, "Royal Guard", v > 0)),
        ["A DNC feathers"] = new('A', Actor.Job.DNC, 4, "JobDNCFeathers", (g, v) => g.Gauges.Dancer.FourFoldFeathers = v),
        ["A RPR soul"] = new('A', Actor.Job.RPR, 100, "JobRPRSouls", (g, v) => g.Gauges.Reaper.Soul = v),
        ["A SGE addersgall timer"] = new('A', Actor.Job.SGE, 20, "JobSGEAddersgallRecharge", (g, v) => g.Gauges.Sage.AddersgallTimer = Seconds(v)),
        ["A VPR rattling coil"] = new('A', Actor.Job.VPR, 3, "JobVPRVipersight", (g, v) => g.Gauges.Viper.RattlingCoilStacks = (byte)v),
        ["A PCT palette"] = new('A', Actor.Job.PCT, 100, "JobPCTPalette", (g, v) => g.Gauges.Pictomancer.PalleteGauge = (byte)v),
        ["A BST tactical points"] = new('A', Actor.Job.BST, 100, "JobBSTTacticalPoints", (g, v) => g.Gauges.Beastmaster.TPGauge = v),

        ["B MNK beast chakra"] = new('B', Actor.Job.MNK, 4, "JobMNKBeastChakra", (g, v) =>
            (g.Gauges.Monk.OpoOpoStacks, g.Gauges.Monk.RaptorStacks, g.Gauges.Monk.CoeurlStacks) = (Math.Clamp(v, 0, 1), Math.Clamp(v - 1, 0, 1), Math.Max(v - 2, 0))),
        ["B DRG firstminds focus"] = new('B', Actor.Job.DRG, 2, "JobDRGFirstminds", (g, v) => g.Gauges.Dragoon.FirstmindsFocusCount = v),
        ["B BRD soul voice"] = new('B', Actor.Job.BRD, 100, "JobBRDSoulVoice", (g, v) => g.Gauges.Bard.SoulVoice = v, "JobBRDSoulVoiceThreshold", From: 80),
        ["B PLD confiteor timer"] = new('B', Actor.Job.PLD, 30, "JobPLDConfiteorTimer", (g, v) => g.Gauges.Paladin.ConfiteorComboTimer = Seconds(v)),
        ["B WHM lilies"] = new('B', Actor.Job.WHM, 3, "JobWHMFlowerPetal", (g, v) => g.Gauges.WhiteMage.Lily = v),
        ["B BLM astral soul"] = new('B', Actor.Job.BLM, 6, "JobBLMAstralSoul", (g, v) => g.Gauges.BlackMage.AstralSoulStacks = v),
        ["B SMN summon timer"] = new('B', Actor.Job.SMN, 15, "JobSMNBahamutTimer", (g, v) => g.Gauges.Summoner.SummonTimer = Seconds(v)),
        ["B SCH aetherflow"] = new('B', Actor.Job.SCH, 3, "JobSCHAetherflow", (g, v) => g.Gauges.Scholar.Aetherflow = v),
        ["B NIN ninki"] = new('B', Actor.Job.NIN, 100, "JobNINNinkiGauge", (g, v) => g.Gauges.Ninja.NinkiGauge = v),
        ["B MCH battery"] = new('B', Actor.Job.MCH, 100, "JobMCHBatteryGauge", (g, v) => g.Gauges.Machinist.Battery = v),
        ["B DRK darkside timer"] = new('B', Actor.Job.DRK, 60, "JobDRKDarkside", (g, v) => g.Gauges.DarkKnight.Timer = Seconds(v)),
        ["B AST next card"] = new('B', Actor.Job.AST, 1, "JobASTBalance", (g, v) => Cards(g, AstrologianCard.None, v > 0 ? AstrologianCard.Balance : AstrologianCard.None)),
        ["B SAM meditation"] = new('B', Actor.Job.SAM, 3, "JobSAMMeditation", (g, v) => g.Gauges.Samurai.Meditation = v),
        ["B RDM black mana"] = new('B', Actor.Job.RDM, 100, "JobRDMBlackMana", (g, v) => g.Gauges.RedMage.BlackMana = v),
        ["B GNB cartridges"] = new('B', Actor.Job.GNB, 3, "JobGNBCartridge", (g, v) => g.Gauges.GunBreaker.Cartridge = v),
        ["B DNC esprit"] = new('B', Actor.Job.DNC, 100, "JobDNCEspirit", (g, v) => g.Gauges.Dancer.Esprit = v),
        ["B RPR shroud"] = new('B', Actor.Job.RPR, 100, "JobRPRShrouds", (g, v) => g.Gauges.Reaper.Shroud = v),
        ["B SGE addersting"] = new('B', Actor.Job.SGE, 3, "JobSGEAdderstingStacks", (g, v) => g.Gauges.Sage.Addersting = v),
        ["B VPR serpent offering"] = new('B', Actor.Job.VPR, 100, "JobVPRSerpentOffering", (g, v) => g.Gauges.Viper.SerpentOffering = (byte)v),
        ["B PCT landscape motif"] = new('B', Actor.Job.PCT, 1, "JobPCTLandscape", (g, v) => g.Gauges.Pictomancer.CanvasFlags = v > 0 ? CanvasFlags.Landscape : 0),
        ["B BST pet tactical points"] = new('B', Actor.Job.BST, 100, "JobBSTPetTacticalPoints", (g, v) => g.Gauges.Beastmaster.PetTPGauge = v),

        ["C MNK nadi"] = new('C', Actor.Job.MNK, 2, "JobMNKNadiLunar", (g, v) => g.Gauges.Monk.Nadi = v switch { 0 => NadiFlags.None, 1 => NadiFlags.Lunar, _ => NadiFlags.Lunar | NadiFlags.Solar }, "JobMNKNadiSolar"),
        ["C DRG firstminds focus"] = new('C', Actor.Job.DRG, 2, "JobDRGFirstminds", (g, v) => g.Gauges.Dragoon.FirstmindsFocusCount = v),
        ["C DRK living shadow"] = new('C', Actor.Job.DRK, 22, "JobDRKLivingShadow", (g, v) => g.Gauges.DarkKnight.ShadowTimer = Seconds(v)),
        ["C GNB combo step"] = new('C', Actor.Job.GNB, 2, "JobGNBBloodfestTimer", (g, v) => g.Gauges.GunBreaker.ComboStep = v),
        ["C AST draw"] = new('C', Actor.Job.AST, 1, "JobASTAstralDraw", (g, v) => Cards(g, v > 0 ? AstrologianCard.Balance : AstrologianCard.None, AstrologianCard.None)),
        ["C RDM mana stacks"] = new('C', Actor.Job.RDM, 3, "JobRDMManaStacks", (g, v) => g.Gauges.RedMage.ManaStacks = v),
        ["C SAM kaeshi"] = new('C', Actor.Job.SAM, 1, "JobSAMKaeshiReady", (g, v) => g.Gauges.Samurai.Kaeshi = v > 0 ? KaeshiAction.Goken : KaeshiAction.None),
        ["C VPR reawakened timer"] = new('C', Actor.Job.VPR, 30, "JobVPRReawakened", (g, v) => g.Gauges.Viper.Timer = Seconds(v)),
        ["C PLD confiteor step"] = new('C', Actor.Job.PLD, 3, "JobPLDConfiteorStep", (g, v) => g.Gauges.Paladin.ConfiteorComboStep = v),
        ["C BST natural instinct"] = new('C', Actor.Job.BST, 3, "JobBSTInstinct", (g, v) => g.Gauges.Beastmaster.NaturalInstinct = v),
    };

    private static readonly LayerModes[] _modes = [LayerModes.Interpolate, LayerModes.Fade];

    public static TheoryData<string, LayerModes> Gauges() => new MatrixTheoryData<string, LayerModes>(_gauges.Keys, _modes);

    public static TheoryData<string> Names() => [.. _gauges.Keys];

    public static TheoryData<string, int> Sizes() => new MatrixTheoryData<string, int>(_gauges.Keys, [1, 3, 5, 12, 22]);

    /// <summary>Every job of the game next to each gauge layer it has no gauge for.</summary>
    public static TheoryData<char, Actor.Job> JobsWithout()
    {
        var data = new TheoryData<char, Actor.Job>();
        foreach (char layer in "ABC")
            foreach (var job in Enum.GetValues<Actor.Job>().Except(_gauges.Values.Where(g => g.Layer == layer).Select(g => g.Job)))
                // Warrior B has no value to count, and the first classes of a job share its gauge. They have their own tests.
                if ((layer, job) != ('B', Actor.Job.WAR) && (layer == 'C' || job is not (Actor.Job.PGL or Actor.Job.THM or Actor.Job.ACN))) data.Add(layer, job);
        return data;
    }

    private Gauge Start(string name, int value)
    {
        var gauge = _gauges[name];
        Game.Me.Job = gauge.Job;
        gauge.Set(Game, value);
        return gauge;
    }

    [Theory]
    [MemberData(nameof(Gauges))]
    public async Task AnEmptyGauge_ShowsTheEmptyColourOnEveryKey(string name, LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        var gauge = Start(name, 0);
        Dynamic(board, gauge.Type, mode);

        Tick(2);

        AssertAllNear(board, gauge.Empty);
    }

    [Theory]
    [MemberData(nameof(Gauges))]
    public async Task AFullGauge_ShowsTheFullColourOnEveryKey(string name, LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        var gauge = Start(name, _gauges[name].Max);
        Dynamic(board, gauge.Type, mode);

        Tick(2);
        AssertAllNear(board, gauge.FullAt(gauge.Max));

        // More than the game should ever report. Either full colour will do.
        gauge.Set(Game, gauge.Max * 2);
        Tick(2);
        var colors = Colors(board);
        Assert.Contains(new[] { gauge.Full, gauge.FullAt(gauge.Max) }, name => colors.All(c => Near(c, TestPalette.Rgb(Palette.Entry(name)))));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public async Task AnEmptyGaugeWithBleed_PaintsNothingUnlessItOnlyHasOneColour(string name)
    {
        var board = await PlugAsync(Keys);
        var gauge = Start(name, 0);
        Dynamic(board, gauge.Type, bleed: true);

        Tick(2);

        // These show which card or stance it is, so "none" has a colour too.
        bool isOneColour = name is "A AST card in play" or "B AST next card" or "A GNB royal guard";
        Assert.Equal(All(Keys, isOneColour ? gauge.Empty : Below), Shown(board));
    }

    private static IEnumerable<int> Values(int max) =>
        max <= 6 ? Enumerable.Range(0, max + 1) : new[] { 0, 1, max / 4, max / 2, max * 3 / 4, max - 1, max }.Distinct();

    // The lit keys come first, and a higher value never lights fewer of them.
    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Interpolate_GrowsFromTheFirstKey(string name, int keys)
    {
        var board = await PlugAsync(keys);
        var gauge = Start(name, 0);
        Dynamic(board, gauge.Type);
        var wrong = new List<string>();
        int before = 0;

        foreach (int value in Values(gauge.Max))
        {
            gauge.Set(Game, value);
            Tick(2);
            var shown = Shown(board);
            string full = gauge.FullAt(value);
            int lit = shown.TakeWhile(k => k == full).Count();
            if (shown.Skip(lit).Any(k => k != gauge.Empty)) wrong.Add($"{value}/{gauge.Max}: {string.Join(" ", shown)}");
            else if (lit < before) wrong.Add($"{value}/{gauge.Max}: {lit} keys lit after {before}");
            before = lit;
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Interpolate_LightsAsManyKeysAsTheValue(string name, int keys)
    {
        var board = await PlugAsync(keys);
        var gauge = Start(name, 0);
        Dynamic(board, gauge.Type);
        var wrong = new List<string>();

        foreach (int value in Values(gauge.Max))
        {
            gauge.Set(Game, value);
            Tick(2);
            int lit = Shown(board).Count(k => k == gauge.FullAt(value));
            double exact = (double)value / gauge.Max * keys;
            if (lit < Math.Floor(exact) || lit > Math.Ceiling(exact))
                wrong.Add($"{value}/{gauge.Max}: {lit} keys lit, expected {Math.Floor(exact)} to {Math.Ceiling(exact)} of {keys}");
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Theory]
    [MemberData(nameof(Gauges))]
    public async Task ASteadyValue_KeepsItsColours(string name, LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        var gauge = Start(name, _gauges[name].Max);
        Dynamic(board, gauge.Type, mode);
        Tick(3);
        var first = Shown(board);

        for (int tick = 0; tick < 40; tick++)
        {
            gauge.Set(Game, gauge.Max);
            Tick();
            Assert.Equal(first, Shown(board));
        }
    }

    [Theory]
    [MemberData(nameof(JobsWithout))]
    public async Task AJobWithoutThisGauge_PaintsNothing(char layer, Actor.Job job)
    {
        var board = await PlugAsync(Keys);
        Game.Me.Job = job;
        Dynamic(board, layer switch { 'A' => DynamicLayerType.JobGaugeA, 'B' => DynamicLayerType.JobGaugeB, _ => DynamicLayerType.JobGaugeC });

        Tick(3);

        Assert.Equal(All(Keys, Below), Shown(board));
    }

    // Monk and dragoon have all three gauges. A carpenter has none.
    [Theory]
    [InlineData('A', LayerModes.Interpolate)]
    [InlineData('A', LayerModes.Fade)]
    [InlineData('B', LayerModes.Interpolate)]
    [InlineData('B', LayerModes.Fade)]
    [InlineData('C', LayerModes.Interpolate)]
    [InlineData('C', LayerModes.Fade)]
    public async Task ChangingJob_ShowsTheGaugeOfTheNewJob(char layer, LayerModes mode)
    {
        var monk = _gauges.Values.Single(g => g.Layer == layer && g.Job == Actor.Job.MNK);
        var dragoon = _gauges.Values.Single(g => g.Layer == layer && g.Job == Actor.Job.DRG);
        var board = await PlugAsync(Keys);
        Dynamic(board, monk.Type, mode);
        monk.Set(Game, monk.Max);
        dragoon.Set(Game, dragoon.Max);

        foreach (var job in new[] { Actor.Job.MNK, Actor.Job.DRG, Actor.Job.CPT, Actor.Job.MNK, Actor.Job.WHM, Actor.Job.DRG })
        {
            Game.Me.Job = job;
            Tick(2);
            var gauge = _gauges.Values.SingleOrDefault(g => g.Layer == layer && g.Job == job);
            if (job == Actor.Job.CPT) Assert.Equal(All(Keys, Below), Shown(board));
            else if (gauge == null || job == Actor.Job.WHM) Assert.DoesNotContain(monk.FullAt(monk.Max), Shown(board));
            else AssertAllNear(board, gauge.FullAt(gauge.Max));
        }
    }

    [Theory]
    [MemberData(nameof(Gauges))]
    public async Task DisabledAndEnabledAgain(string name, LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        var gauge = Start(name, _gauges[name].Max);
        var layer = Dynamic(board, gauge.Type, mode);
        Tick(2);

        Edit(layer, l => l.Enabled = false);
        Tick(2);
        Assert.Equal(All(Keys, Below), Shown(board));

        Edit(layer, l => l.Enabled = true);
        Tick(2);
        AssertAllNear(board, gauge.FullAt(gauge.Max));
    }

    [Theory]
    [MemberData(nameof(Gauges))]
    public async Task LoggedOutAndBackIn_AndThePlayerMissing(string name, LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        var gauge = Start(name, _gauges[name].Max);
        Dynamic(board, gauge.Type, mode);
        Tick(2);

        LogOut();
        LogIn();
        var player = Game.Player;
        Game.Player = null;
        Tick(3);
        Game.Player = player;
        Tick(2);

        AssertAllNear(board, gauge.FullAt(gauge.Max));
    }

    [Theory]
    [InlineData('A', LayerModes.Interpolate)]
    [InlineData('A', LayerModes.Fade)]
    [InlineData('B', LayerModes.Interpolate)]
    [InlineData('B', LayerModes.Fade)]
    [InlineData('C', LayerModes.Interpolate)]
    [InlineData('C', LayerModes.Fade)]
    public async Task TwoDevices_AndTwoLayersOnOne(char layer, LayerModes mode)
    {
        var gauge = _gauges.Values.Single(g => g.Layer == layer && g.Job == Actor.Job.MNK);
        Game.Me.Job = gauge.Job;
        gauge.Set(Game, gauge.Max);
        var board = await PlugAsync(Keys);
        var second = await PlugAsync(3, "second");
        var left = Dynamic(board, gauge.Type, mode, keys: board.Keys.Take(6));
        Dynamic(board, gauge.Type, mode, z: 6, keys: board.Keys.Skip(6));
        Dynamic(second, gauge.Type, mode);

        Tick(2);
        AssertAllNear(board, gauge.FullAt(gauge.Max));
        AssertAllNear(second, gauge.FullAt(gauge.Max));

        Delete(left);
        gauge.Set(Game, 0);
        Tick(2);
        Assert.Equal(All(6, Below), Shown(board, board.Keys.Take(6)));
        AssertAllNear(board, gauge.Empty, board.Keys.Skip(6));
        AssertAllNear(second, gauge.Empty);
    }

    [Theory]
    [InlineData(LayerModes.Interpolate)]
    [InlineData(LayerModes.Fade)]
    public async Task WarriorB_ShowsTheStanceOnEveryKey(LayerModes mode)
    {
        var board = await PlugAsync(Keys);
        Game.Me.Job = Actor.Job.WAR;
        Dynamic(board, DynamicLayerType.JobGaugeB, mode);

        Tick(2);
        AssertAllNear(board, "JobWARNonDefiance");

        Status(Game, "Defiance", true);
        Tick(2);
        AssertAllNear(board, "JobWARDefiance");

        Status(Game, "Defiance", false);
        Tick(2);
        AssertAllNear(board, "JobWARNonDefiance");
    }

    /// <summary>A full gauge A in a state that has its own palette entry.</summary>
    public static TheoryData<string, string> States() => new()
    {
        { "A PLD oath gauge", "JobPLDIronWill" },
        { "A DRK blood", "JobDRKGrit" },
        { "A SCH faerie gauge", "JobSCHSeraph" },
        { "A SCH faerie gauge", "JobSCHDismissedFairy" },
        { "A MCH heat", "JobMCHOverheat" },
        { "A BLM stance timer", "JobBLMUmbralIce" },
        { "A BLM stance timer", "JobBLMParadox" },
        { "A SMN attunement timer", "JobSMNTitan" },
        { "A SMN attunement timer", "JobSMNGaruda" },
        { "A BRD song timer", "JobBRDArmys" },
        { "A BRD song timer", "JobBRDMinuet" },
        { "A BRD song timer", "JobBRDRepertoire" },
        { "A SGE addersgall timer", "JobSGEAddersgallStacks" },
        { "B WHM lilies", "JobWHMBloodLily" },
        { "B SMN summon timer", "JobSMNPhoenixTimer" },
        { "B SMN summon timer", "JobSMNDreadwyrmTimer" },
        { "B SMN summon timer", "JobSMNCarbuncleTimer" },
        { "C AST draw", "JobASTUmbralDraw" },
        { "C VPR reawakened timer", "JobVPRSerpentCombo" },
    };

    [Theory]
    [MemberData(nameof(States))]
    public async Task AStateOfTheJob_HasItsOwnColour(string name, string colour)
    {
        var board = await PlugAsync(Keys);
        var gauge = Start(name, _gauges[name].Max);
        var resources = Game.Gauges;
        switch (colour)
        {
            case "JobPLDIronWill": Status(Game, "Iron Will", true); break;
            case "JobDRKGrit": Status(Game, "Grit", true); break;
            case "JobSCHSeraph": Status(Game, "Summon Seraph", true); break;
            case "JobSCHDismissedFairy": resources.Scholar.DismissedFairy = true; break;
            case "JobMCHOverheat": (resources.Machinist.TimerActive, resources.Machinist.OverheatTimer) = (true, Seconds(5)); break;
            case "JobBLMUmbralIce": (resources.BlackMage.AstralStacks, resources.BlackMage.UmbralStacks) = (0, 3); break;
            case "JobBLMParadox": resources.BlackMage.ParadoxActive = true; break;
            case "JobSMNTitan": resources.Summoner.Attunement = 2; break;
            case "JobSMNGaruda": resources.Summoner.Attunement = 3; break;
            case "JobBRDArmys": resources.Bard.ActiveSong = SongFlags.ArmysPaeon; break;
            case "JobBRDMinuet": resources.Bard.ActiveSong = SongFlags.WanderersMinuet; break;
            case "JobBRDRepertoire": (resources.Bard.ActiveSong, resources.Bard.Repertoire) = (SongFlags.WanderersMinuet, 3); break;
            case "JobSGEAddersgallStacks": resources.Sage.Addersgall = 3; break;
            case "JobWHMBloodLily": resources.WhiteMage.BloodLily = 3; break;
            case "JobSMNPhoenixTimer": resources.Summoner.Aether = PhoenixNext; break;
            case "JobSMNDreadwyrmTimer": Game.Me.Level = 60; break;
            case "JobSMNCarbuncleTimer": Game.Me.Level = 50; break;
            case "JobASTUmbralDraw": resources.Astrologian.DrawType = AstrologianDraw.Umbral; break;
            case "JobVPRSerpentCombo": (resources.Viper.Timer, resources.Viper.SerpentCombo) = (TimeSpan.Zero, SerpentCombo.DeathRattle); break;
        }
        Dynamic(board, gauge.Type);

        Tick(2);

        AssertAllNear(board, colour);
    }

    [Theory]
    [InlineData("A MNK chakra", Actor.Job.PGL)]
    [InlineData("B MNK beast chakra", Actor.Job.PGL)]
    [InlineData("A BLM stance timer", Actor.Job.THM)]
    [InlineData("B BLM astral soul", Actor.Job.THM)]
    [InlineData("A SMN attunement timer", Actor.Job.ACN)]
    public async Task AClass_ShowsTheGaugeOfItsJob(string name, Actor.Job job)
    {
        var board = await PlugAsync(Keys);
        var gauge = Start(name, _gauges[name].Max);
        Game.Me.Job = job;
        Dynamic(board, gauge.Type);

        Tick(2);

        AssertAllNear(board, gauge.FullAt(gauge.Max));
    }

    // The game counts down the time of a primal in the summon timer too.
    [Fact]
    public async Task SummonerB_IsEmptyWhileAPrimalIsOut()
    {
        var board = await PlugAsync(Keys);
        var gauge = Start("B SMN summon timer", 15);
        (Game.Gauges.Summoner.Attunement, Game.Gauges.Summoner.AttunementTimer) = (1, Seconds(30));
        Dynamic(board, gauge.Type);

        Tick(2);

        AssertAllNear(board, gauge.Empty);
    }

    [Theory]
    [InlineData(1, 6)]
    [InlineData(2, 12)]
    [InlineData(3, 6)]
    [InlineData(4, 12)]
    public async Task GunbreakerC_CountsTheStepsOfBothCombos(int step, int lit)
    {
        var board = await PlugAsync(Keys);
        var gauge = Start("C GNB combo step", step);
        Dynamic(board, gauge.Type);

        Tick(2);

        Assert.Equal(lit, Shown(board).Count(k => k == gauge.Full));
    }

    [Fact]
    public void EveryGauge_HasItsOwnHelpText()
    {
        string[] missing = [.. _gauges.Values.Where(g => LayerItemViewModel.GaugeHelp(g.Job, g.Type) == null).Select(g => $"{g.Job} {g.Layer}")];
        Assert.Empty(missing);
        Assert.NotNull(LayerItemViewModel.GaugeHelp(Actor.Job.WAR, DynamicLayerType.JobGaugeB));
        Assert.Equal(LayerItemViewModel.GaugeHelp(Actor.Job.MNK, DynamicLayerType.JobGaugeA), LayerItemViewModel.GaugeHelp(Actor.Job.PGL, DynamicLayerType.JobGaugeA));
    }

    // The level cap went from 90 to 100 with Dawntrail.
    [Theory]
    [InlineData(90, false, "JobSMNBahamutTimer")]
    [InlineData(91, false, "JobSMNBahamutTimer")]
    [InlineData(100, false, "JobSMNBahamutTimer")]
    [InlineData(100, true, "JobSMNPhoenixTimer")]
    public async Task SummonerB_KeepsTheColourOfTheSummonAboveLevelNinety(int level, bool phoenix, string colour)
    {
        var board = await PlugAsync(Keys);
        var gauge = Start("B SMN summon timer", 15);
        Game.Me.Level = (byte)level;
        if (phoenix) Game.Gauges.Summoner.Aether = PhoenixNext;
        Dynamic(board, gauge.Type);

        Tick(2);

        AssertAllNear(board, colour);
    }
}
