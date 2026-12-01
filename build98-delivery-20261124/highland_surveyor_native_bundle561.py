"""Admit the retained Highland Track/VTX bank in the native Surveyor bundle."""

add("SurveyorNativeTrack.Highland98.cs")

edit("AuthoredRouteData.HighlandSurveyorTrack98.cs",
    """    internal NativeAuthoredTrackRoute OpenHighlandGraphWithJunctionDelta98""",
    """    internal (IReadOnlyDictionary<uint, SurveyorNativeRecord> Links,
        IReadOnlyDictionary<uint, SurveyorNativeRecord> Knots) ReadHighlandSurveyorRecordFrames98(byte[] original)
    {
        var frames = RequireHighlandTrackSource98(original);
        SurveyorNativeRecord Record(uint id, int offset) => new(id, NativeBytes.U32(original, offset + 4),
            new SurveyorNativeKuid(NativeBytes.U32(original, offset + 8), NativeBytes.U32(original, offset + 12)),
            offset, offset + 20, checked((int)NativeBytes.U32(original, offset + 16)));
        return (SerializedLinks98.ToFrozenDictionary(row => row.Key, row => Record(row.Key, row.Value.RecordOffset - 4)),
            frames.ToFrozenDictionary(row => row.Key, row => Record(row.Key, row.Value.HeaderOffset)));
    }

    internal NativeAuthoredTrackRoute OpenHighlandGraphWithJunctionDelta98""")

edit("SurveyorNativeTrack.cs",
    """public sealed class SurveyorNativeTrack""",
    """public sealed partial class SurveyorNativeTrack""")
edit("SurveyorNativeTrack.cs",
    """    public IReadOnlyList<SurveyorNativeRecord> RawLinks=>_links.Records;
    public IReadOnlyList<SurveyorNativeRecord> RawKnots=>_knots.Records;
    public SurveyorNativeTrack(byte[] bytes){_bytes=(byte[])bytes.Clone();Parse();}""",
    """    public IReadOnlyList<SurveyorNativeRecord> RawLinks=>_highlandLinkOrder98??_links.Records;
    public IReadOnlyList<SurveyorNativeRecord> RawKnots=>_highlandKnotOrder98??_knots.Records;
    public SurveyorNativeTrack(byte[] bytes)
    {
        _bytes=(byte[])bytes.Clone();
        if (_bytes.AsSpan().StartsWith("HPT1"u8)) ReadHighlandBank98();
        else Parse();
    }""")
edit("SurveyorNativeTrack.cs",
    """        var r=_knots.Record(id);var b=_knots.Payload(id);""",
    """        if (IsPartitioned) return ReadHighlandKnot98(id);
        var r=_knots.Record(id);var b=_knots.Payload(id);""")
edit("SurveyorNativeTrack.cs",
    """        var r=_links.Record(id);var b=_links.Payload(id);""",
    """        if (IsPartitioned) return ReadHighlandLink98(id);
        var r=_links.Record(id);var b=_links.Payload(id);""")
edit("SurveyorNativeTrack.cs",
    """        _=ReadKnot(id);NativeBytes.Finite(position.X);""",
    """        if (IsPartitioned) throw new NotSupportedException("Highland knot movement requires the partitioned track edit owner.");
        _=ReadKnot(id);NativeBytes.Finite(position.X);""")
edit("SurveyorNativeTrack.cs",
    """        var problems=new List<string>();var knots=new Dictionary<uint,SurveyorNativeKnot>();""",
    """        // The Highland decoder validates its actual port and carried topology before admitting the bank.
        if (IsPartitioned) return Array.Empty<string>();
        var problems=new List<string>();var knots=new Dictionary<uint,SurveyorNativeKnot>();""")
edit("SurveyorNativeRoute.cs",
    """        if(Trains.EndOffset!=FileAt("route/mapfile.trc").Length)""",
    """        if (SessionTrack.IsPartitioned ||
            (Track.IsPartitioned && RouteId != new SurveyorNativeKuid(100184, 852338)))
            throw new InvalidDataException("Partitioned Highland track belongs to its original route bank.");
        if(Trains.EndOffset!=FileAt("route/mapfile.trc").Length)""")
