using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    public NativeRemainingScenePlan93? NativeRemainingPlan93 {get;private set;}
    internal RouteOnlyPlaytestSave98? RoutePlaytest98 {get;set;}
#if TRAINZLAB_SURVEYOR_90S1
    internal TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorAuthoringDocument93? ClassicLocalAuthoring98 { get; set; }
#endif

    internal bool HasVerifiedRouteOnlyPopulation98 => NativeRemainingPlan93 is { } plan &&
        !plan.Source.Hashes.ContainsKey("session/profile.dat") && plan.Vehicles.Consists.Count == Consists.Count;

    public SceneAssets WithEditedDomains93(NativeRemainingScenePlan93 plan)
    {
        if(NativeRemainingPlan93 is not null)throw new InvalidOperationException("Current native domains already have a scene source owner.");
        var view=(SceneAssets)MemberwiseClone();view.NativeRemainingPlan93=plan;view._consists=plan.Vehicles.Consists.ToList();
        // A stock sidecar is NOT a current vehicle-input proof. World startup
        // must take CreateEditedDomains93 for this view, including an empty fleet.
        view._nativeVehicleInitialInputs=null;
        if (view.RouteQuickDrive115 is not null)
            view.RouteQuickDrive115 = NativeRouteQuickDriveIdentity115.Create(view);
        if (AuthoredObjects.Count > 0 || plan.Scenery.AddedProfileTriggers98.Count > 0)
        {
            var current = new List<AuthoredProfileObject>(AuthoredObjects.Count + plan.Scenery.AddedProfileTriggers98.Count);
            foreach (var source in AuthoredObjects)
            {
                var key = new NativeDomainKey93("session/profile.obs",(uint)source.RecordId);
                if (!plan.Source.Obs.OriginalActors.TryGetValue(key,out var original) ||
                    original.Tag is not (0x73674f62 or 0x74734f32))
                {
                    current.Add(source);
                    continue;
                }
                if (!plan.Scenery.Actors.TryGetValue(key,out var projected)) continue;
                var actor = projected.Actor;
                var edited = source;
                if (actor.Coordinate != original.Coordinate || actor.Position != original.Position || actor.YawBits != original.YawBits)
                    edited = edited with {Coordinate = projected.ResolvedCoordinate ?? actor.Coordinate ?? source.Coordinate,
                        SerializedPosition = projected.RenderPosition, Rotation = MathHelper.DegreesToRadians(projected.RenderYawDegrees)};
                if (actor.Name != original.Name) edited = edited with {Name = actor.Name};
                if (actor.HasPrimaryWindow && (actor.InnerBits != original.InnerBits || actor.OuterBits != original.OuterBits))
                    edited = edited with {LegacyRanges = [BitConverter.UInt32BitsToSingle(actor.InnerBits),
                        BitConverter.UInt32BitsToSingle(actor.OuterBits)]};
                current.Add(edited);
            }
            current.AddRange(plan.Scenery.AddedProfileTriggers98);
            view.AuthoredObjects=current.AsReadOnly();
        }
        return view;
    }
    public byte[] ReadEditedNativeDocument93(string file)
    {
        if(file.Contains('/')||file.Contains('\\')||file.Contains(':')||file is "" or "." or "..")throw new InvalidDataException("Native metadata reader requires a local declared document name.");
        var plan=NativeRemainingPlan93??throw new InvalidOperationException("This scene has no current edited native metadata owner.");
        if(!plan.Scenery.DocumentHashes.ContainsKey(file))throw new InvalidDataException("Current native metadata consumer requested an unprepared document: "+file);
        return plan.Scenery.Document(file);
    }
}
