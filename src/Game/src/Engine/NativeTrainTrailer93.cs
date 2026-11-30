using System.Buffers.Binary;

namespace TrainzLab.Engine.Surveyor.TrainAuthoring;

/// <summary>Static-derived TrainControls9 trailer framing from native583844
/// (Ghidra593844). The second vehicle pass is NOT opaque manager state: it is
/// virtual Vehicle+20 serialization. It must be decoded by that actual writer
/// before per-car membership may change. No magic-byte scan or tail reset.</summary>
public sealed class NativeTrainTrailer93
{
    public const int ManagerStateBytes=112;
    public const int MarkerBytes=8;
    public const int FinalManagerBytes=9;
    private readonly byte[] bytes;
    public NativeTrainTrailer93(byte[] actualTrailer,int declaredVehicles)
    {
        if(declaredVehicles<0||actualTrailer.Length<ManagerStateBytes+MarkerBytes+FinalManagerBytes)throw new InvalidDataException("Truncated actual TrainControls9 trailer.");
        if(BinaryPrimitives.ReadUInt32LittleEndian(actualTrailer.AsSpan(ManagerStateBytes,4))!=0xfeedceeb||BinaryPrimitives.ReadUInt32LittleEndian(actualTrailer.AsSpan(ManagerStateBytes+4,4))!=0xdecafbad)throw new InvalidDataException("TrainControls9 fixed writer fields/marker boundary differ from native583844.");
        uint selected=BinaryPrimitives.ReadUInt32LittleEndian(actualTrailer.AsSpan(actualTrailer.Length-4,4));if(selected!=uint.MaxValue&&selected>=declaredVehicles)throw new InvalidDataException("Actual selected-vehicle ordinal exceeds its native consist.");
        bytes=(byte[])actualTrailer.Clone();
    }
    public byte[] Capture()=>(byte[])bytes.Clone();
    public byte[] ManagerState()=>bytes.AsSpan(0,ManagerStateBytes).ToArray();
    public byte[] VehicleStatePass()=>bytes.AsSpan(ManagerStateBytes+MarkerBytes,bytes.Length-ManagerStateBytes-MarkerBytes-FinalManagerBytes).ToArray();
    public byte[] FinalManagerState()=>bytes.AsSpan(bytes.Length-FinalManagerBytes).ToArray();
}
