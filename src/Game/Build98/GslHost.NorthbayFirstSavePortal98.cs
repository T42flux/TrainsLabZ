using System.Security.Cryptography;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal static class NorthbayFirstSavePortal98
{
    internal const uint Actor = 491;
    internal const int RouteOffset = 27152;
    internal const string Asset = "30501:22006:0";
    private const string BodySha = "cdd09008661c809940dd386f6dcf20c89f906e462978c043b772d0396cefef95";
    private const string RouteBodySha = "5b89faa7b8050234e21d62132b5e475a203c031724ad179d0cdc71c30d280866";

    internal static void RequireIdleState(NorthbayFirstSaveActor98 saved)
    {
        var body = saved.State.Span;
        if (saved.Id != Actor || saved.Tag != "DNIm" || saved.RouteWireKuid != Asset || saved.RouteBodySha256 != RouteBodySha ||
            body.Length != 1157 || Convert.ToHexString(SHA256.HashData(body)).ToLowerInvariant() != BodySha)
            throw new InvalidDataException("The captured Northbay Portal Basic state or route actor differs.");
        var properties = new SurveyorNativeConfig(body.Slice(10, 1135).ToArray());
        var source = PartitionedFirstSaveWire98.Nested(properties, "portalinfo/");
        var consists = PartitionedFirstSaveWire98.Nested(source, "portalinfo/consist-list/");
        var filter = PartitionedFirstSaveWire98.Nested(source, "portalinfo/consumption-filter/");
        var production = PartitionedFirstSaveWire98.Nested(properties, "portaltunnel.production_queue");
        if (PartitionedFirstSaveWire98.Integer(properties, "portaltunnel.state") != 0 ||
            PartitionedFirstSaveWire98.Real(properties, "portaltunnel.production_timer") != -1 ||
            PartitionedFirstSaveWire98.Integer(production, "count") != 0 ||
            PartitionedFirstSaveWire98.Integer(source, "portaltunnelinfo.produce") != 0 ||
            PartitionedFirstSaveWire98.Integer(source, "portaltunnelinfo.consume") != 1 ||
            PartitionedFirstSaveWire98.Integer(source, "portaltunnelinfo.regurgitate") != 0 ||
            PartitionedFirstSaveWire98.Integer(source, "portaltunnelinfo.producetime") != 15 ||
            PartitionedFirstSaveWire98.Integer(source, "portaltunnelinfo.regurgitatetime") != 5 ||
            PartitionedFirstSaveWire98.Integer(consists, "consistlisthelper.consistcount") != 0 ||
            PartitionedFirstSaveWire98.Integer(filter, "portalinfo/consumption-filter/filtertrains") != 0)
            throw new InvalidDataException("The captured Northbay Portal requires a different runtime continuation.");
    }
}

public sealed partial class GslHost
{
    private static void PrepareNorthbayFirstSavePortal98(NorthbayFirstSaveState98 source, TrainSim world)
    {
        if (!source.Actors.TryGetValue(NorthbayFirstSavePortal98.Actor, out var saved))
            throw new InvalidDataException("The Northbay first save has no captured Portal Basic actor.");
        NorthbayFirstSavePortal98.RequireIdleState(saved);
        if (world.PortalSource83 is not { } catalogue || catalogue.SourceSha256 != NativeIndustrySource83.NorthbayIndustrySha98 ||
            catalogue.Industries.Count != 1 || catalogue.Industries[0] is not { RecordId: 491, RecordOffset: 27152,
                Kuid: "30501:22006", ClassName: "PortalTunnel" })
            throw new InvalidDataException("The Northbay first save needs its exact placed Portal Basic runtime owner.");
        var portal = catalogue.Industries[0];
        // Use the existing source initializer for this exact saved idle state.
        // A nonempty authored recipe or filter needs its own saved-state receiver.
        _ = PortalConstructorDefaults922(portal);
    }

    private void BindNorthbayFirstSavePortal98()
    {
        int offset = NorthbayFirstSavePortal98.RouteOffset;
        var actors = EnsureDirectPortalActors83();
        var state = directPortals83[offset].Capture();
        if (state.Actor != actors[offset] || state is not { State: 0, Phase: 0, Speed: 0, ProductionInterval: 0,
                ProductionDue: null, Consumed: 0, NullProduction: 0, DriverRecipe: null, LegacyFilterMissing: false } ||
            state.Remaining.Length != 0 || state.Controlled.Length != 0 || state.Controls.Length != 0 || directPortalPostedObserved83 != 0)
            throw new InvalidDataException("The Northbay first-save Portal receiver needs its unstarted idle actor.");
    }
}
