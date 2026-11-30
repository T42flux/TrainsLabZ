namespace TrainzLab.Engine;

/// <summary>Original 0x571274 recurring consist-position follow-up, with
/// 0x13f294 admission, 0x13f7ec scalar position and 0x13fc08 peer traversal.
/// Numeric IDs here belong to the owning graph; native replay addresses are
/// diagnostic fixtures, not a production save/content identity scheme.</summary>
public sealed class NativeConsistFollowup
{
    public sealed record Vehicle(uint Id, uint Manager, bool HasControls,
        byte Reversed, uint Front, uint Rear, float FrontExtent, float RearExtent);

    /// <summary>The native 52-byte position record, including its untouched
    /// cache fields and byte padding. Preserving these fields is necessary for
    /// native copying; this is not a normal-game serialization contract.</summary>
    public sealed class Position
    {
        public uint[] Words { get; } = new uint[13];
        public uint VehicleId { get => Words[0]; set => Words[0]=value; }
        public float Offset { get => F(Words[1]); set => Words[1]=W(value); }
        public float Extent { get => F(Words[2]); set => Words[2]=W(value); }
        public byte Orientation
        {
            get => (byte)Words[3];
            set => Words[3]=(Words[3]&0xffffff00u)|value;
        }
        public void Restore(IReadOnlyList<uint> words)
        {
            if(words.Count!=13)throw new InvalidDataException("Invalid native consist position width");
            for(int i=0;i<13;i++)Words[i]=words[i];
        }
        public void CopyFrom(Position source)
        {
            // 0x57144c copies the two byte fields with strb, leaving the
            // destination padding untouched. It is not a 52-byte memcpy.
            for(int i=0;i<13;i++)
                Words[i]=i is 3 or 8?(Words[i]&0xffffff00u)|(source.Words[i]&0xffu):source.Words[i];
        }
    }
    readonly IReadOnlyDictionary<uint,Vehicle> vehicles;
    readonly IReadOnlyDictionary<uint,IReadOnlyList<uint>> memberships;
    /// <summary>The decoded 0x13f878 vehicle records keyed by identity.</summary>
    public IReadOnlyDictionary<uint,Vehicle> VehicleRecords => vehicles;
    /// <summary>The decoded 0x13f628 membership prefixes keyed by manager identity.</summary>
    public IReadOnlyDictionary<uint,IReadOnlyList<uint>> MembershipPrefixes => memberships;
    public uint ManagerId { get; }
    public Position Current { get; } = new(); // manager +0xf0
    public Position Target { get; } = new(); // manager +0x124
    public float Rate { get; set; } // manager +0xec
    /// <summary>Train::Turnaround0x57033c multiplies the retained +114/+148
    /// quaternions in place using0x55204c. Exact original π construction yields
    /// Z=1,W=0xb33bbd2e; no normalization or physical car rotation occurs.</summary>
    public void TurnaroundReferences()
    {
        var delta=new OpenTK.Mathematics.Quaternion(0f,0f,1f,BitConverter.UInt32BitsToSingle(0xb33bbd2e));
        foreach(var position in new[]{Current,Target})
        {
            var w=position.Words;
            var rotated=NativeBodyOrientation.Multiply(new(F(w[9]),F(w[10]),F(w[11]),F(w[12])),delta);
            w[9]=W(rotated.X);w[10]=W(rotated.Y);w[11]=W(rotated.Z);w[12]=W(rotated.W);
        }
    }
    static float F(uint value)=>BitConverter.UInt32BitsToSingle(value);
    static uint W(float value)=>BitConverter.SingleToUInt32Bits(value);

    public NativeConsistFollowup(uint manager,
        IReadOnlyDictionary<uint,Vehicle> vehicles,
        IReadOnlyDictionary<uint,IReadOnlyList<uint>> memberships)
    {
        ManagerId=manager;this.vehicles=vehicles;this.memberships=memberships;
    }

