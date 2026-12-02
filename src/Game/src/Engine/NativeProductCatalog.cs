using System.Text.Json;
namespace TrainzLab.Engine;

/// <summary>Original source queue templates; mutable inventories belong to
/// physical vehicle states, retained by membership changes and ordinary saves.</summary>
public sealed class NativeProductCatalog
{
    private readonly Dictionary<string,NativeProductInventory.Snapshot> templates=new(StringComparer.Ordinal);
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<VehiclePhysicsState, NativeProductInventory.Snapshot> profileOwners98 = new();

    internal void AdoptProfileCargo98(VehiclePhysicsState owner, VehiclePhysicsSpec spec, NativeProductInventory.Snapshot source)
    {
        _ = Bind(owner, spec.Traincar, source);
        profileOwners98.Add(owner, source);
    }
    public NativeProductCatalog(string assetsDir)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assetsDir,"physics","product-queues-v1.json")));
        var root=doc.RootElement;if(root.GetProperty("schema").GetString()!="trainzlab-original-product-queues/1")
            throw new InvalidDataException("Unknown source product catalogue.");
        foreach(var car in root.GetProperty("vehicles").EnumerateArray())
        {
            var state=new NativeProductInventory.Snapshot();
            foreach(var q in car.GetProperty("queues").EnumerateArray())state.Queues.Add(new(){Name=q.GetProperty("name").GetString()!,
                ProductKuid=q.GetProperty("productKuid").GetString(),Capacity=q.GetProperty("capacity").GetUInt32(),
                Quantity=q.GetProperty("quantity").GetUInt32(),MassPerUnit=q.GetProperty("massPerUnit").GetSingle()});
            if(!state.Valid())throw new InvalidDataException("Invalid source product queue template.");
            templates.Add(car.GetProperty("kuid").GetString()!,state);
        }
    }
    internal void BindQueueFreeWagons98(IEnumerable<TrainzLab.Assets.PreparedLocalVehicle98> vehicles)
    {
        foreach (var vehicle in vehicles)
            if (vehicle.Template.Spec.PreparedSteam98 is null)
                templates.Add(vehicle.Template.Kuid, vehicle.PreparedProducts98 ?? new NativeProductInventory.Snapshot());
    }

    internal IEnumerable<(string Name,uint Capacity,string? ProductKuid)> QueueDefinitions98(string traincar)
        => templates.TryGetValue(traincar,out var template)
            ? template.Queues.Select(queue=>(queue.Name,queue.Capacity,queue.ProductKuid))
            : [];

    public NativeProductInventory Bind(VehiclePhysicsState state,string traincar)
    {
        if(!templates.TryGetValue(traincar,out var template))throw new InvalidDataException("No source product template for "+traincar);
        return Bind(state,traincar,template);
    }

    internal NativeProductInventory Bind(VehiclePhysicsState state, VehiclePhysicsSpec spec) =>
        profileOwners98.TryGetValue(state, out var source) ? Bind(state, spec.Traincar, source) :
        spec.PreparedSteam98 is { } steam
            ? Bind(state, spec.Traincar, steam.ProductTemplate(spec))
            : Bind(state, spec.Traincar);

    private static NativeProductInventory Bind(VehiclePhysicsState state, string traincar,
        NativeProductInventory.Snapshot template)
    {
        if(state.Products is null)state.Products=NativeProductInventory.Restore(template);
        else
        {
            var saved=state.Products.Capture();
            if(saved.Queues.Count!=template.Queues.Count||saved.Queues.Where((q,i)=>{
                var t=template.Queues[i];return q.Name!=t.Name||q.ProductKuid!=t.ProductKuid||q.Capacity!=t.Capacity||q.MassPerUnit!=t.MassPerUnit||
                    (q.InstanceVariants is null) != (t.InstanceVariants is null) || q.InstanceVariantCount != t.InstanceVariantCount ||
                    (q.AttachmentPoints is null ? t.AttachmentPoints is not null :
                        t.AttachmentPoints is null || !q.AttachmentPoints.SequenceEqual(t.AttachmentPoints,StringComparer.Ordinal));
            }).Any())throw new InvalidDataException("Saved product queue identities differ from source "+traincar);
        }
        return state.Products;
    }
}
