using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class NativeVehicleAnimationModel
{
    private sealed class CargoQueueBinding(string name,MeshSlot slot)
    {
        internal readonly string Name=name;
        internal readonly MeshSlot Slot=slot;
        internal NativeProductInventory.Queue? Queue;
        internal Action<NativeProductInventory.Queue>? Listener;
        internal bool Initialized;
    }
    private readonly List<CargoQueueBinding> _cargoQueues=[];
    private NativeProductInventory? _products;
    private readonly Dictionary<int,IReadOnlyList<Matrix4>> _cargoInstancePoses = [];
    private readonly List<(NativeProductInventory.Queue Queue, Action<NativeProductInventory.Queue> Refresh)> _instanceCargoListeners = [];

    private void BindCargoInstances(NativeProductInventory? products)
    {
        foreach (var (queue, refresh) in _instanceCargoListeners) queue.QuantityChanged -= refresh;
        _instanceCargoListeners.Clear();
        foreach (var source in Definition.InstanceCargo)
        {
            foreach (int ordinal in source.VariantParts.SelectMany(parts => parts)) _cargoInstancePoses[ordinal] = Array.Empty<Matrix4>();
            if (products is null) continue;
            var queue = products.Queues.SingleOrDefault(row => row.Name == source.Queue);
            if (queue?.InstanceVariants is null || queue.AttachmentPoints is null ||
                !queue.AttachmentPoints.SequenceEqual(source.AttachmentPoints) ||
                (queue.InstanceVariantCount ?? 1) != source.VariantParts.Count)
                throw new InvalidDataException("The physical ProductQueue differs from its authored instance attachments or mesh-table count.");
            var lastSelected = new byte[source.Transforms.Count];
            void Update(NativeProductInventory.Queue changed)
            {
                var choices = changed.InstanceVariants!;
                var placements = new List<Matrix4>?[source.VariantParts.Count];
                for (int slot = 0; slot < choices.Count; ++slot)
                {
                    byte choice = choices[slot];
                    if (choice <= source.VariantParts.Count)
                        lastSelected[slot] = choice;
                    // The native selector does no switch at the inclusive upper endpoint.
                    // A reused live slot retains its previous root selection. A root
                    // mask for a newly constructed out-of-range slot is unverified.
                    if (lastSelected[slot] is > 0 and var selected)
                        (placements[selected - 1] ??= []).Add(source.Transforms[slot]);
                }
                for (int variant = 0; variant < placements.Length; ++variant)
                {
                    IReadOnlyList<Matrix4> poses = placements[variant]?.AsReadOnly() ?? (IReadOnlyList<Matrix4>)Array.Empty<Matrix4>();
                    foreach (int ordinal in source.VariantParts[variant]) _cargoInstancePoses[ordinal] = poses;
                }
            }
            queue.QuantityChanged += Update;
            _instanceCargoListeners.Add((queue, Update));
            Update(queue);
        }
    }
    private void ConfigureCargoQueues()
    {
        foreach(var slot in _meshSlots.Values)
            foreach(string queue in slot.Definition.Queues)
            {
                if(_cargoQueues.Any(q=>q.Name==queue))
                    throw new InvalidDataException("Original animated queue has multiple slot owners: "+queue);
                _cargoQueues.Add(new(queue,slot));
            }
    }
    /// <summary>Bind real physical inventories, never a per-render quantity
    /// copy. Neither restoration nor rebinding itself emits a mutation.</summary>
    public void BindProducts(NativeProductInventory? products)
    {
        if(ReferenceEquals(_products,products))return;
        foreach(var row in _cargoQueues)
        {
            if(row.Queue is {} old&&row.Listener is {} listener)old.QuantityChanged-=listener;
            row.Queue=null;row.Listener=null;
        }
        _products=products;
        BindCargoInstances(products);
        if(products is null)return;
        foreach(var row in _cargoQueues)
        {
            row.Queue=products.Queues.SingleOrDefault(q=>q.Name==row.Name)
                ??throw new InvalidDataException("Original animated physical queue is absent: "+Definition.Kuid+"/"+row.Name);
            row.Listener=_=>{if(row.Initialized)RefreshCargoQueue(row);};
            row.Queue.QuantityChanged+=row.Listener;
        }
        if(Ready)AdmitCargoQueues();
    }
    private void RefreshCargoQueue(CargoQueueBinding row)
    {
        if(row.Queue is not {} queue||row.Slot.Holder.SpecificationFrameCount==0)return;
        //30EC6C, after307F50's source queue admission. This height consumer
        // does not implement the distinct item-mesh or product-texture paths.
        row.Slot.Holder.SetFrame(NativeProductMeshAnimation.Target(queue.Quantity,queue.Capacity,
            row.Slot.Holder.SpecificationFrameCount),NativeProductMeshAnimation.TransitionSeconds);
    }
    internal NativeProductInventory.Queue? HighlandFreightLoadQueue98(int partOrdinal)
    {
        if (!Ready || Definition.Kuid is not ("-25:30" or "-25:64" or "44179:60006")) return null;
        foreach (var row in _cargoQueues)
            if (row.Name == "load0" && row.Slot.Definition.Name == "load" &&
                row.Slot.Definition.Parts.Contains(partOrdinal))
                return row.Queue;
        return null;
    }

    private void AdmitCargoQueues()
    {
        if(_products is null)return;
        //4DE864: model-base admission precedes per-queue307F50 then virtual10
        // refresh. Iterate physical queue order, not mesh-table order.
        foreach(var queue in _products.Queues)
            foreach(var row in _cargoQueues)
                if(ReferenceEquals(row.Queue,queue)&&!row.Initialized)
                {row.Initialized=true;RefreshCargoQueue(row);}
    }
    public sealed class CargoQueueSnapshot
    {
        public string Name {get;set;}="";
        public string Slot {get;set;}="";
        /// <summary>Logical source queue admission, not saved GPU readiness.</summary>
        public bool Initialized {get;set;}
    }
    private List<CargoQueueSnapshot> CaptureCargoQueues()=>_cargoQueues.Select(q=>new CargoQueueSnapshot
        {Name=q.Name,Slot=q.Slot.Definition.Name,Initialized=q.Initialized}).ToList();
    private void ValidateCargoQueues(Snapshot saved)
    {
        if(saved.CargoQueues is null)return; // additive legacy continuation
        if(saved.CargoQueues.Count!=_cargoQueues.Count||saved.CargoQueues.Any(q=>q is null)||
            saved.CargoQueues.Select(q=>q.Name).Distinct(StringComparer.Ordinal).Count()!=saved.CargoQueues.Count||
            saved.CargoQueues.Any(q=>!_cargoQueues.Any(r=>r.Name==q.Name&&r.Slot.Definition.Name==q.Slot)))
            throw new InvalidDataException("Saved animated cargo queue differs from its original slot.");
    }
    private void RestoreCargoQueues(Snapshot saved)
    {
        if(saved.CargoQueues is null)return;
        foreach(var row in saved.CargoQueues)
            _cargoQueues.Single(q=>q.Name==row.Name).Initialized=row.Initialized;
        // Actual PC continuation retains the saved logical queue and timed
        // holder. Reacquiring GPU resources must not restart its one-second
        // transition. Ordinary source acquisition is the fresh path above.
    }
}
