using System.Buffers.Binary;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Persistent failure/coordinate owner, shared with manager admission,
/// contact and movement consumers. Registry and attachment receivers stay live.</summary>
public sealed class NativeTraversalFailureOwner : NativeTraversalFailure.IServices
{
    public sealed class Services
    {
        public required Func<NativeTraversalFailure.Permission?> Permission { get; init; }
        public required Func<uint,uint,NativeTraversalFailure.Track?> Track { get; init; }
        public required Func<IDisposable> ManagerContext { get; init; }
        public required Func<uint,uint,uint,byte,byte[]> Position { get; init; }
        public required Func<IReadOnlyList<uint>> Attachments { get; init; }
        public required Action<uint> AttachmentReceiver { get; init; }
        public required Func<NativePostedMessages.Sender> Sender { get; init; }
        public required Func<uint> Destination { get; init; }
        public required Action OptionalReceiver { get; init; }
        public required NativeTraversalCoordinate.IServices Coordinate { get; init; }
    }
    private readonly Services services;
    private readonly NativeSourceVehicleGeometry.Vehicle geometry;
    private uint registeredNode;
    public NativeTraversalFailure.State State { get; }
    public uint RegisteredNode=>registeredNode;
    public static NativeTraversalFailure.State CreateState(NativeSourceVehicleGeometry.Vehicle geometry)
        =>new(()=>geometry.State.RefreshFlags,value=>geometry.State.RefreshFlags=value,geometry.State);
    public NativeTraversalFailureOwner(NativeTraversalFailure.State state,
        NativeSourceVehicleGeometry.Vehicle geometry,uint registeredNode,Services services)
    {
        if(!ReferenceEquals(state.GeometryCacheOwner,geometry.State))
            throw new InvalidOperationException("Failure and source geometry must share the raw cache flag owner.");
        State=state;this.geometry=geometry;this.registeredNode=registeredNode;this.services=services;
    }
    public bool Execute(uint force,uint requester)
    {
        // The shared bit 4 describes the source point cache, not an independent
        // zero-initialized failure buffer. Preserve that same warm position.
        if((State.CacheFlags&4)!=0)
            EncodePosition(geometry.Points.CapturePoints()[(int)NativeVehiclePoint.Centre]).CopyTo(State.CachedPosition,0);
        return NativeTraversalFailure.Execute(State,force,requester,this);
    }
    /// <summary>The actual source registration callback publishes its current
    /// registry/node owners here after traversal. Facing remains a raw byte.</summary>
    public void PublishSourceCoordinate(uint registry,uint node,byte facing)
    {
        State.Registry=registry;State.Handle=unchecked((uint)geometry.Coordinate.Edge);
        State.DistanceBits=BitConverter.SingleToUInt32Bits(geometry.Coordinate.Distance);
        State.Facing=facing;registeredNode=node;
    }
    public NativeTraversalFailure.Permission? PermissionOwner()=>services.Permission();
    public NativeTraversalFailure.Track? TrackOwner(uint registry,uint handle)=>services.Track(registry,handle);
    public IDisposable PrepareManagerContext()=>services.ManagerContext();
    public byte[] ProducePosition(uint registry,uint handle,uint distanceBits,byte facing)
    {
        var bytes=services.Position(registry,handle,distanceBits,facing);
        if(bytes.Length!=17)throw new InvalidDataException("Native source position requires 17 raw bytes.");
        var points=geometry.Points.CapturePoints();
        points[(int)NativeVehiclePoint.Centre]=DecodePosition(bytes);
        geometry.Points.Restore(geometry.Points.CaptureCoordinates(),points);
        return bytes;
    }
    public static byte[] EncodePosition(NativeVehicleTrackPoint point)
    {
        var bytes=new byte[17];var p=point.Coordinates;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0,4),p.Sector);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4,4),BitConverter.SingleToUInt32Bits(p.Position.X));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8,4),BitConverter.SingleToUInt32Bits(p.Position.Y));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12,4),BitConverter.SingleToUInt32Bits(p.Position.Z));
        bytes[16]=point.RawFlag;return bytes;
    }
    private static NativeVehicleTrackPoint DecodePosition(byte[] bytes)
    {
        float F(int offset)=>BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset,4)));
        return new(new(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0,4)),new Vector3(F(4),F(8),F(12))),bytes[16]);
    }
    public IReadOnlyList<uint> Attachments()=>services.Attachments();
    public void AttachmentReceiver(uint attachment)=>services.AttachmentReceiver(attachment);
    public IDisposable? ConstructMessage(string category,string message)
        =>NativePostedMessages.Create(services.Sender(),category,message,services.Destination(),0);
    public void DispatchMessage(ref IDisposable? message)
    {
        if(message is not NativePostedMessages.Token token)
            throw new InvalidDataException("Failure message has no native storage owner.");
        // Complete failure 0x53a714 calls 0x8efeb0 (Post), not Send.
        NativePostedMessages.Post(services.Sender(),token);
    }
    public void OptionalReceiver()=>services.OptionalReceiver();
    public void SetCoordinate(uint registry,uint handle,uint distanceBits,byte facing)
    {
        NativeTraversalCoordinate.Set(State,ref registeredNode,registry,handle,distanceBits,facing,new CoordinateServices(this));
    }
    private void MirrorCoordinate()=>geometry.Coordinate=new(unchecked((int)State.Handle),
        BitConverter.UInt32BitsToSingle(State.DistanceBits),State.Facing!=0);
    private sealed class CoordinateServices(NativeTraversalFailureOwner owner) : NativeTraversalCoordinate.IServices
    {
        private NativeTraversalCoordinate.IServices Target=>owner.services.Coordinate;
        public bool NormalizeEnabled {get{owner.MirrorCoordinate();return Target.NormalizeEnabled;}}
        public void Normalize(NativeTraversalFailure.State state)
        {Target.Normalize(state);owner.MirrorCoordinate();}
        public uint Lookup(uint registry,uint handle){owner.MirrorCoordinate();return Target.Lookup(registry,handle);}
        public void Remove(uint node){owner.MirrorCoordinate();Target.Remove(node);}
        public void Insert(uint node){owner.MirrorCoordinate();Target.Insert(node);}
        public void Notify(){owner.MirrorCoordinate();Target.Notify();}
        public void AttachedPlacement(){owner.MirrorCoordinate();Target.AttachedPlacement();}
    }
}
