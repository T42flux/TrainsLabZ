using System.Text.Json;

namespace TrainzLab.Engine;

internal static class NavigationRules98
{
    internal const string DisplayAsset = "401543:1161:0";
    internal const string CheckAsset = "401543:1165:0";
    internal const string ClearAsset = "401543:1164:0";
    internal const string VisibilityAsset = "401543:1163:0";
    internal const string DisplayClass = "NavDisplay";
    internal const string CheckClass = "NavSetCheck";
    internal const string ClearClass = "NavSetClear";
    internal const string VisibilityClass = "NavSetHide";
    internal const string RuleState = "scenariobehavior.stateflags";

    internal static bool Owns(string type) => type is DisplayClass or CheckClass or ClearClass or VisibilityClass;
    internal static bool OwnsAsset(string asset) => asset is DisplayAsset or CheckAsset or ClearAsset or VisibilityAsset;

    internal static JsonElement Fresh(string asset) => JsonSerializer.Deserialize<JsonElement>(asset switch
    {
        // The four compiled writers omit the inherited state-flag tag. The
        // authored graph tracks paused/completed independently of their Soup.
        DisplayAsset => """{"id":"","train":"","mode":[0],"next-token":[1],"points":{"0":{"tmark":"","icon":[0],"text":"-text-0"}}}""",
        CheckAsset => """{"set":"","check":[1]}""",
        ClearAsset => """{"set":""}""",
        VisibilityAsset => """{"set":"","state":[0]}""",
        _ => throw new ArgumentOutOfRangeException(nameof(asset))
    });

    internal static NavigationDisplay98 ReadDisplay(JsonElement values)
    {
        var points = new List<NavigationPoint98>();
        foreach (JsonProperty field in values.GetProperty("points").EnumerateObject())
        {
            if (field.Name != points.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
                throw new InvalidDataException("Navigation point order differs from the source list.");
            var point = field.Value;
            string trackmark = CompiledSessionProperties83.Text(point, "tmark");
            string text = CompiledSessionProperties83.Text(point, "text");
            int icon = ReadInt(point, "icon");
            if ((uint)icon >= 9) throw new InvalidDataException("Invalid navigation point icon.");
            points.Add(new NavigationPoint98(trackmark, icon, text));
        }

        int mode = ReadInt(values, "mode");
        if ((uint)mode >= 3) throw new InvalidDataException("Invalid navigation point set mode.");
        return new(CompiledSessionProperties83.Text(values, "id"), CompiledSessionProperties83.Text(values, "train"),
            mode, ReadInt(values, "next-token"), points.ToArray());
    }

    internal static JsonElement WriteDisplay(NavigationDisplay98 source)
    {
        var points = new Dictionary<string, object>(StringComparer.Ordinal);
        for (int index = 0; index < source.Points.Length; index++)
        {
            var point = source.Points[index];
            points.Add(index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                new { tmark = point.Trackmark, icon = new[] { point.Icon }, text = point.TextToken });
        }
        return JsonSerializer.SerializeToElement(new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = source.Id, ["train"] = source.Train, ["mode"] = new[] { source.Mode },
            ["next-token"] = new[] { source.NextToken }, ["points"] = points
        });
    }

    internal static int ReadInt(JsonElement data, string key) =>
        checked((int)CompiledSessionProperties83.Number(data, key));
}

internal sealed record NavigationDisplay98(string Id, string Train, int Mode, int NextToken, NavigationPoint98[] Points);
internal sealed record NavigationPoint98(string Trackmark, int Icon, string TextToken);

internal sealed record NavigationBoundPoint98(string RouteId, string Trackmark, SessionNavigationIcon93 Icon,
    string Text, bool Visited = false);

internal sealed record NavigationSet98(string Id, string Train, int Mode, NavigationBoundPoint98[] Points,
    bool Visible = true)
{
    internal bool Complete => Points.All(point => point.Visited);

    internal IEnumerable<NavigationBoundPoint98> PlacementPoints13()
        => Mode == 2 ? Points : Points.Where(point => !point.Visited);

    internal NavigationSet98 Visit(string routeId)
    {
        if (!Visible || !Points.Any(point => !point.Visited && point.RouteId == routeId)) return this;
        var changed = (NavigationBoundPoint98[])Points.Clone();
        for (int slot = 0; slot < changed.Length; slot++)
        {
            if (changed[slot].Visited || changed[slot].RouteId != routeId) continue;
            changed[slot] = changed[slot] with { Visited = true };
            if (Mode == 1)
                for (int earlier = 0; earlier < slot; earlier++)
                    changed[earlier] = changed[earlier] with { Visited = true };
        }
        return this with { Points = changed };
    }

    internal IEnumerable<(NavigationBoundPoint98 Point, float Alpha)> Presentation(
        Func<NavigationBoundPoint98, float> distance, float nextPointDistance)
    {
        if (!Visible) yield break;
        if (Mode == 2)
        {
            foreach (var point in Points) yield return (point, 1f);
            yield break;
        }

        var first = Points.FirstOrDefault(point => !point.Visited);
        if (first is null) yield break;
        if (Mode == 1)
        {
            var closest = first;
            float best = distance(first);
            foreach (var point in Points)
            {
                if (point.Visited) continue;
                float forward = distance(point);
                if (forward > 0 && (forward < best || best < 0)) { closest = point; best = forward; }
            }
            yield return (closest, 1f);
            yield break;
        }

        yield return (first, 1f);
        float measured = MathF.Abs(distance(first));
        if (!float.IsFinite(measured) || measured >= nextPointDistance) yield break;
        int metres = (int)measured;
        var next = Points.SkipWhile(point => !ReferenceEquals(point, first)).Skip(1).FirstOrDefault(point => !point.Visited);
        if (next is not null) yield return (next, (metres / nextPointDistance) * -0.75f + 0.75f);
    }
}
