using Chromatics.Layers;

namespace Chromatics.Tests.Layers;

[Collection("Effects")]
public class RaidDirectorTests
{
    private const double Tick = 0.05;
    private const uint Silence = RaidEffectState.SilenceBgmId;

    private readonly RaidDirector _director = new();
    private DateTime _now = new(2027, 1, 1);
    private RaidMoment _moment = new("Limsa Lominsa", false, 5, false, 0, default);

    public RaidDirectorTests() => Ask();

    private RaidScene Ask() => _director.Direct(_moment with { Now = _now });

    private void Wait(double seconds)
    {
        for (var until = _now.AddSeconds(seconds); _now < until; _now = _now.AddSeconds(Tick)) Ask();
    }

    private void Enter(string zone, uint bgm) => _moment = new(zone, true, bgm, false, 0, default);

    private double SecondsUntil(Func<RaidScene, bool> reached)
    {
        for (var start = _now; (_now - start).TotalSeconds < 30; _now = _now.AddSeconds(Tick))
            if (reached(Ask())) return (_now - start).TotalSeconds;
        throw new TimeoutException("The scene never came.");
    }

    private static bool Plays(RaidScene scene) => scene.Kind == RaidSceneKind.Effect;

    private static void Near(double expected, double actual) => Assert.InRange(actual, expected - 0.001, expected + Tick + 0.001);

    [Fact]
    public void OutsideAnInstance_NothingShows()
    {
        _moment = _moment with { Zone = "Rebel Ring" };
        Assert.Equal(RaidSceneKind.None, Ask().Kind);
    }

    [Fact]
    public void MusicAlreadyPlaying_StartsAtOnce()
    {
        Enter("Rebel Ring", 4000);
        Assert.Equal("Rebel Ring (Sugar Riot)", Ask().Effect?.Name);
    }

    [Fact]
    public void SilentEntry_StaysBlack_ThenStartsTwoSecondsIntoTheMusic()
    {
        Enter("Rebel Ring", 0);
        Assert.Equal(RaidSceneKind.Black, Ask().Kind);
        Wait(5);
        Assert.Equal(RaidSceneKind.Black, Ask().Kind);

        _moment = _moment with { BgmId = 4000 };
        Near(2, SecondsUntil(Plays));
    }

    [Fact]
    public void SilenceMidFight_StaysBlack_ThenStartsHalfASecondIntoTheMusic()
    {
        Enter("Rebel Ring", 4000);
        Wait(3);
        _moment = _moment with { BgmId = Silence };
        Assert.Equal(RaidSceneKind.Black, Ask().Kind);
        Wait(3);
        _moment = _moment with { BgmId = 4001 };
        Near(0.5, SecondsUntil(Plays));
    }

    [Theory]
    [InlineData("Hunter's Ring", 20149u, 20150u)]
    [InlineData("Hunting Ground", 20149u, 20150u)]
    [InlineData("Akh Afah Amphitheatre", 230u, 231u)]
    public void AFightThatFollowsItsMusic_WaitsForEachTrack(string zone, uint first, uint second)
    {
        Enter(zone, first);
        Near(1.25, SecondsUntil(Plays));
        var before = Ask();

        _moment = _moment with { BgmId = second };
        Assert.Equal(RaidSceneKind.Black, Ask().Kind);
        Near(1.25, SecondsUntil(Plays));
        Assert.Equal(second, Ask().Effect!.BgmId);
        Assert.NotEqual(before, Ask());
    }

    [Fact]
    public void AnotherTrackInAnOrdinaryFight_KeepsTheEffectRunning()
    {
        Enter("Rebel Ring", 4000);
        var scene = Ask();
        _moment = _moment with { BgmId = 4001 };
        Assert.Equal(scene, Ask());
    }

    [Theory]
    [InlineData(0.0, 11.0)]    // no cutscene
    [InlineData(1.0, 11.0)]    // a loading screen looks like a short cutscene
    [InlineData(6.0, 9.5)]     // a cutscene that was skipped or has ended
    public void Arcadia_FlashesOnTheCue(double cutscene, double flashAt)
    {
        Enter("Arcadia", EffectCatalog.ArcadiaPhase1Bgm);
        _moment = _moment with { InCutscene = cutscene > 0 };
        Wait(cutscene);
        _moment = _moment with { InCutscene = false };

        SecondsUntil(s => s.Effect == EffectCatalog.ArcadiaIntro);
        Near(flashAt, SecondsUntil(s => s.Kind == RaidSceneKind.RedFlash));
        Near(0.4, SecondsUntil(s => s.Effect == EffectCatalog.ArcadiaAfterFlash));
    }

    [Fact]
    public void Arcadia_MusicInsideTheCutscene_StartsThere()
    {
        Enter("Arcadia", EffectCatalog.ArcadiaPhase1Bgm);
        _moment = _moment with { InCutscene = true, CutsceneBgmId = EffectCatalog.ArcadiaPhase1Bgm };
        Near(4, SecondsUntil(Plays));
        Near(11, SecondsUntil(s => s.Kind == RaidSceneKind.RedFlash));
    }

    [Fact]
    public void Arcadia_ASlowTickDoesNotSwallowTheFlash()
    {
        Enter("Arcadia", EffectCatalog.ArcadiaPhase1Bgm);
        SecondsUntil(Plays);
        Wait(10.5);
        _now = _now.AddSeconds(2);
        Assert.Equal(RaidSceneKind.RedFlash, Ask().Kind);
    }

    [Fact]
    public void Arcadia_ComingBackAfterTheCue_SkipsTheFlash()
    {
        Enter("Arcadia", EffectCatalog.ArcadiaPhase1Bgm);
        SecondsUntil(Plays);
        _moment = _moment with { BgmId = 777 };
        Assert.Equal(RaidSceneKind.Black, Ask().Kind);
        Wait(15);
        _moment = _moment with { BgmId = EffectCatalog.ArcadiaPhase1Bgm };
        Assert.Equal(EffectCatalog.ArcadiaAfterFlash, Ask().Effect);
    }

    [Fact]
    public void Arcadia_SecondPhase_StartsWithItsMusic()
    {
        Enter("Arcadia", EffectCatalog.ArcadiaPhase1Bgm);
        Wait(20);
        _moment = _moment with { BgmId = EffectCatalog.ArcadiaPhase2Bgm };
        Assert.Equal("Arcadia P2", Ask().Effect?.Name);
    }

    [Fact]
    public void VictoryFanfare_EndsTheEffect()
    {
        Enter("Rebel Ring", 4000);
        Ask();
        _moment = _moment with { BgmId = RaidEffectState.VictoryBgmId };
        Assert.Equal(RaidSceneKind.None, Ask().Kind);
    }

    [Fact]
    public void EveryDeviceGetsTheSameAnswerInATick()
    {
        Enter("Arcadia", 0);
        uint[] music = [0, EffectCatalog.ArcadiaPhase1Bgm, Silence, EffectCatalog.ArcadiaPhase1Bgm, EffectCatalog.ArcadiaPhase2Bgm];
        foreach (var bgm in music)
        {
            _moment = _moment with { BgmId = bgm };
            for (int i = 0; i < 300; i++, _now = _now.AddSeconds(Tick)) Assert.Equal(Ask(), Ask());
        }
    }
}
