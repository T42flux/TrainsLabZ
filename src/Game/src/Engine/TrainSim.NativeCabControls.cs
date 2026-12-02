using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private CabControlSources? cabControlSource;
    private VehicleRenderAttachments? cabControlAttachments;
    private CabControlSources.Interior? garrattCabSource98;
    private readonly Dictionary<string, (CabControlSources.Interior Source, string Digest)> classicPreparedCabs98 =
        new(StringComparer.Ordinal);
    private readonly Dictionary<TrainVehicle,CabControlRuntime> cabControlOwners=new(ReferenceEqualityComparer.Instance);
    public IReadOnlyCollection<CabControlRuntime> NativeCabControls=>cabControlOwners.Values;
    private void AdvanceNativeCabVisuals(float dt)
    {
        foreach(var owner in cabControlOwners.Values)
        {
            AdvanceGarrattFireman98(owner, dt);
            foreach(var control in owner.Controls.Values)
                control.FireVisual?.Advance(dt,control.FireLife,control.SteamPistonCycle);
        }
    }

    internal void BindNativeCabControls(SceneAssets assets)
    {
        string catalog=Path.Combine(assets.AssetsDir,"catalog");
        cabControlSource=CabControlSources.Load(catalog);
        cabControlAttachments = assets.Cabs?.RenderAttachments ??
            VehicleRenderAttachments.Load(Path.Combine(catalog, "vehicle_render_attachments.json"));
        garrattCabSource98=assets.PreparedVehicles98.Select(vehicle => vehicle.GarrattCabSource98).OfType<CabControlSources.Interior>().SingleOrDefault();
        classicPreparedCabs98.Clear();
        foreach (var vehicle in assets.PreparedVehicles98)
            if ((vehicle.ClassicSteamCab98 ?? vehicle.ClassicElectricCab98) is { } cab)
                classicPreparedCabs98.Add(vehicle.Template.Kuid, cab);
    }
    public CabControlRuntime? CabControlsFor(TrainVehicle car)
    {
        if(cabControlOwners.TryGetValue(car,out var owner))return owner;
        if(cabControlSource is null||cabControlAttachments is null)
            throw new InvalidOperationException("Original cab source owners are not bound.");
        if(!Trains.Any(t=>t.Vehicles.Contains(car))&&!ActiveCloneManagers.Any(c=>c.Members.Contains(car)))
            throw new InvalidDataException("Cab receiver is not a current physical vehicle.");
        if (car.Spec.PreparedSteam98 is not null && garrattCabSource98 is { } garratt)
        {
            owner = new(car, garratt, PreparedGarrattCab98.CabSha256);
            cabControlOwners.Add(car, owner);
            return owner;
        }
        if (classicPreparedCabs98.TryGetValue(car.Spec.Traincar, out var local))
        {
            owner = new(car, local.Source, local.Digest);
            cabControlOwners.Add(car, owner);
            return owner;
        }
        string? interior=cabControlAttachments.InteriorFor(car.Spec.Traincar);
        if(interior is null)return null;
        if(!cabControlSource.Interiors.TryGetValue(interior,out var source))
            throw new InvalidDataException("Original interior has no source control metadata: "+interior);
        owner=new(car,source,cabControlSource.Sha256);cabControlOwners.Add(car,owner);return owner;
    }
    internal static void ValidateNativeCabControls(IReadOnlyList<CabControlRuntime.Snapshot>? saved,
        TrainSim world,SceneAssets assets)
    {
        if(saved is null||saved.Count==0)return;
        string catalog=Path.Combine(assets.AssetsDir,"catalog");
        var source=CabControlSources.Load(catalog);
        var attachments = assets.Cabs?.RenderAttachments ??
            VehicleRenderAttachments.Load(Path.Combine(catalog, "vehicle_render_attachments.json"));
        var cars=world.Trains.SelectMany(t=>t.Vehicles).Concat(world.ActiveCloneManagers.SelectMany(c=>c.Members))
            .Distinct().ToDictionary(c=>c.SourceKey,StringComparer.Ordinal);
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in saved)
        {
            if(!ids.Add(row.Vehicle)||!cars.TryGetValue(row.Vehicle,out var car))
                throw new InvalidDataException("Saved cab has no unique candidate vehicle.");
            if (car.Spec.PreparedSteam98 is not null && assets.PreparedVehicles98
                .SingleOrDefault(vehicle => vehicle.Template.Kuid == car.Spec.Traincar)?.GarrattCabSource98 is { } garratt)
            {
                new CabControlRuntime(car, garratt, PreparedGarrattCab98.CabSha256).Validate(row);
                continue;
            }
            var prepared = assets.PreparedVehicles98.SingleOrDefault(vehicle => vehicle.Template.Kuid == car.Spec.Traincar);
            if ((prepared?.ClassicSteamCab98 ?? prepared?.ClassicElectricCab98) is { } local)
            {
                new CabControlRuntime(car, local.Source, local.Digest).Validate(row);
                continue;
            }
            string? kuid=attachments.InteriorFor(car.Spec.Traincar);
            if(kuid is null||!source.Interiors.TryGetValue(kuid,out var interior))
                throw new InvalidDataException("Saved cab has no original source interior.");
            new CabControlRuntime(car,interior,source.Sha256).Validate(row);
            foreach(var control in row.Controls)
                if(control.FireVisual?.CoalUv is {} uv)
                {
                    var coalParts=interior.PartControls.Where(p=>p.Value=="coal").Select(p=>p.Key).ToArray();
                    if(coalParts.Length!=1||assets.Meshes[coalParts[0]].VertexCount*2!=uv.Length)
                        throw new InvalidDataException("Saved coal UV channel differs from its original source mesh.");
                }
        }
    }
    internal void RestoreNativeCabControls(IReadOnlyList<CabControlRuntime.Snapshot>? saved)
    {
        if(saved is null)return;
        var staged=new List<(CabControlRuntime Owner,CabControlRuntime.Snapshot Saved)>();
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in saved)
        {
            if(!ids.Add(row.Vehicle))throw new InvalidDataException("Saved cab repeats a vehicle owner.");
            var cars=Trains.SelectMany(t=>t.Vehicles).Concat(ActiveCloneManagers.SelectMany(c=>c.Members))
                .Distinct().Where(c=>c.SourceKey==row.Vehicle).ToArray();
            if(cars.Length!=1)throw new InvalidDataException("Saved cab has no unique current vehicle.");
            var owner=CabControlsFor(cars[0])??throw new InvalidDataException("Saved cab vehicle declares no interior.");
            owner.Validate(row);staged.Add((owner,row));
        }
        foreach(var (owner,row) in staged)owner.Restore(row);
    }
}
