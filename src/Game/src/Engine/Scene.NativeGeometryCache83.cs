using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private readonly bool _nativeActorGeometryCacheEnabled83 =
        Environment.GetEnvironmentVariable("TRAINZLAB_ACTOR_GEOMETRY_CACHE") != "off";
    // Cache only geometric track walks. Every physical actor publication still
    // runs; bone poses, instance opacity, visibility and resource changes remain
    // live through the existing renderer and animation consumers.
    private readonly record struct NativeActorGeometryKey83(Vector3 Body,
        Quaternion Orientation, Quaternion RailOrientation, TrackPose Pose,
        long RoutingRevision, long TurntableRevision, object? Turntables,
        IReadOnlyList<ConsistPartData> Parts, object Draws, int Count)
    {
        public bool Equals(NativeActorGeometryKey83 other)
            =>EqualityComparer<Vector3>.Default.Equals(Body,other.Body)&&
              EqualityComparer<Quaternion>.Default.Equals(Orientation,other.Orientation)&&
              EqualityComparer<Quaternion>.Default.Equals(RailOrientation,other.RailOrientation)&&
              // TrackPose has no IEquatable implementation. Its ValueType.Equals
              // boxes and reflects three fields on every actor-cache publication.
              // Typed Single.Equals retains NaN and signed-zero equality exactly.
              Pose.Edge==other.Pose.Edge&&Pose.S.Equals(other.Pose.S)&&Pose.Dir==other.Pose.Dir&&
              RoutingRevision==other.RoutingRevision&&TurntableRevision==other.TurntableRevision&&
              EqualityComparer<object?>.Default.Equals(Turntables,other.Turntables)&&
              EqualityComparer<IReadOnlyList<ConsistPartData>>.Default.Equals(Parts,other.Parts)&&
              EqualityComparer<object>.Default.Equals(Draws,other.Draws)&&Count==other.Count;
    }
    private sealed class NativeActorGeometry83(NativeActorGeometryKey83 key,
        VehicleTrackGeometry.Frame frame,Matrix4[] bogies)
    {
        internal NativeActorGeometryKey83 Key=key;
        internal VehicleTrackGeometry.Frame Frame=frame;
        internal Matrix4[] Bogies=bogies;
    }
    private readonly Dictionary<(int Consist,int Vehicle),NativeActorGeometry83> _nativeActorGeometry83=[];
    public long NativeActorGeometryCacheHits83 {get;private set;}
    public long NativeActorGeometryRebuilds83 {get;private set;}

    private readonly record struct NativeTableGeometry83(TurntableNetwork.Table Table,
        int DeltaBits, bool Moving, bool Locked, int TargetStop, int[] DeckEdges);
    private NativeTableGeometry83[] _nativeTableGeometry83=[];
    private long _nativeTableGeometryRevision83;
    private long NativeTurntableGeometryRevision83()
    {
        if(Network.Turntables is null)return 0;
        // An unknown dynamic implementation has no change contract: never reuse
        // geometric results across its calls.
        if(Network.Turntables is not TurntableNetwork tables)return ++_nativeTableGeometryRevision83;
        bool changed=_nativeTableGeometry83.Length!=tables.Tables.Count;
        if(changed)_nativeTableGeometry83=new NativeTableGeometry83[tables.Tables.Count];
        for(int i=0;i<tables.Tables.Count;i++)
        {
            var table=tables.Tables[i];
            var state=new NativeTableGeometry83(table,BitConverter.SingleToInt32Bits(table.DeltaDeg),
                table.Moving,table.Locked,table.TargetStop,table.DeckEdges);
            if(_nativeTableGeometry83[i]!=state){_nativeTableGeometry83[i]=state;changed=true;}
        }
        if(changed)_nativeTableGeometryRevision83++;
        return _nativeTableGeometryRevision83;
    }
}
