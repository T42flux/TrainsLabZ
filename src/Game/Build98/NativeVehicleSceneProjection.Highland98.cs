using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

public sealed partial class NativeVehicleSceneProjection93
{
    internal static NativeVehicleSceneProjection93 BuildHighland98(SurveyorHighlandRoster98 roster,
        SceneAssets source, NativeAuthoredRouteBinding binding)
    {
        if (source.AuthoredRoute is not { } graph || graph.Sha256 != HighlandProfile4Placement98.TrackSha ||
            binding.Source.Sha256 != graph.Sha256 || source.MapId != HighlandProfile4Placement98.Map)
            throw new InvalidDataException("Highland train preview requires its actual current Highland track owner.");
        return new NativeVehicleSceneProjection93(roster, source, graph, binding.Route);
    }

    private NativeVehicleSceneProjection93(SurveyorHighlandRoster98 roster, SceneAssets source,
        AuthoredRouteData graph, NativeAuthoredTrackRoute track)
    {
        const string member = "session/profile.dat";
        SourceSha256 = HighlandProfile4Placement98.EntrySha;
        var rows = roster.Read();
        var models = roster.BindModels(source);
        var consists = new List<ConsistInfo>(rows.Count);
        var members = new List<NativeVehicleSceneMember93>();
        for (int ci = 0; ci < rows.Count; ci++)
        {
            var consist = rows[ci];
            var cars = new List<ConsistVehicleData>(consist.Members.Count);
            for (int vi = 0; vi < consist.Members.Count; vi++)
            {
                var row = consist.Members[vi];
                var model = models[ci][vi];
                if (!ReferenceEquals(model.Source, row.Source) || model.Template.PreparedResource98 != row.Source.Resource)
                    throw new InvalidDataException("Highland train preview lost an original actor or exact model revision.");
                var placed = HighlandProfile4Session98.DescribeCar98(model, graph, track, row.Coordinate);
                var objectBytes = row.Source.ObjectSource.ToArray();
                var body = new NativeDomainFrame93(objectBytes);
                var sourcePosition = SurveyorNativeCoordinate.Read(objectBytes, 16);
                NativeDomainBytes93.RequireFinite(sourcePosition);
                var native = new NativeVehicleSource93(member, consist.Source.ManagerId, vi, row.Source.Resource,
                    row.Source.Reversed, row.Source.Name, row.Source.ObjectOffset, body.Length, row.Source.MovementOffset,
                    sourcePosition, BitConverter.SingleToUInt32Bits(placed.WorldYawDeg * (MathF.PI / 180)), row.Layer,
                    row.Coordinate, false, row.Source.FrontConnected, row.Source.RearConnected, body.Sha256, body);
                cars.Add(placed);
                members.Add(new NativeVehicleSceneMember93(ci, vi, native, placed.AuthoredSeed!, model.Template)
                    { HighlandActor98 = row.Source.Actor });
                layerByVehicle.Add((ci, vi), row.Layer);
            }
            consists.Add(new() { Name = cars[0].Name, Position = cars[0].Position, WorldYawDeg = cars[0].WorldYawDeg, Vehicles = cars });
        }
        Consists = consists.AsReadOnly();
        Members = members.AsReadOnly();
        SourceFingerprint = NativeDomainBytes93.Hash(JsonSerializer.SerializeToUtf8Bytes(new
        {
            track = graph.Sha256,
            profile = HighlandProfile4Placement98.ProfileSha,
            members = Members.Select(row => new { row.HighlandActor98, row.Seed.ResolvedHandle, row.Seed.ResolvedDistanceBits, row.Seed.ResolvedForward })
        }));
    }
}
