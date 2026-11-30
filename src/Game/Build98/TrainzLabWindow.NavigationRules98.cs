using System.Text;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private const float NavigationNextDistance98 = 400f;
    private const float NavigationTrackSearchDistance98 = 2000f;
    private record NavigationSprite98(SessionNavigationIcon93 Icon, Vector3 Position, float Distance, float Alpha, string Text);
    private NavigationSprite98[] _authoredNavigationSprites98 = [];
    private readonly Dictionary<string, TrackPose?> _navigationTrackPoses98 = new(StringComparer.Ordinal);
    private TrainSim? _navigationWorld98;

    private bool PlayNavigationPointSound98()
    {
        const string id = "ui:navpoint-complete";
        const string sha = "b78e1fb38723b78db475fb3d9fbbe962ac8c4e102fb93700ac7eee4a477a8066";
        return _audio is { Enabled: true } audio && audio.RegisterOriginalSample(id,"ui/navpoint-complete.wav",sha) &&
            audio.Play(id,voiceClass:AudioEngine.VoiceClass.Event);
    }

    private static string NavigationDisplayText98(string text)
    {
        // The original point stores a shortened presentation string. The authored
        // session string and its token remain available to Surveyor and saves.
        int bytes=0, end=0;
        foreach (var rune in text.EnumerateRunes())
        {
            bytes+=rune.Utf8SequenceLength;
            if(bytes>25)break;
            end+=rune.Utf16SequenceLength;
        }
        return text[..end];
    }

    private void PublishAuthoredNavigation98(string? selectedVehicleKey)
    {
        _authoredNavigationSprites98 = [];
        if (_shellState is not (ShellStateKind.Driver or ShellStateKind.Paused) ||
            selectedVehicleKey is null || _sim is not { } sim || _gslHost is not { } host) return;
        var sets = host.ReadNavigationSets98(selectedVehicleKey);
        if (sets.Count == 0 || sim.ResolveSessionNavigationTarget93(selectedVehicleKey) is not { } origin) return;
        if (!ReferenceEquals(sim, _navigationWorld98))
        {
            _navigationTrackPoses98.Clear();
            _navigationWorld98 = sim;
        }

        var travelPose = DriverTravelPose(ActiveShellTrain());
        var from = new Vector3((float)origin.X, (float)origin.Y, (float)origin.Z);
        var placements = new Dictionary<string, (Vector3 Position, float Distance)>(StringComparer.Ordinal);
        foreach (var point in sets.SelectMany(set => set.PlacementPoints13()))
        {
            if (placements.ContainsKey(point.RouteId) || sim.ResolveSessionNavigationTarget93(point.RouteId) is not { } location)
                continue;
            var to = new Vector3((float)location.X, (float)location.Y, (float)location.Z);
            float metres = (to - from).Length;
            if (travelPose is { } travel)
            {
                if (!_navigationTrackPoses98.TryGetValue(point.RouteId, out var target))
                {
                    target = DriverTargetTrackPose(to, null, null, out var found) ? found : null;
                    _navigationTrackPoses98.Add(point.RouteId, target);
                }
                if (target is { } onTrack)
                    metres = NavigationRouteDistance98(travel, onTrack, metres);
            }
            placements.Add(point.RouteId, (to, metres));
        }

        _authoredNavigationSprites98 = sets.SelectMany(set =>
                set.Presentation(point => placements.TryGetValue(point.RouteId, out var where) ? where.Distance : float.PositiveInfinity,
                    NavigationNextDistance98))
            .Where(row => placements.ContainsKey(row.Point.RouteId))
            .Select(row =>
            {
                var where = placements[row.Point.RouteId];
                return new NavigationSprite98(row.Point.Icon, where.Position, MathF.Abs(where.Distance), row.Alpha,
                    NavigationDisplayText98(row.Point.Text));
            }).ToArray();
    }

    private float NavigationRouteDistance98(TrackPose travel, TrackPose target, float straightLineMetres)
    {
        // ANG1 0x322280 tries the forward rail search first, even on a loop.
        if (NavigationTrackDistance98(travel, target) is { } ahead) return ahead;
        var reverse = new TrackPose { Edge = travel.Edge, S = travel.S, Dir = (sbyte)-travel.Dir };
        return NavigationTrackDistance98(reverse, target) is { } behind ? -behind : straightLineMetres;
    }

    private float? NavigationTrackDistance98(TrackPose start, TrackPose target)
    {
        // The original same-edge path uses the signed delta without the telemetry tolerance.
        float? distance = start.Edge == target.Edge
            ? (target.S - start.S) * (start.Dir > 0 ? 1f : -1f)
            : DriverTrackDistanceAhead(start, target.Edge, target.S, NavigationTrackSearchDistance98);
        return distance is >= 0f and < NavigationTrackSearchDistance98 ? distance : null;
    }

    private static string DriverNavigationDistanceText98(float signedMetres, bool metric)
    {
        if (!float.IsFinite(signedMetres) || signedMetres <= int.MinValue || signedMetres >= 2147483648f)
            return "—";

        // ANG1 0x3238c4 truncates signed metres before giving the magnitude
        // to 0x321ca4. Both conversion factors and digit products are binary32.
        int metres = Math.Abs((int)signedMetres);
        float units = metres * (metric ? 0.001f : 0.0006213712f);
        string suffix = metric ? "km" : "mi";
        int whole = (int)units;
        if (whole < 10)
        {
            int hundredths = (int)(units * 100f) - whole * 100;
            return FormattableString.Invariant($"{whole}.{hundredths:D2}{suffix}");
        }
        if (whole < 100)
        {
            int tenths = (int)(units * 10f) - whole * 10;
            return FormattableString.Invariant($"{whole}.{tenths}{suffix}");
        }
        return FormattableString.Invariant($"{whole}{suffix}");
    }

    private void DrawAuthoredNavigation98(Func<Vector3, Vector2?> project)
    {
        if (_ui is null) return;
        foreach (var marker in _authoredNavigationSprites98)
        {
            if (project(marker.Position) is not { } screen) continue;
            float size = 32f * DriverDp;
            var tint = new Vector4(1f, 1f, 1f, marker.Alpha);
            DriverImage("hud_" + marker.Icon.ToString().ToLowerInvariant() + ".png",
                screen.X - size / 2f, screen.Y - size, size, size, tint);
            float scale = DriverDp * .7f;
            float textY = screen.Y + 3f * DriverDp;
            if (marker.Text.Length != 0)
            {
                _ui.AndroidText(screen.X - _ui.AndroidTextWidth(marker.Text, scale) / 2f, textY,
                    marker.Text, tint, scale);
                textY += 13f * DriverDp;
            }
            string distance = DriverNavigationDistanceText98(marker.Distance, _shellSettings.MetricUnits);
            _ui.AndroidText(screen.X - _ui.AndroidTextWidth(distance, scale) / 2f, textY,
                distance, tint, scale);
        }
    }
}
