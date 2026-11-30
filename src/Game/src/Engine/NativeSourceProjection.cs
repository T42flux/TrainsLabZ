using System.Collections.Frozen;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Source BridgeSpec height and actual initialized specification
/// presence. Presence is an owning service, not inferred from a config file.</summary>
public readonly record struct NativeSourceBridgeProjection(float Height,bool SpecificationPresent);

/// <summary>Source child-knot height flags, adjacent elevation and projection
/// ownership. Loaded sectors remain required admission inputs; having source
/// heights does not imply that the original terrain loader admitted a board.</summary>
public sealed class NativeSourceProjection
{
    public IReadOnlyDictionary<uint,byte> KnotFlags { get; }
    public IReadOnlyDictionary<uint,NativeProjectionOwner> Owners { get; }
    public NativeTerrainProjection Projection { get; }

    private NativeSourceProjection(IReadOnlyDictionary<uint,byte> flags,
        IReadOnlyDictionary<uint,NativeProjectionOwner> owners, NativeTerrainProjection projection)
    {
        KnotFlags = flags;
        Owners = owners;
        Projection = projection;
    }

    // 0x5f86f0 uses the incident owner modes and the knot's carried
    // flags before sampling its stored sector and XY. It changes Z only.
    internal float RefreshSplitKnotHeight98(AuthoredRouteData source, uint knot,
        uint sector, float east, float north, float previous)
    {
        if ((KnotFlags[knot] & 6) == 6) return previous;
        int projected = 0;
        foreach (uint handle in source.Knots[knot].Handles)
        {
            if (!source.Links.TryGetValue(handle, out var link)) continue;
            var owner = Owners[handle];
            if ((link.Flags & 0x10) != 0 ||
                (owner.BridgeNode && (!owner.ParentPresent || owner.ParentByteA0 || owner.ParentByteA1)))
                return previous;
            if (owner.Mode != 0 && ++projected > 1) return previous;
        }
        return Projection.KnotGroundHeight98(sector, east, north, previous);
    }

    internal NativeSourceProjection WithDetachedKnot97f11(uint point)
    {
        var flags = new Dictionary<uint,byte>(KnotFlags);
        flags.Add(point, 0);
        return new(flags.ToFrozenDictionary(), Owners, Projection);
    }

    public NativeSourceProjection(AuthoredRouteData source,AuthoredTerrainData terrain,
        IReadOnlyDictionary<uint,NativeSourceBridgeProjection> bridges,IReadOnlySet<uint> loadedSectors)
    {
        if(terrain.RouteSha256!=source.Sha256||!bridges.Keys.ToHashSet().SetEquals(source.Links.Values.Where(l=>l.Kind=="rBkt").Select(l=>l.Id))||
            bridges.Values.Any(b=>!float.IsFinite(b.Height))||loadedSectors.Any(s=>!terrain.Grids.ContainsKey(s)))
            throw new InvalidDataException("Incomplete/cross-route source projection owners or loaded sectors.");
        var flags=source.Knots.Keys.ToDictionary(k=>k,k=>(byte)0);
        // Explicit cold source-order construction, with authored BridgeSpecs.
        // Current spec presence below is distinct from this initial input;
        // historical/later registration order must be supplied by its owner.
        foreach(var bridge in source.Links.Values.Where(l=>l.Kind=="rBkt").OrderBy(l=>l.RecordOffset))
            NativeBridgeKnotFlags.Apply(bridge.Start,bridge.End,bridge.Children,true,
                (byte)(bridges[bridge.Id].Height>0?1:0),(byte)(bridges[bridge.Id].Height<0?1:0),bridge.Children.Count,flags);
        bool Elevated(uint knot)=>source.Knots[knot].Handles.Any(h=>source.Links.TryGetValue(h,out var link)&&(link.Flags&16)!=0);
        var owners=source.Links.Values.ToDictionary(l=>l.Id,l=>
        {
            bool composite=source.CompositeParents.TryGetValue(l.Id,out uint parent);
            bool bridge=l.Kind=="rBkt";var spec=bridge?bridges[l.Id]:composite?bridges[parent]:default;
            return new NativeProjectionOwner(bridge,composite,spec.SpecificationPresent,spec.Height>0,spec.Height<0,
                flags[l.Start],flags[l.End],(l.Flags&16)!=0||Elevated(l.Start)||Elevated(l.End));
        });
        KnotFlags=flags.ToFrozenDictionary();Owners=owners.ToFrozenDictionary();
        Projection=new(loadedSectors.ToDictionary(s=>s,s=>terrain.Grids[s].Board),Owners);
    }
}
