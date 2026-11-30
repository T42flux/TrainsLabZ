using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>
/// Shared environment clock (report 72 E01). It advances in simulation seconds,
/// wraps at midnight and freezes whenever the owning simulation clock freezes.
///
/// Decoded original values:
///  * Outback Australia Free Drive ("Time and Rate" rule, kuid -3:10113,
///    script TimeRateRule) authors hour=10, mins=0, rate=0. Record 70 D03
///    executed the compiled SetProperties body and captured those statics.
///  * The mobile session settings default strings are starting time 12:00 and
///    time rate 10x, over a 0..14 discrete rate slider
///    (Data/Driver/settings.txt + Data/InterfaceTextHandheld.txt).
///  * The original driving HUD capture shows "TIME: 10:00:41" after roughly
///    41 s of play, so the running clock advances at 1 simulated second per
///    simulated second (rate index 0 is not a proven frozen state).
///
/// Native rate multipliers were recovered from both original config string
/// tables (record 73). The lighting palette remains an approximation; native
/// palette/physics parity is not implied by the exact time-rate table.
/// </summary>
public sealed class EnvironmentClock
{
    /// <summary>Hours since local midnight, 0..24.</summary>
    public double TimeOfDayHours { get; private set; } = 12.0;
    /// <summary>Environment hours per simulated second (1.0 = original HUD pace).</summary>
    public double Rate { get; set; } = 1.0;
    /// <summary>Where the starting value came from (source file or default).</summary>
    public string Source { get; private set; } =
        "default 12:00 (mobile session default; no TimeRate rule decoded)";
    /// <summary>Authored timeraterule.rate index when the source session has one.</summary>
    public double? AuthoredRateIndex { get; private set; }
    /// <summary>Simulated seconds accumulated since the clock was created.</summary>
    public double TotalSimSeconds { get; private set; }
    /// <summary>Port calendar; independent of the session's elapsed-time goals.</summary>
    public DateOnly WorldDate { get; private set; } = DateOnly.FromDateTime(DateTime.Today);
    public void SetDate(DateOnly date) => WorldDate = date;
    public static DateOnly? ReadSavedDate92(string? text)
    {
        if (text is null) return null; // older saves keep their initialized calendar
        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var date))
            throw new InvalidDataException("Invalid saved environment date");
        return date;
    }

    public void SetTimeOfDay(double hours, string source)
    {
        TimeOfDayHours = Wrap(hours);
        Source = source;
    }

    // Original QuickDrive 401543:1184 string-table/time-rate-1..15,
    // and TimeRateRule::Pause: authored 0 is default 1x; positive values
    // subtract one before calling World.SetGameTimeRate.
    public static readonly double[] NativeRateMultipliers =
        {1,2,4,8,16,32,60,120,240,360,480,720,960,1200,1440};
    public static double NativeRate(int index)
    {
        if(index<0 || index>=NativeRateMultipliers.Length)
            throw new ArgumentOutOfRangeException(nameof(index));
        return NativeRateMultipliers[index];
    }
    public void SetAuthoredRateIndex(double? index)
    {
        if(index is double value && (!double.IsFinite(value)||value<0||value>15||value!=Math.Truncate(value)))
            throw new ArgumentOutOfRangeException(nameof(index));
        AuthoredRateIndex=index;
        Rate=index is null||index==0?1:NativeRate(checked((int)index.Value)-1);
    }

    /// <summary>Advances by simulated seconds. A non-positive rate keeps the
    /// time-of-day fixed while the simulation itself still runs (the rate is
    /// persisted, not silently renormalised).</summary>
    public void Advance(double simSeconds)
    {
        if (!double.IsFinite(simSeconds) || simSeconds <= 0)
            return;
        TotalSimSeconds += simSeconds;
        if (Rate <= 0 || !double.IsFinite(Rate))
            return;
        double hours = TimeOfDayHours + simSeconds * Rate / 3600.0;
        if (!double.IsFinite(hours)) return;
        double days = Math.Floor(hours / 24);
        int available = DateOnly.MaxValue.DayNumber - WorldDate.DayNumber;
        if (days > 0) WorldDate = WorldDate.AddDays((int)Math.Min(days, available));
        TimeOfDayHours = Wrap(hours);
    }

    /// <summary>Publish the existing gameplay clock to the original World time
    /// readback used by scripts/tickers. No second clock or extra step is advanced.
    /// World phase0 is noon; the normal live phase wraps into[0,1).</summary>
    public void PublishGameTime(NativeWorldSettings settings)
    {
        double phase=TimeOfDayHours/24d-.5d;
        phase-=Math.Floor(phase);
        settings.SetTime((float)phase);
    }

    public static double Wrap(double hours)
    {
        if (!double.IsFinite(hours))
            return 0;
        double wrapped = hours % 24.0;
        return wrapped < 0 ? wrapped + 24.0 : wrapped;
    }

    /// <summary>Original HUD format: "TIME: 10:00:41" (hh:mm:ss, midnight wraps).</summary>
    public static string Format(double hours)
    {
        double wrapped = Wrap(hours);
        int total = (int)Math.Floor(wrapped * 3600.0 + 1e-6);
        int h = total / 3600 % 24;
        int m = total / 60 % 60;
        int s = total % 60;
        return $"{h:00}:{m:00}:{s:00}";
    }

    /// <summary>Reads the authored Time and Rate rule from the map's exported
    /// source session. Returns false when the map has no such rule.</summary>
    public static bool TryReadSourceSession(string assetsDir, string mapId,
        out double hours, out double? rateIndex, out string source)
        =>TryReadSourceSessionPath(Path.Combine(assetsDir,"maps",mapId,"source_session.json"),out hours,out rateIndex,out source);

    public static bool TryReadSourceSessionPath(string path,
        out double hours,out double? rateIndex,out string source)
    {
        hours = 12.0;
        rateIndex = null;
        source = "default 12:00 (mobile session default; no TimeRate rule decoded)";
        try
        {
            if (!File.Exists(path))
                return false;
            using System.Text.Json.JsonDocument doc =
                System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            if (!doc.RootElement.TryGetProperty("semantics", out var semantics) ||
                !semantics.TryGetProperty("rules", out var rules) ||
                rules.ValueKind != System.Text.Json.JsonValueKind.Array)
                return false;
            foreach (var rule in rules.EnumerateArray())
            {
                string script = rule.TryGetProperty("script", out var s)
                    ? s.GetString() ?? "" : "";
                string kuid = rule.TryGetProperty("kuid", out var k)
                    ? k.GetString() ?? "" : "";
                if (!string.Equals(script, "TimeRateRule", StringComparison.Ordinal) &&
                    kuid != "-3:10113")
                    continue;
                if (!rule.TryGetProperty("instance", out var instance))
                    continue;
                int hour = ReadInt(instance, "timeraterule.hour", 12);
                int mins = ReadInt(instance, "timeraterule.mins", 0);
                if (hour is < 0 or > 23 || mins is < 0 or > 59)
                    continue;
                rateIndex = ReadInt(instance, "timeraterule.rate", 0);
                hours = hour + mins / 60.0;
                source = $"source_session.json TimeRateRule {kuid}: " +
                         $"hour={hour} mins={mins} rate={rateIndex:0}";
                return true;
            }
        }
        catch (Exception e)
        {
            source = "source_session.json unreadable: " + e.Message;
        }
        return false;
    }

    private static int ReadInt(System.Text.Json.JsonElement instance, string key,
        int fallback)
    {
        if (!instance.TryGetProperty(key, out var value))
            return fallback;
        if (value.ValueKind == System.Text.Json.JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
                if (item.ValueKind == System.Text.Json.JsonValueKind.Number)
                    return (int)Math.Round(item.GetDouble());
            return fallback;
        }
        return value.ValueKind == System.Text.Json.JsonValueKind.Number
            ? (int)Math.Round(value.GetDouble()) : fallback;
    }
}

