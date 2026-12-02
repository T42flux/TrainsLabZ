using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class NativeRouteIdentityFloor922
{
    /// <summary>A genuinely new route-only launch has no serialized profile
    /// predecessor. Reserve the complete reviewed source record domains plus
    /// the real five-rule constructor instead of inventing session bytes/IDs.</summary>
    private sealed record Prepared(uint Floor);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, Prepared> Floors = new();

    internal static uint FromSource(SceneAssets assets) => PreparedGeometry97f11.IsImmutableDriver(assets)
        ? Floors.GetValue(assets, source => new Prepared(Compute(source))).Floor : Compute(assets);

    private static uint Compute(SceneAssets assets)
    {
        var route=assets.RouteQuickDrive115??throw new InvalidDataException("Source identity floor requires a genuine route-only domain.");route.Validate(assets);
        if(assets.AuthoredSession is not null||assets.NativeVehicleInitialInputs is not null||
            assets.Consists.Count!=0&&!assets.HasVerifiedRouteOnlyPopulation98)
            throw new InvalidDataException("A source route-only floor cannot replace an authored session ceiling.");
        string map=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        var names=NativeMapNameSource.Load(map);using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(map,"source_scenery.json")));
        var records = doc.RootElement.GetProperty("records");
        int count = records.GetArrayLength();
        bool verifiedEmpty = count == 0 && assets.ClassicFreeDrive98 is not null &&
            names.SourceHashes.ContainsKey("external-map-names.json");
        if (count != names.Records.Count || (count == 0 && !verifiedEmpty))
            throw new InvalidDataException("Route identity floor has incomplete/foreign source records.");
        var seen = new HashSet<uint>(count);
        uint floor = 5;
        foreach (var record in records.EnumerateArray())
        {
            uint id = record.GetProperty("recordId").GetUInt32();
            if (id == uint.MaxValue || !names.Records.ContainsKey(id) || !seen.Add(id))
                throw new InvalidDataException("Route identity floor has incomplete/foreign source records.");
            floor = Math.Max(floor, id);
        }
        var source = assets.AuthoredRoute ?? throw new InvalidDataException("Route identity floor has no original topology.");
        foreach (uint id in source.Knots.Keys.Concat(source.SerializedLinks98.Keys)) floor = Math.Max(floor, id);
        if (assets.HasVerifiedRouteOnlyPopulation98 && assets.NativeRemainingPlan93 is { } edited)
        {
            foreach (uint id in edited.Source.Obs.Actors.Keys.Select(key => key.Id)
                         .Concat(edited.Source.Vehicles.Trains.Select(train => train.Key.Id)))
                floor = Math.Max(floor, id);
        }
        if(floor>=uint.MaxValue-1)throw new InvalidDataException("Source identity domain has no allocation headroom.");
        return floor;
    }
}
