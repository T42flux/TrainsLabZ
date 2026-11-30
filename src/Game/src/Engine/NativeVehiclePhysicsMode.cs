namespace TrainzLab.Engine;

/// <summary>0x89ab7c mode receiver and 0x89a338/0x89bf38/0x89cb78
/// constructor stores. Raw mode values are retained. Allocation contents,
/// destructor effects and actual physics execution are separate services.</summary>
public sealed class NativeVehiclePhysicsMode
{
    public sealed class Physics
    {
        public required uint Kind { get; init; }
        /// <summary>Payload starts at native +0xc. Pointer/vtable fields have
        /// logical identities; never use captured addresses as save IDs.</summary>
        public required uint[] Payload { get; init; }
        public object? Control { get; set; }
        public object? Owner { get; set; }
        public double Momentum { get=>GetDouble(1);set=>SetDouble(1,value); }
        public double Mass { get=>GetDouble(5);set=>SetDouble(5,value); }
        public double GetDouble(int index)=>BitConverter.UInt64BitsToDouble(Payload[index]|((ulong)Payload[index+1]<<32));
        public void SetDouble(int index,double value)
        { ulong bits=BitConverter.DoubleToUInt64Bits(value);Payload[index]=(uint)bits;Payload[index+1]=(uint)(bits>>32); }
    }
    public uint Mode { get; set; }
    public double Mass { get; set; }
    public object? Control { get; set; }
    public object? Owner { get; set; }
    public Physics? Current { get; set; }
    public float Throttle { get; set; }

    public static Physics Construct(uint kind,double momentum,uint[] allocatedPayload)
    {
        if(kind is not (1 or 2))throw new ArgumentOutOfRangeException(nameof(kind));
        if(allocatedPayload.Length!=(kind==1?27:21))throw new ArgumentException("Incorrect native physics allocation payload.");
        var p=new Physics{Kind=kind,Payload=(uint[])allocatedPayload.Clone()};
        p.Momentum=momentum;
        p.Payload[3]&=0xffffff00; // +0x18 byte; preserve padding
        p.Payload[4]=0; // +0x1c float
        p.SetDouble(5,100000d); // +0x20 constructor mass, before owner binding
        for(int index=7;index<=15;index+=2)p.SetDouble(index,0d); // +0x28..+0x48
        p.Payload[17]&=0xffffff00; // +0x50 byte, +0x54 is not initialized here
        if(kind==1){p.SetDouble(21,momentum);p.SetDouble(23,0d);p.SetDouble(25,0d);}
        else p.SetDouble(19,0d); // +0x58
        return p;
    }

    public bool Request(uint value,Func<uint,double,Physics> create,
        Action<Physics> destroy,Func<float?> managerHandle)
    {
        if(Mode==value)return false;
        Mode=value; // before allocation/destruction, including unknown raw modes
        if(value==0)
        {
            if(Current is { } old)destroy(old);
            Current=null;
        }
        else if(value is 1 or 2)
        {
            double momentum=Current?.Momentum??0d;
            var replacement=create(value,momentum);
            if(Current is { } old)destroy(old);
            Current=replacement;
            replacement.Control=Control;replacement.Owner=Owner;
        }
        if(Control is not null&&managerHandle() is { } handle)Throttle=handle;
        if(Current is { } physics)physics.Mass=Mass;
        return true;
    }
}

/// <summary>0x568764: apply the actual receiver to every ordered live member,
/// then publish manager +0xd8. Child transitions do not mutate membership.</summary>
public sealed class NativeManagerPhysicsMode
{
    public uint Mode { get; set; }
    public List<NativeVehiclePhysicsMode> Members { get; } = [];
    public Action<NativeVehiclePhysicsMode,uint>? ObserveReceiver { get; set; }
    public void Request(uint value,Func<NativeVehiclePhysicsMode,uint,double,NativeVehiclePhysicsMode.Physics> create,
        Action<NativeVehiclePhysicsMode.Physics> destroy,Func<NativeVehiclePhysicsMode,float?> managerHandle)
    {
        foreach(var member in Members)
        {
            ObserveReceiver?.Invoke(member,value);
            member.Request(value,(kind,p)=>create(member,kind,p),destroy,()=>managerHandle(member));
        }
        Mode=value;
    }
}