/// <summary>One sampled lighting state for the renderer and water shader.</summary>
public readonly record struct EnvironmentState(
    Vector3 SunDirection,
    Vector3 SunColor,
    Vector3 AmbientSky,
    Vector3 AmbientGround,
    Vector3 FogColor,
    Vector3 SkyZenith,
    Vector3 SkyHorizon,
    Vector3 SunTint,
    float NightFactor, double TimeOfDayHours = 12d, float FogDensity = .00025f)
{
    public Vector3 SunSpecular { get; init; }
}

/// <summary>
/// Keyframed environment palette. The noon key is exactly the v41 daylight
/// constants (renderer fields before this feature), so the current daytime look
/// is preserved at 12:00; night, dawn and dusk are labelled design
/// approximations. NightFactor drives the source-tagged night meshes.
/// </summary>
public static class EnvironmentPalette
{
    private readonly record struct Key(double Hour, Vector3 Direction,
        Vector3 Sun, Vector3 AmbSky, Vector3 AmbGround, Vector3 Fog,
        Vector3 Zenith, Vector3 Horizon, Vector3 Tint, float Night);

    private static readonly Key[] Keys =
    {
        new(0.0,  new(0.32f, 0.42f, -0.55f),
            new(0.050f, 0.055f, 0.080f), new(0.070f, 0.085f, 0.135f),
            new(0.040f, 0.045f, 0.060f), new(0.040f, 0.055f, 0.095f),
            new(0.012f, 0.025f, 0.080f), new(0.050f, 0.075f, 0.130f),
            new(0.50f, 0.58f, 0.80f), 1f),
        new(4.5,  new(0.32f, 0.42f, -0.55f),
            new(0.050f, 0.055f, 0.080f), new(0.070f, 0.085f, 0.135f),
            new(0.040f, 0.045f, 0.060f), new(0.040f, 0.055f, 0.095f),
            new(0.012f, 0.025f, 0.080f), new(0.050f, 0.075f, 0.130f),
            new(0.50f, 0.58f, 0.80f), 1f),
        new(6.0,  new(0.85f, 0.06f, -0.25f),
            new(0.620f, 0.340f, 0.180f), new(0.300f, 0.320f, 0.400f),
            new(0.180f, 0.160f, 0.140f), new(0.680f, 0.550f, 0.460f),
            new(0.160f, 0.260f, 0.520f), new(0.950f, 0.580f, 0.340f),
            new(1.00f, 0.72f, 0.50f), 0.5f),
        new(7.5,  new(0.60f, 0.38f, 0.12f),
            new(0.860f, 0.780f, 0.620f), new(0.400f, 0.440f, 0.500f),
            new(0.300f, 0.290f, 0.260f), new(0.710f, 0.770f, 0.850f),
            new(0.300f, 0.480f, 0.780f), new(0.750f, 0.800f, 0.860f),
            new(1.00f, 0.93f, 0.80f), 0f),
        new(12.0, new(0.45f, 0.62f, 0.52f),
            new(0.720f, 0.680f, 0.580f), new(0.400f, 0.440f, 0.500f),
            new(0.300f, 0.290f, 0.260f), new(0.710f, 0.780f, 0.860f),
            new(0.340f, 0.520f, 0.800f), new(0.710f, 0.780f, 0.860f),
            new(1.00f, 0.96f, 0.86f), 0f),
        new(16.5, new(0.50f, 0.42f, -0.18f),
            new(0.780f, 0.720f, 0.580f), new(0.400f, 0.430f, 0.490f),
            new(0.300f, 0.280f, 0.250f), new(0.720f, 0.760f, 0.840f),
            new(0.330f, 0.500f, 0.790f), new(0.740f, 0.780f, 0.850f),
            new(1.00f, 0.94f, 0.82f), 0f),
        new(18.0, new(-0.55f, 0.10f, -0.62f),
            new(0.580f, 0.300f, 0.160f), new(0.280f, 0.280f, 0.360f),
            new(0.160f, 0.140f, 0.130f), new(0.620f, 0.480f, 0.420f),
            new(0.140f, 0.220f, 0.460f), new(0.920f, 0.480f, 0.280f),
            new(1.00f, 0.62f, 0.42f), 0.5f),
        new(19.5, new(0.32f, 0.42f, -0.55f),
            new(0.050f, 0.055f, 0.080f), new(0.070f, 0.085f, 0.135f),
            new(0.040f, 0.045f, 0.060f), new(0.040f, 0.055f, 0.095f),
            new(0.012f, 0.025f, 0.080f), new(0.050f, 0.075f, 0.130f),
            new(0.50f, 0.58f, 0.80f), 1f),
        new(24.0, new(0.32f, 0.42f, -0.55f),
            new(0.050f, 0.055f, 0.080f), new(0.070f, 0.085f, 0.135f),
            new(0.040f, 0.045f, 0.060f), new(0.040f, 0.055f, 0.095f),
            new(0.012f, 0.025f, 0.080f), new(0.050f, 0.075f, 0.130f),
            new(0.50f, 0.58f, 0.80f), 1f),
    };

