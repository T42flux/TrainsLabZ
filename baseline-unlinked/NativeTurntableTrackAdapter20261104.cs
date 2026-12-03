using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>The moving scenery-track owner for the authored handle/arc route.
/// Coordinates and saved handle identities stay unchanged; only the owning
/// bridge's live transform and its currently aligned connections change.</summary>
public sealed class NativeTurntableTrackAdapter20261104
{
    private readonly TurntableNetwork _tables;
    private readonly IReadOnlyDictionary<uint,AuthoredRouteLink> _links;
    private readonly Dictionary<int,(TurntableNetwork.Table Table,bool StartIsA)> _decks = new();
    private readonly Dictionary<int,(TurntableNetwork.Table Table,TurntableOutlet Outlet)> _outlets = new();

    public NativeTurntableTrackAdapter20261104(TurntableNetwork tables, SceneAssets assets,
        IReadOnlyDictionary<uint,AuthoredRouteLink> links)
    {
        _tables=tables; _links=links;
        foreach(var table in tables.Tables)
        {
            var record=table.Record;
            var source=assets.LinkHandles.Single(h=>h.Handle==(uint)record.DeckHandle);
            var start=new Vector3(source.A[0],source.A[1],source.A[2]);
            _decks.Add(record.DeckHandle,(table,(start-record.DeckA0).LengthSquared<(start-record.DeckB0).LengthSquared));
            foreach(var outlet in record.Outlets)
                _outlets.Add(checked((int)outlet.Handle),(table,outlet));
        }
    }

    public TurntableRouting TryContinue(NativeTrackCoordinate coordinate,bool forward,
        out int nextEdge,out bool nextFlipped)
    {
        nextEdge=-1;nextFlipped=false;
        var own=_links[(uint)coordinate.Edge];
        bool exitsStart=forward!=coordinate.Flipped;
        if(_decks.TryGetValue(coordinate.Edge,out var deck))
        {
            var table=deck.Table;
            if(table.Moving)return TurntableRouting.Blocked;
            int end=exitsStart==deck.StartIsA?0:1;
            foreach(var outlet in table.Record.Outlets)
                if(_tables.EndAlignedToOutlet(table,outlet)==end)
                {
                    var next=_links[outlet.Handle];nextEdge=checked((int)outlet.Handle);
                    nextFlipped=forward?next.Start==(uint)outlet.NearKnot:next.End==(uint)outlet.NearKnot;
                    return TurntableRouting.Forced;
                }
            return TurntableRouting.Blocked;
        }
        if(_outlets.TryGetValue(coordinate.Edge,out var entry))
        {
            uint knot=exitsStart?own.Start:own.End;
            if(knot!=(uint)entry.Outlet.NearKnot)return TurntableRouting.Pass;
            int end=_tables.EndAlignedToOutlet(entry.Table,entry.Outlet);
            if(entry.Table.Moving||end<0)return TurntableRouting.Blocked;
            var destination=_decks[entry.Table.Record.DeckHandle];
            bool entersStart=(end==0)==destination.StartIsA;
            nextEdge=entry.Table.Record.DeckHandle;
            nextFlipped=forward?entersStart:!entersStart;
            return TurntableRouting.Forced;
        }
        return TurntableRouting.Pass;
    }

    public NativeVehicleTrackPoint TransformPoint(int edge,NativeVehicleTrackPoint point)
    {
        if (!_decks.TryGetValue(edge, out var deck) || deck.Table.Record.Linear98 is null && deck.Table.DeltaDeg == 0)
            return point;
        var source=point.Coordinates;uint sector=source.Sector;
        float east=(short)sector*720f,north=(short)(sector>>16)*720f;
        var p=source.Position;
        var world=new Vector3(p.X+east,p.Z,-(p.Y+north));
        world = deck.Table.Record.Linear98 is not null
            ? _tables.PlaceLinearDeckPoint98(deck.Table, world)
            : deck.Table.Record.Pivot + Rotate(world - deck.Table.Record.Pivot, deck.Table.DeltaDeg);
        return new(new(sector,new(world.X-east,-world.Z-north,world.Y)),point.RawFlag);
    }

    public Vector3 TransformTangent(int edge,Vector3 tangent)
    {
        if(!_decks.TryGetValue(edge,out var deck)||deck.Table.DeltaDeg==0)return tangent;
        var world=Rotate(new(tangent.X,tangent.Z,-tangent.Y),deck.Table.DeltaDeg);
        return new(world.X,-world.Z,world.Y);
    }

    private static Vector3 Rotate(Vector3 p,float degrees)
    {
        float angle=MathHelper.DegreesToRadians(degrees),c=MathF.Cos(angle),s=MathF.Sin(angle);
        // Same row-vector Y(-delta) transform as Scene.DeckRotation/LiveEnd.
        return new(c*p.X-s*p.Z,p.Y,s*p.X+c*p.Z);
    }

    /// <summary>build97-fix5: true for a deck or outlet edge (its continuation follows the table, not a junction).</summary>
    internal bool Involves97f5(int edge)=>_decks.ContainsKey(edge)||_outlets.ContainsKey(edge);
    public float AngleFor(int edge)=>_decks.TryGetValue(edge,out var deck)?deck.Table.DeltaDeg:0f;
}
