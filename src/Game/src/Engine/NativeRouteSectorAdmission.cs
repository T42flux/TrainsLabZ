using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed record NativeSectorAdmissionReport(int Grids,int Admitted,IReadOnlyList<uint> Missing)
{
    public bool Complete=>Admitted==Grids&&Missing.Count==0;
}

/// <summary>Admit decoded terrain boards into a live route's sector owner.
///
/// BOUNDARY, stated rather than hidden: this admits the boards the scene has decoded.
/// That models a FULLY RESIDENT scene, which is what a headless composition is. It is
/// NOT a streaming policy, and the handoff is explicit that source terrain availability
/// is not current loaded-board admission - so a normal gameplay path that streams boards
/// in and out must drive Admit and Retire from its real load/unload events instead of
/// calling AdmitAll. AdmitAll exists for the resident case and labels itself as such.
///
/// Admit validates that each board really is its own grid's board, so a wrong or foreign
/// board is refused rather than admitted.</summary>
public static class NativeRouteSectorAdmission
{
    /// <summary>Admit the given sectors. A sector with no decoded grid is reported
    /// rather than silently skipped, because the caller asked for it.</summary>
    public static NativeSectorAdmissionReport Admit(NativeRouteSectorOwner owner,
        AuthoredTerrainData terrain,IEnumerable<uint> sectors)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(terrain);
        var missing=new List<uint>();
        int requested=0,admitted=0;
        foreach(uint sector in sectors)
        {
            requested++;
            if(!terrain.Grids.TryGetValue(sector,out var grid)){missing.Add(sector);continue;}
            owner.Admit(sector,grid.Board);admitted++;
        }
        return new(requested,admitted,missing);
    }

    /// <summary>Admit every decoded board. See the class note: resident scene only.
    /// The terrain's route identity is checked by the sector owner's constructor, so
    /// this cannot admit another route's boards.</summary>
    public static NativeSectorAdmissionReport AdmitAll(NativeRouteSectorOwner owner,
        AuthoredTerrainData terrain)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(terrain);
        int admitted=0;
        foreach(var grid in terrain.Grids.Values)
        {
            owner.Admit(grid.Sector,grid.Board);admitted++;
        }
        return new(terrain.Grids.Count,admitted,Array.Empty<uint>());
    }
}
