using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// Report 72 E01: environment clock wiring. The clock starts from the map's
/// authored source session (Outback Australia Free Drive: TimeRateRule
/// hour=10 mins=0) or the mobile session default 12:00, advances with the
/// simulation clock and freezes whenever the simulation clock freezes.
/// </summary>
public sealed partial class TrainzLabWindow
{
    private void InitEnvironmentFromSource()
    {
        if (_scene is null)
            return;
        SceneAssets assets = _scene.Assets;
        _environment.SetDate(DateOnly.FromDateTime(DateTime.Today));
        _environmentDraft92 = null;
        _renderer?.LoadOriginalStars(_options.AssetsDir); // fix-20261103: global sky assets, not route context
        _renderer?.ConfigureWorldEnvironment111(assets.MapId, _sim?.WorldSettings);
        double hours=10;double? rateIndex=1;
        string source="original route QuickDrive constructor defaults";
        bool authored = assets.RouteQuickDrive115 is null&&EnvironmentClock.TryReadSourceSessionPath(assets.SourceSessionPath,
            out hours, out rateIndex, out source);
        if (!authored && assets.AuthoredSession is null &&
            NativeWorldEnvironment111.SavedRouteStartHours98(assets.MapId) is double savedHours)
        {
            hours = savedHours;
            source = "original route environment clock";
        }
        _environment.SetTimeOfDay(hours, source);
        _environment.SetAuthoredRateIndex(authored ? rateIndex : null);
        if (_options.StartTimeOfDay is double forced)
            _environment.SetTimeOfDay(forced,
                $"debug --time-of-day override; {source}");
        if (_options.TimeRate is double forcedRate)
        {
            _environment.Rate = forcedRate;
            Console.WriteLine($"environment: debug --time-rate {forcedRate:F3}x " +
                "(accelerated time is a test/debug tool, not the session default)");
        }
        _environmentState = EnvironmentPalette.Sample(_environment.TimeOfDayHours);
        _renderer?.ApplyEnvironment(_environmentState);
        Console.WriteLine($"environment: {EnvironmentClock.Format(_environment.TimeOfDayHours)}" +
            $" ({_environment.Source}) rate {_environment.Rate:F3}x" +
            (_environment.AuthoredRateIndex is double idx
                ? $" authored rate index {idx:0}" : ""));
    }

    /// <summary>Test/debug entry point: sets the environment clock to an exact
    /// time of day and re-applies the lighting immediately (paused captures).</summary>
    private void SetEnvironmentTimeOfDay(double hours, string source)
    {
        _environment.SetTimeOfDay(hours, source);
        _environmentState = EnvironmentPalette.Sample(_environment.TimeOfDayHours);
        if (_sim is {} sim) _environment.PublishGameTime(sim.WorldSettings);
        _renderer?.ApplyEnvironment(_environmentState);
        Console.WriteLine($"environment: {EnvironmentClock.Format(_environment.TimeOfDayHours)}" +
            $" ({source}); night factor {_environmentState.NightFactor:F2}");
    }

    private string EnvironmentHudLine()
    {
        string elapsed = TimeSpan.FromSeconds(_clock).ToString(@"hh\:mm\:ss");
        return $"TIME: {EnvironmentClock.Format(_environment.TimeOfDayHours)} " +
               $"(elapsed {elapsed}, rate {_environment.Rate:0.##}x)";
    }
}
