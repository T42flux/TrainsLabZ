using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Pointer-free owner of the original vehicle+0x9b4 rigid body.
/// Words retain every mutable scalar/flag (including signed zero). The native
/// actor pointer at +0 is replaced by this owner's actor fields.</summary>
public sealed class NativeOffTrackState
{
    private readonly uint[] _words = new uint[60]; // original +4 through +0xf0
    public uint Sector { get; set; }
    public Vector3 ActorPosition { get; set; }
    /// <summary>vehicle+0x988 retained point, in Sector's local frame.
    /// The admission receiver initially copies the centre cache, which is
    /// distinct from the already lifted actor position.</summary>
    public Vector3 RetainedPosition { get; set; }
    public Quaternion ActorOrientation { get; set; } = Quaternion.Identity;
    public long Steps { get; internal set; }
    public float F(int offset) => BitConverter.UInt32BitsToSingle(_words[(offset-4)/4]);
    public void F(int offset,float value) => _words[(offset-4)/4]=BitConverter.SingleToUInt32Bits(value);
    public byte B(int offset) => (byte)(_words[(offset-4)/4] >> ((offset&3)*8));
    public void B(int offset,byte value)
    { int i=(offset-4)/4,shift=(offset&3)*8;_words[i]=(_words[i]&~(255u<<shift))|((uint)value<<shift); }
    public Vector3 V(int offset) => new(F(offset),F(offset+4),F(offset+8));
    public void V(int offset,Vector3 value) {F(offset,value.X);F(offset+4,value.Y);F(offset+8,value.Z);}
    public Quaternion Q => new(F(0xbc),F(0xc0),F(0xc4),F(0xc8));
    public void SetQ(Quaternion q) {F(0xbc,q.X);F(0xc0,q.Y);F(0xc4,q.Z);F(0xc8,q.W);}
    public float[] Matrix(int offset) => Enumerable.Range(0,9).Select(i=>F(offset+i*4)).ToArray();
    public void Matrix(int offset,float[] values)
    {if(values.Length!=9)throw new ArgumentException("Native matrix requires nine words.");for(int i=0;i<9;i++)F(offset+i*4,values[i]);}
    public uint[] CaptureWords() => (uint[])_words.Clone();
    public void RestoreWords(IReadOnlyList<uint> words)
    {if(words.Count!=60)throw new InvalidDataException("Off-track rigid state requires 60 words.");for(int i=0;i<60;i++)_words[i]=words[i];}

    /// <summary>0x1f1370 constructor followed by 0x1f0bac shape assignment.
    /// The original uses normalized mass 1, and uses the supplied dimensions
    /// directly as corner offsets; no physical mass or half-size correction is added.</summary>
    public static NativeOffTrackState Create(uint sector,Vector3 actorPosition,
        Quaternion actorOrientation,Vector3 dimensions,Vector3 shapeOffset,
        Vector3 centre,float restitution,Vector3 retainedPosition)
    {
        var s=new NativeOffTrackState {Sector=sector,ActorPosition=actorPosition,
            ActorOrientation=actorOrientation,RetainedPosition=retainedPosition};
        s.F(0x64,1);s.F(0x68,1);
        s.Matrix(0x34,[1,0,0,0,1,0,0,0,1]);
        s.Matrix(0x78,[1,0,0,0,1,0,0,0,1]);
        s.V(0x6c,centre);s.V(0xa0,dimensions);s.V(0xac,shapeOffset);s.F(0x9c,restitution);
        float xx=dimensions.X*dimensions.X,yy=dimensions.Y*dimensions.Y,zz=dimensions.Z*dimensions.Z;
        s.F(0x78,1f/((yy+zz)/12f));s.F(0x88,1f/((zz+xx)/12f));s.F(0x98,1f/((yy+xx)/12f));
        s.B(0xb8,1);s.B(0xda,1);s.B(0xf0,1);s.V(0xe4,new(0,0,1));
        s.SetQ(actorOrientation);s.V(0xcc,actorPosition);
        return s;
    }
}

/// <summary>Additive cold-save payload; raw words contain no native pointers.</summary>
public sealed class SnapshotNativeOffTrack
{
    public int Version { get; set; } = 1;
    public uint Sector { get; set; }
    public uint[] ActorPositionBits { get; set; } = [];
    public uint[] ActorOrientationBits { get; set; } = [];
    public uint[] RetainedPositionBits { get; set; } = [];
    public uint[] RigidWords { get; set; } = [];
    public long Steps { get; set; }
    public static SnapshotNativeOffTrack Capture(NativeOffTrackState state) => new()
    {
        Sector=state.Sector,Steps=state.Steps,RigidWords=state.CaptureWords(),
        ActorPositionBits=[Bits(state.ActorPosition.X),Bits(state.ActorPosition.Y),Bits(state.ActorPosition.Z)],
        RetainedPositionBits=[Bits(state.RetainedPosition.X),Bits(state.RetainedPosition.Y),Bits(state.RetainedPosition.Z)],
        ActorOrientationBits=[Bits(state.ActorOrientation.X),Bits(state.ActorOrientation.Y),Bits(state.ActorOrientation.Z),Bits(state.ActorOrientation.W)]
    };
    private static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    public NativeOffTrackState Restore()
    {
        if(Version!=1||ActorPositionBits.Length!=3||RetainedPositionBits.Length!=3||ActorOrientationBits.Length!=4||RigidWords.Length!=60||Steps<0)
            throw new InvalidDataException("Invalid off-track state version/shape.");
        // Byte-packed flags/padding are not floats; all other retained words are.
        for(int i=0;i<60;i++)
        {
            int offset=4+i*4;
            if(offset is 0xb8 or 0xd8 or 0xdc or 0xf0)continue;
            if(!float.IsFinite(BitConverter.UInt32BitsToSingle(RigidWords[i])))
                throw new InvalidDataException("Nonfinite off-track rigid state.");
        }
        float F(uint v)=>BitConverter.UInt32BitsToSingle(v);
        if(ActorPositionBits.Concat(ActorOrientationBits).Concat(RetainedPositionBits).Any(v=>!float.IsFinite(F(v))))
            throw new InvalidDataException("Nonfinite off-track actor state.");
        var s=new NativeOffTrackState {Sector=Sector,Steps=Steps,
            ActorPosition=new(F(ActorPositionBits[0]),F(ActorPositionBits[1]),F(ActorPositionBits[2])),
            RetainedPosition=new(F(RetainedPositionBits[0]),F(RetainedPositionBits[1]),F(RetainedPositionBits[2])),
            ActorOrientation=new(F(ActorOrientationBits[0]),F(ActorOrientationBits[1]),F(ActorOrientationBits[2]),F(ActorOrientationBits[3]))};
        s.RestoreWords(RigidWords);
        if(s.F(0x64)!=1||s.F(0x68)!=1||s.V(0xa0).X<=0||s.V(0xa0).Y<=0||s.V(0xa0).Z<=0||
            s.B(0xb8)>1||s.B(0xd8)>1||s.B(0xd9)>1||s.B(0xda)>1||s.B(0xf0)>1)
            throw new InvalidDataException("Invalid normalized off-track mass/dimensions/flags.");
        static bool Orientation(Quaternion q)
        {float square=q.Y*q.Y;square+=q.X*q.X;square+=q.Z*q.Z;square+=q.W*q.W;return float.IsFinite(square)&&square>0;}
        if(!Orientation(s.Q)||!Orientation(s.ActorOrientation))throw new InvalidDataException("Invalid off-track orientation.");
        return s;
    }
}
