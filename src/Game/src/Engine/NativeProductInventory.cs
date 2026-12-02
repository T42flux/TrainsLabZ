namespace TrainzLab.Engine;

/// <summary>Per-car ordered original product queue state. Consumption dispatch
/// ports0x51f418: first matching local queue, otherwise the single physical rear
/// peer, positive request floored to at least one integral unit. An empty local
/// matching queue does not fall through to the tender.</summary>
public sealed class NativeProductInventory
{
    public sealed class Queue
    {
        public required string Name {get;init;}
        public string? ProductKuid {get;init;}
        public uint Capacity {get;init;}
        private uint _quantity;
        public uint Quantity
        {
            get=>_quantity;
            set
            {
                if(_quantity==value)return;
                if (MutableInstanceVariants is { } variants)
                {
                    if (value > Capacity) throw new InvalidDataException("Instance Product exceeds its authored attachment capacity.");
                    int next = checked((int)value);
                    if (next > variants.Count)
                    {
                        int added = next - variants.Count;
                        if (InstanceRandom98 is { HasOriginalCargoRandom98: true } random)
                            variants.AddRange(random.DrawCargoVariants98(InstanceVariantCount ?? 1, added));
                        else if (InstanceVariantCount.HasValue)
                            throw new InvalidDataException("Loading a multi-variant Product requires the session's original cargo random placement receiver.");
                        else
                            variants.AddRange(Enumerable.Repeat((byte)1, added));
                    }
                    else if (next < variants.Count)
                        variants.RemoveRange(next, variants.Count - next);
                }
                _quantity=value;QuantityChanged?.Invoke(this);
            }
        }
        /// <summary>Physical queue quantity notification. Original consumption
        /// refreshes once after a real change, not on capacity or no-op writes.</summary>
        public event Action<Queue>? QuantityChanged;
        public float MassPerUnit {get;init;}
        public IReadOnlyList<string>? AttachmentPoints {get;init;}
        internal List<byte>? MutableInstanceVariants {get;init;}
        internal IReadOnlyList<byte>? InstanceVariants => MutableInstanceVariants;
        internal byte? InstanceVariantCount { get; init; }
        internal NativeSessionRandom? InstanceRandom98 { get; set; }
    }
    public List<Queue> Queues {get;}=[];
    public double Mass()
    {
        double result=0;
        foreach(var q in Queues)result+=(double)((float)q.Quantity*q.MassPerUnit);
        return result;
    }
    private Queue? Find(string name)=>Queues.FirstOrDefault(q=>q.Name==name);
    public static float Consume(NativeProductInventory local,Func<NativeProductInventory?> rear,
        string queueName,float request,bool steamActive,bool hasManager)
    {
        if(!steamActive||!hasManager||float.IsNaN(request)||request<=0)return 0;
        uint count=request>1?(uint)Math.Min(int.MaxValue,(double)request):1;
        var queue=local.Find(queueName)??rear()?.Find(queueName);
        if(queue is null)return 0;
        uint take=Math.Min(count,queue.Quantity);queue.Quantity-=take;
        return (float)take;
    }
    public sealed class Snapshot
    {
        public int Version {get;set;}=1;
        public List<QueueState> Queues {get;set;}=[];
        public bool Valid()=>Version==1&&Queues is {Count:<=1024}&&Queues.All(q=>q is not null&&
            q.Name is {Length:>0 and <=1024}&&!q.Name.Contains('\0')&&
            q.ProductKuid is null or {Length:>0 and <=256}&&float.IsFinite(q.MassPerUnit)&&q.MassPerUnit>=0&&q.Quantity<=q.Capacity&&
            (q.AttachmentPoints is null || q.ProductKuid is not null && QueueState.ValidAttachmentPoints(q.AttachmentPoints,q.Capacity)) &&
            (q.InstanceVariantCount is null or >= 2) &&
            (q.InstanceVariants is null ? q.InstanceVariantCount is null :
                q.AttachmentPoints?.Length == q.Capacity && q.Capacity <= 256 &&
                q.InstanceVariants.Length == q.Quantity && q.InstanceVariants.All(variant =>
                    QueueState.ValidInstanceVariant98(variant, q.InstanceVariantCount ?? 1))))&&
            Queues.Select(q=>q.Name).Distinct(StringComparer.Ordinal).Count()==Queues.Count;
    }
    public sealed class QueueState
    {
        public string Name {get;set;}="";
        public string? ProductKuid {get;set;}
        public uint Capacity {get;set;}
        public uint Quantity {get;set;}
        public float MassPerUnit {get;set;}
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string[]? AttachmentPoints {get;set;}
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public byte[]? InstanceVariants {get;set;}
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public byte? InstanceVariantCount { get; set; }

        // Inventory.Add caps the range maximum at 254 and stores the inclusive draw plus one.
        internal static bool ValidInstanceVariant98(byte value, int meshCount) =>
            value > 0 && value <= Math.Min(meshCount, 254) + 1;

        internal static bool ValidAttachmentPoints(string[] points, uint capacity) =>
            points.Length > 0 && points.Length <= capacity &&
            points.All(name => name is { Length: > 0 and <= 1024 } && !name.Contains('\0')) &&
            points.Distinct(StringComparer.Ordinal).Count() == points.Length;
    }
    public Snapshot Capture()=>new(){Queues=Queues.Select(q=>new QueueState{Name=q.Name,ProductKuid=q.ProductKuid,
        Capacity=q.Capacity,Quantity=q.Quantity,MassPerUnit=q.MassPerUnit,
        AttachmentPoints=q.AttachmentPoints?.ToArray(),InstanceVariants=q.InstanceVariants?.ToArray(),
        InstanceVariantCount=q.InstanceVariantCount}).ToList()};
    public static NativeProductInventory Restore(Snapshot state)
    {
        if(!state.Valid())throw new InvalidDataException("Invalid saved original product queues.");
        var result=new NativeProductInventory();foreach(var q in state.Queues)result.Queues.Add(new(){Name=q.Name,
            ProductKuid=q.ProductKuid,Capacity=q.Capacity,Quantity=q.Quantity,MassPerUnit=q.MassPerUnit,
            AttachmentPoints=q.AttachmentPoints is null ? null : Array.AsReadOnly(q.AttachmentPoints.ToArray()),
            MutableInstanceVariants=q.InstanceVariants?.ToList(),InstanceVariantCount=q.InstanceVariantCount});return result;
    }
}