    bool Admitted(Position p)=>p.VehicleId!=0&&vehicles[p.VehicleId].Manager==ManagerId;
    float Extent(Vehicle vehicle)=>vehicle.FrontExtent+vehicle.RearExtent;
    bool SameDirection(Vehicle from,Vehicle to)
    {
        // 0x51d834 tests front before rear. Missing reciprocity falls through
        // to true, except same-front or same-rear attachment, which returns 0.
        if(from.Front==to.Id)return to.Front!=from.Id;
        if(from.Rear==to.Id)return to.Front==from.Id||to.Rear!=from.Id;
        return true;
    }
    public void Construct(Position p,uint vehicleId)
    {
        Vehicle v=vehicles[vehicleId];p.VehicleId=vehicleId;
        p.Offset=v.FrontExtent;p.Extent=Extent(v);p.Orientation=(byte)(v.Reversed^1);
        p.Words[4]=0;p.Words[5]=p.Words[6]=p.Words[7]=0;
        p.Words[8]=(p.Words[8]&0xffffff00u)|1u;
        p.Words[9]=p.Words[10]=p.Words[11]=0;p.Words[12]=W(1f);
    }
    public float Scalar(Position p)
    {
        if(p.VehicleId==0)return 0;
        Vehicle v=vehicles[p.VehicleId];p.Orientation=(byte)(v.Reversed^1);
        float prefix=0;
        if(v.HasControls&&v.Manager!=0&&memberships.TryGetValue(v.Manager,out var members))
        {
            bool found=false;
            foreach(uint id in members)
            {
                if(id==v.Id){found=true;break;}
                prefix+=Extent(vehicles[id]);
            }
            if(!found)prefix=0;
        }
        if(p.Orientation!=0)return prefix+p.Offset;
        prefix+=p.Extent;
        return prefix-p.Offset;
    }
    public void Advance(Position p,float displacement)
    {
        if(p.VehicleId==0)return;
        Vehicle v=vehicles[p.VehicleId];p.Orientation=(byte)(v.Reversed^1);
        p.Offset=p.Orientation!=0?p.Offset-displacement:displacement+p.Offset;
        while(true)
        {
            v=vehicles[p.VehicleId];
            if(p.Offset<0)
            {
                if(v.Front==0){p.Offset=0;return;}
                Vehicle next=vehicles[v.Front];p.Extent=Extent(next);
                if(SameDirection(v,next))p.Offset+=p.Extent;
                else {p.Offset=-p.Offset;p.Orientation^=1;}
                p.VehicleId=next.Id;
            }
            else if(p.Extent>=p.Offset)return;
            else
            {
                if(v.Rear==0){p.Offset=p.Extent;return;}
                p.Offset-=p.Extent;
                Vehicle next=vehicles[v.Rear];p.Extent=Extent(next);
                if(!SameDirection(v,next)){p.Offset=p.Extent-p.Offset;p.Orientation^=1;}
                p.VehicleId=next.Id;
            }
        }
    }

    /// <summary>Power is the declared external powf service, not another
    /// game routine. All position/rate arithmetic and peer traversal are owned
    /// here. The original runs before the post-update pause/freeze gate.</summary>
    public void Update(float dt,Func<float,float,float> power)
    {
        if(!memberships.TryGetValue(ManagerId,out var members)||members.Count==0)return;
        if(!Admitted(Current))Construct(Current,members[0]);
        if(!Admitted(Target))Target.CopyFrom(Current);
        float difference=Scalar(Target)-Scalar(Current);
        float distance=Rate*dt;
        bool snap=difference>0?distance>difference:distance<difference;
        float negativeRate;
        if(snap)
        {
            Advance(Current,difference);Rate=0;negativeRate=-0f;
        }
        else negativeRate=-Rate;
        Advance(Current,dt*negativeRate);
        difference=Scalar(Target)-Scalar(Current);
        if(MathF.Abs(difference)<1f)
        {
            Rate*=power(BitConverter.UInt32BitsToSingle(0x3a83126f),dt);
            return;
        }
        float scaled=difference*100f;
        float absolute=MathF.Abs(scaled);
        float target=absolute!=0?1f/MathF.Sqrt(absolute):100f;
        target*=scaled;
        if(Rate<target)
        {
            float step=dt*100f;float next=Rate+step;
            if(target<next)next=target;
            Rate=next;
        }
        else if(target<Rate)
        {
            float step=dt*-100f;float next=Rate+step;
            if(next<target)next=target;
            Rate=next;
        }
    }
}
