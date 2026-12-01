using System.Buffers.Binary;
using TrainzLab.Assets;

namespace TrainzLab.Engine.Surveyor.Native;

public sealed partial class SurveyorNativeTrack
{
    internal const string HighlandTrackSha98 = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
    private AuthoredRouteData? _highland98;
    private IReadOnlyDictionary<uint, SurveyorNativeRecord>? _highlandLinks98;
    private IReadOnlyDictionary<uint, SurveyorNativeRecord>? _highlandKnots98;
    private IReadOnlyList<SurveyorNativeRecord>? _highlandLinkOrder98;
    private IReadOnlyList<SurveyorNativeRecord>? _highlandKnotOrder98;

    public bool IsPartitioned => _highland98 is not null;

    private void ReadHighlandBank98()
    {
        var authored = AuthoredRouteData.Read(_bytes, HighlandTrackSha98);
        (_highlandLinks98, _highlandKnots98) = authored.ReadHighlandSurveyorRecordFrames98(_bytes);
        _highlandLinkOrder98 = Array.AsReadOnly(_highlandLinks98.Values.OrderBy(row => row.Offset).ToArray());
        _highlandKnotOrder98 = Array.AsReadOnly(_highlandKnots98.Values.OrderBy(row => row.Offset).ToArray());
        _highland98 = authored;
    }

    private SurveyorNativeKnot ReadHighlandKnot98(uint id)
    {
        var knot = _highland98!.Knots[id];
        var location = SurveyorNativeCoordinate.Read(_bytes, _highlandKnots98![id].PayloadOffset + 4);
        return new(id, location, knot.Handles.ToArray(), knot.Groups.ToArray());
    }

    private SurveyorNativeLink ReadHighlandLink98(uint id)
    {
        var link = _highland98!.SerializedLinks98[id];
        var row = _highlandLinks98![id];
        return new(id, row.Tag, link.Start, link.End, link.Flags, row.Asset);
    }
}
