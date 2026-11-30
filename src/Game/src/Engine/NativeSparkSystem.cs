using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public readonly record struct NativeSparkDraw(string Vehicle,int Part,NativeSectorPoint Point,Vector3 Direction,byte Alpha);

/// <summary>Original FXSpark257548 emit/2572c4 age/256c50 translate.
/// Logical owners use the session's original shared RNG at synchronous emit,
/// independently of renderer cadence. Rendering receives immutable value rows.</summary>
public sealed class NativeSparkSystem
{
    /// <summary>The existing rigid adapter unwraps sourcepoints into fixed0.
    /// Preserve an already-restored rigid owner frame; never acquire a missing
    /// body/history merely to create this transient sourceFX owner.</summary>
    public static uint RigidOwnerSector(NativeRigidHistory? history)=>history?.Body.Sector??0;
    public static IEnumerable<TrainVehicle> CurrentLiveVehicles(IEnumerable<NativeProductionWorld.Manager> managers)
        =>managers.SelectMany(manager=>manager.Members).Distinct()
            .Where(car=>car.SourceGeometry?.Motion.MotionBlockerWord==0);
    public sealed class Strike
    {
        public float Duration,Expiry,Phase,Alpha=-1f;
        public Vector3 Position;
    }
    public sealed class Owner
    {
        public uint Sector;
        public Vector3 Direction=Vector3.UnitZ;
        public readonly List<Strike> Strikes=[];
    }
    private readonly Dictionary<(string Vehicle,int Part),Owner> owners=[];
    private readonly Func<float,float,float> random;
    private NativeSparkDraw[] draw=[];
    public NativeSparkSystem(Func<float,float,float> random)=>this.random=random??throw new ArgumentNullException(nameof(random));
    public IReadOnlyList<NativeSparkDraw> DrawRows=>Volatile.Read(ref draw);
    public int OwnerCount=>owners.Count;
    public int StrikeCount=>owners.Values.Sum(o=>o.Strikes.Count);
    public long Emitted {get;private set;}
    public long Retired {get;private set;}
    public IReadOnlyDictionary<(string Vehicle,int Part),Owner> Owners=>owners;

    public Owner EnsureOwner(string vehicle,int part,uint sector)
    {
        var key=(vehicle,part);
        if(!owners.TryGetValue(key,out var owner))owners.Add(key,owner=new(){Sector=sector});
        if(owner.Sector!=sector)throw new InvalidDataException("A source spark owner changed sector without its actor owner.");
        return owner;
    }
    public void Emit(string vehicle,int part,uint sector,NativeSectorPoint point,float clock)
    {
        var owner=EnsureOwner(vehicle,part,sector);
        float duration=random(.1f,.3f);
        float expiry=duration+clock;
        float phase=random(duration-.09f,duration)+clock;
        int east=(short)point.Sector-(short)sector,north=(short)(point.Sector>>16)-(short)(sector>>16);
        var position=new Vector3(point.Position.X+east*720f,point.Position.Y+north*720f,point.Position.Z+0f);
        owner.Strikes.Add(new(){Duration=duration,Expiry=expiry,Phase=phase,Position=position});Emitted++;
    }

    public void AgeOwner(string vehicle,int part,float dt,float clock)
    {
        if(!owners.TryGetValue((vehicle,part),out var owner))return;
        // Original swap removal re-examines the element moved into this index.
        for(int i=0;i<owner.Strikes.Count;)
        {
            var strike=owner.Strikes[i];
            if(strike.Alpha==-1f)strike.Alpha=1f;
            else strike.Alpha+=dt*-5f;
            if(strike.Expiry<clock||strike.Alpha<=0)
            {int last=owner.Strikes.Count-1;owner.Strikes[i]=owner.Strikes[last];owner.Strikes.RemoveAt(last);Retired++;}
            else i++;
        }
    }
    public void MoveOwner(string vehicle,int part,Vector3 direction,Vector3 delta)
    {
        if(!owners.TryGetValue((vehicle,part),out var owner))return;
        owner.Direction=direction;
        foreach(var strike in owner.Strikes)strike.Position+=delta;
    }
    public void AdvanceOwner(string vehicle,int part,float dt,float clock,Vector3 direction,Vector3 delta)
    {AgeOwner(vehicle,part,dt,clock);MoveOwner(vehicle,part,direction,delta);}
    public void Publish()
    {
        var rows=new List<NativeSparkDraw>();
        foreach(var (key,owner)in owners)
        foreach(var strike in owner.Strikes)
        {
            byte alpha=NativeSparkGeometry.AlphaByte(strike.Alpha);
            if(alpha!=0)rows.Add(new(key.Vehicle,key.Part,new(owner.Sector,strike.Position),owner.Direction,alpha));
        }
        Volatile.Write(ref draw,rows.ToArray());
    }
    public void RetireVehicle(string vehicle)
    {
        foreach(var key in owners.Keys.Where(k=>k.Vehicle==vehicle).ToArray())
        {Retired+=owners[key].Strikes.Count;owners.Remove(key);}
        Publish();
    }
    public void Clear()
    {Retired+=StrikeCount;owners.Clear();Volatile.Write(ref draw,Array.Empty<NativeSparkDraw>());}
}
