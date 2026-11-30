using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Live board admission, independent of decoded terrain availability.
/// The actual board loader calls Admit/Retire. Projection observes these same
/// dictionaries on every query; retained curve/arc generations are untouched.</summary>
public sealed class NativeRouteSectorOwner
{
    private readonly AuthoredTerrainData terrain;
    private readonly Dictionary<uint, NativeTerrainBoard> boards = new();
    public NativeRouteSectorOwner(AuthoredRouteData source, AuthoredTerrainData terrain)
    {
        if (source.Sha256 != terrain.RouteSha256) throw new InvalidDataException("Cross-route terrain admission.");
        this.terrain = terrain; Source = source;
    }
    public AuthoredRouteData Source { get; }
    public AuthoredTerrainData TerrainSource93=>terrain;
    public IReadOnlySet<uint> LoadedSectors => boards.Keys.ToHashSet();
    public void Admit(uint sector, NativeTerrainBoard board)
    {
        if (!terrain.Grids.TryGetValue(sector, out var grid) || !ReferenceEquals(grid.Board, board))
            throw new InvalidDataException("Foreign terrain board admission.");
        boards[sector] = board;
    }
    public bool Retire(uint sector) => boards.Remove(sector);
    internal NativeTerrainProjection CreateProjection(IReadOnlyDictionary<uint, NativeProjectionOwner> owners)
        => new(boards, owners);
}
