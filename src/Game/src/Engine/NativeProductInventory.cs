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
                _quantity=value;QuantityChanged?.Invoke(this);
            }
        }
        /// <summary>Physical queue quantity notification. Original consumption
        /// refreshes once after a real change, not on capacity or no-op writes.</summary>
        public event Action<Queue>? QuantityChanged;
        public float MassPerUnit {get;init;}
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
            q.ProductKuid is null or {Length:>0 and <=256}&&float.IsFinite(q.MassPerUnit)&&q.MassPerUnit>=0&&q.Quantity<=q.Capacity)&&
            Queues.Select(q=>q.Name).Distinct(StringComparer.Ordinal).Count()==Queues.Count;
    }
    public sealed class QueueState
    {
        public string Name {get;set;}="";
        public string? ProductKuid {get;set;}
        public uint Capacity {get;set;}
        public uint Quantity {get;set;}
        public float MassPerUnit {get;set;}
    }
    public Snapshot Capture()=>new(){Queues=Queues.Select(q=>new QueueState{Name=q.Name,ProductKuid=q.ProductKuid,
        Capacity=q.Capacity,Quantity=q.Quantity,MassPerUnit=q.MassPerUnit}).ToList()};
    public static NativeProductInventory Restore(Snapshot state)
    {
        if(!state.Valid())throw new InvalidDataException("Invalid saved original product queues.");
        var result=new NativeProductInventory();foreach(var q in state.Queues)result.Queues.Add(new(){Name=q.Name,
            ProductKuid=q.ProductKuid,Capacity=q.Capacity,Quantity=q.Quantity,MassPerUnit=q.MassPerUnit});return result;
    }
}