    public static EnvironmentState Sample(double hours)
    {
        double h = EnvironmentClock.Wrap(hours);
        int upper = 1;
        while (upper < Keys.Length - 1 && Keys[upper].Hour < h)
            upper++;
        ref readonly Key a = ref Keys[upper - 1];
        ref readonly Key b = ref Keys[upper];
        double span = b.Hour - a.Hour;
        float t = span <= 0 ? 0f : (float)((h - a.Hour) / span);
        t = t * t * (3f - 2f * t);
        Vector3 direction = Vector3.Lerp(a.Direction, b.Direction, t);
        if (direction.LengthSquared > 1e-8f)
            direction = Vector3.Normalize(direction);
        return new EnvironmentState(
            direction,
            Vector3.Lerp(a.Sun, b.Sun, t),
            Vector3.Lerp(a.AmbSky, b.AmbSky, t),
            Vector3.Lerp(a.AmbGround, b.AmbGround, t),
            Vector3.Lerp(a.Fog, b.Fog, t),
            Vector3.Lerp(a.Zenith, b.Zenith, t),
            Vector3.Lerp(a.Horizon, b.Horizon, t),
            Vector3.Lerp(a.Tint, b.Tint, t),
            MathHelper.Lerp(a.Night, b.Night, t), h);
    }

    /// <summary>Perceptual luminance, used by tests and diagnostics only.</summary>
    public static float Luminance(Vector3 color) =>
        color.X * 0.2126f + color.Y * 0.7152f + color.Z * 0.0722f;
}
