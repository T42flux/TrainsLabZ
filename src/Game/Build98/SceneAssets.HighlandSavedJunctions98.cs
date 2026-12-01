using System.Collections.Frozen;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    internal IReadOnlyDictionary<uint,sbyte>? HighlandSavedJunctions98 { get; private set; }

    internal void BindHighlandSavedJunctions98(IReadOnlyDictionary<uint,sbyte> branches)
    {
        if (HighlandSavedJunctions98 is not null || MapId != HighlandProfile4Placement98.Map ||
            AuthoredRoute is not { } track || track.Sha256 != HighlandProfile4Placement98.TrackSha ||
            branches.Any(row => row.Value is < 0 or > 1 || !track.Knots.ContainsKey(row.Key)))
            throw new InvalidDataException("Saved Highland junction directions differ from their source graph.");
        HighlandSavedJunctions98 = branches.ToFrozenDictionary();
    }
}
