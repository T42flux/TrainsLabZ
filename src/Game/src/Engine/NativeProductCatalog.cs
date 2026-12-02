using System.Text.Json;
namespace TrainzLab.Engine;

/// <summary>Original source queue templates; mutable inventories belong to
/// physical vehicle states, retained by membership changes and ordinary saves.</summary>
public sealed class NativeProductCatalog
{
    private readonly Dictionary<string,NativeProductInventory.Snapshot> templates=new(StringComparer.Ordinal);
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<VehiclePhysicsState, NativeProductInventory.Snapshot> profileOwners98 = new();
    private NativeSessionRandom? _instanceRandom98;
    private bool _restoringInstanceCargo98;

    internal void BindInstanceCargoRandom98(NativeSessionRandom random, bool restoring)
    {
        _instanceRandom98 = random;
        _restoringInstanceCargo98 = restoring;
    }

    internal void CompleteInstanceCargoRestore98() => _restoringInstanceCargo98 = false;

    internal Action? PrepareInstanceCargoRollback98(IReadOnlyList<TrainVehicle> cars)
    {
        if (_instanceRandom98 is not { } random) return null;
        var owners = cars.Where(car => templates.TryGetValue(car.Spec.Traincar, out var template) &&
            template.Queues.Any(queue => queue.InstanceVariants is not null))
            .Select(car => car.Dynamics ?? throw new InvalidDataException("An instance Product has no physical inventory owner."))
            .Select(state => (State: state, Previous: state.Products)).ToArray();
        if (owners.Length == 0) return null;
        var previousRandom = random.CaptureOriginal();
        return () =>
        {
            foreach (var (state, previous) in owners) state.Products = previous;
            if (previousRandom is not null) random.RestoreOriginal(previousRandom);
        };
    }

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
        bool fresh = state.Products is null;
        var inventory = Bind(state,traincar,template);
        if (_instanceRandom98 is not { } random) return inventory;
        try
        {
            if (fresh && !_restoringInstanceCargo98 && random.HasOriginalCargoRandom98)
            {
                // Saved multi-variant frames arrive with their chosen coverage. A fresh
                // single-mesh native queue consumes one shared draw for each authored unit.
                foreach (var queue in inventory.Queues)
                {
                    if (queue.MutableInstanceVariants is not { Count: > 0 } choices || queue.InstanceVariantCount is not null)
                        continue;
                    var generated = random.DrawCargoVariants98(1, choices.Count);
                    for (int slot = 0; slot < generated.Length; slot++) choices[slot] = generated[slot];
                }
            }
        }
        catch
        {
            if (fresh) state.Products = null;
            throw;
        }
        foreach (var queue in inventory.Queues)
            if (queue.InstanceVariants is not null)
                queue.InstanceRandom98 = random;
        return inventory;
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
