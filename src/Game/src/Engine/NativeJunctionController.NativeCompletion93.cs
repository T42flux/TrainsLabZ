namespace TrainzLab.Engine;

public sealed partial class NativeJunctionController
{
    private bool TryMapNativeCompletion93(TrackNetwork track)
    {
        if(_assets?.NativeCompletion93 is not{}conversion)return false;
        if(!ReferenceEquals(track.AuthoredRoute,conversion.Geometry.Source))throw new InvalidDataException("Junction controller is not bound to the effective native graph.");
        foreach(var record in records)
        {
            if(!conversion.Rail.KnotVertices.TryGetValue(record.Knot,out int vertex)||track.CanonicalTrackVertex(vertex)!=record.JunctionNode||!track.IsSwitch(record.JunctionNode)||track.IncidentEdges(record.JunctionNode).ToArray().Count(track.IsDrivable)<3)throw new InvalidDataException("Current native junction lacks its exact allocated knot/vertex/drivable incidence.");
            if(!byVertex.TryAdd(record.JunctionNode,record))throw new InvalidDataException("Two native junction knots alias the same current fitted vertex.");
            Mapped++;
        }
        return true;
    }
}
