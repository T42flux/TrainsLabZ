"""Carry the exact Highland HPT1 route and empty session geometry through editor track banks."""

add("SurveyorTrackGraph20.HighlandSource98.cs")

edit("AuthoredRouteData.cs", """    private static AuthoredRouteData? _empty97f1;""",
    """    internal static bool IsCanonicalEmptyTrack98(ReadOnlySpan<byte> bytes) => bytes.SequenceEqual(EmptyTrk97f1);
    private static AuthoredRouteData? _empty97f1;""")

edit("SurveyorTrackBanks20.cs", """using TrainzLab.Engine.Surveyor.Native;""",
    """using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;""")

edit("SurveyorTrackBanks20.cs", """    private readonly Bank _route,_session;""",
    """    private readonly Bank? _route,_session;""")

edit("SurveyorTrackBanks20.cs", """        var a=Read(route);var b=Read(session);_route=a.Bank;_session=b.Bank;""",
    """        if (SurveyorTrackGraph20.HasHighlandTrackMarker98(_originalRoute))
        {
            if (!AuthoredRouteData.IsCanonicalEmptyTrack98(_originalSession))
                throw new InvalidDataException("Highland requires the exact empty session geometry bank.");
            _originalCombined = _originalRoute;
            _originalLayerBanks = new();
            Graph = new(_originalCombined, false);
            return;
        }
        var a=Read(route);var b=Read(session);_route=a.Bank;_session=b.Bank;""")

edit("SurveyorTrackBanks20.cs", """    public bool PointSession20(uint id)
    {
        var graph = Read(Graph.Snapshot());""", """    public bool PointSession20(uint id)
    {
        if (Graph.IsHighlandSource98)
        {
            _ = Graph.PointPosition20(id);
            return false;
        }
        var graph = Read(Graph.Snapshot());""")

edit("SurveyorTrackBanks20.cs", """    private (byte[] Route,byte[] Session) Split(byte[] bytes)
    {
        var union=Read(bytes);""", """    private (byte[] Route,byte[] Session) Split(byte[] bytes)
    {
        if (Graph.IsHighlandSource98)
        {
            if (!bytes.AsSpan().SequenceEqual(_originalRoute))
                throw new InvalidDataException("Highland track capture differs from its original partitioned route bank.");
            return (bytes, (byte[])_originalSession.Clone());
        }
        var union=Read(bytes);""")

edit("SurveyorTrackBanks20.cs", """        return(Export(false,_route),Export(true,_session));""",
    """        return (Export(false,_route!),Export(true,_session!));""")

edit("SurveyorTrackBanks20.cs", """        =>Graph.LayerReferences("combined").Select(r=>r with{RelativeFile=LinkSession98(r.Id,r.Layer)?"session/profile.trk":"route/mapfile.trk"}).ToArray();""",
    """        => Graph.IsHighlandSource98 ? Graph.LayerReferences("route/mapfile.trk") :
            Graph.LayerReferences("combined").Select(r=>r with{RelativeFile=LinkSession98(r.Id,r.Layer)?"session/profile.trk":"route/mapfile.trk"}).ToArray();""")

edit("SurveyorTrackGraph20.cs", """        _bytes=(byte[])actualTrk.Clone();_original=(byte[])actualTrk.Clone();_session=session;
        var links=new SurveyorNativeRecords""", """        _bytes=(byte[])actualTrk.Clone();_original=(byte[])actualTrk.Clone();_session=session;
        if (HasHighlandTrackMarker98(_bytes))
        {
            if (session) throw new InvalidDataException("Highland HPT1 is the original route bank.");
            _highlandSource98 = AuthoredRouteData.Read(_bytes, SurveyorNativeTrack.HighlandTrackSha98);
            _highlandPoints98 = _highlandSource98.ReadHighlandSurveyorTrack98(_bytes).Points;
            _compositeChildren.UnionWith(_highlandSource98.CompositeParents.Keys);
            _linkHeader = _linkTail = _pointHeader = _pointTail = Array.Empty<byte>();
            return;
        }
        var links=new SurveyorNativeRecords""")

edit("SurveyorTrackGraph20.cs", """    private Model ReadCurrentModel98() => _readModel98 ??= Read(_bytes);""", """    private Model ReadCurrentModel98()
    {
        RequireLegacyTrackWriter98();
        return _readModel98 ??= Read(_bytes);
    }""")

edit("SurveyorTrackGraph20.cs", """{Owner();return Ports(Point(ReadCurrentModel98(),point)).Where(p=>p.Handle!=uint.MaxValue).Select(p=>(p.Slot,p.Handle,p.Group)).ToArray();}
public SurveyorNativeCoordinate PointPosition20(uint point){Owner();return SurveyorNativeCoordinate.Read(Point(ReadCurrentModel98(),point),24);}
public sbyte ReadJunctionBranch27(uint point){Owner();return unchecked((sbyte)Point(ReadCurrentModel98(),point)[60]);}""",
    """{
    Owner();
    return _highlandSource98 is { } highland ? HighlandPorts98(highland.Knots[point]) :
        Ports(Point(ReadCurrentModel98(),point)).Where(p=>p.Handle!=uint.MaxValue).Select(p=>(p.Slot,p.Handle,p.Group)).ToArray();
}
public SurveyorNativeCoordinate PointPosition20(uint point)
{
    Owner();
    return _highlandPoints98 is { } points ? points[point] : SurveyorNativeCoordinate.Read(Point(ReadCurrentModel98(),point),24);
}
public sbyte ReadJunctionBranch27(uint point)
{
    Owner();
    return _highlandSource98 is { } highland ? highland.Knots[point].SelectedBranch : unchecked((sbyte)Point(ReadCurrentModel98(),point)[60]);
}""")

edit("SurveyorTrackGraph20.cs", """    Owner();var model=ReadCurrentModel98();_=Link(model,selected);""", """    Owner();
    if (_highlandSource98 is { } highland) return HighlandAssembly98(highland, selected);
    var model=ReadCurrentModel98();_=Link(model,selected);""")

edit("SurveyorTrackGraph20.cs", """public IReadOnlyList<uint> PointDependencyHandles20(uint point)
{
    Owner();
    var model=ReadCurrentModel98();""", """public IReadOnlyList<uint> PointDependencyHandles20(uint point)
{
    Owner();
    if (_highlandSource98 is { } highland) return HighlandPointDependencies98(highland, point);
    var model=ReadCurrentModel98();""")

edit("SurveyorTrackGraph20.cs", """    return ReadLayer98(Link(ReadCurrentModel98(),handle));""", """    if (_highlandSource98 is { } highland)
    {
        _ = highland.SerializedLinks98[handle];
        return HighlandRouteLayer98;
    }
    return ReadLayer98(Link(ReadCurrentModel98(),handle));""")

edit("SurveyorTrackGraph20.cs", """    return ReadCurrentModel98().Links.TryGetValue(id, out var row) && DetachedLink98(row);""",
    """    if (_highlandSource98 is { } highland) return highland.SerializedLinks98.TryGetValue(id, out var source) && source.IsDetached98;
    return ReadCurrentModel98().Links.TryGetValue(id, out var row) && DetachedLink98(row);""")

edit("SurveyorTrackGraph20.cs", """    internal bool CanSplicePlainSpline12(uint first, uint second)
    {
        Owner();
        var model""", """    internal bool CanSplicePlainSpline12(uint first, uint second)
    {
        Owner();
        if (IsHighlandSource98) return false;
        var model""")

edit("SurveyorTrackGraph20.cs", """    internal static Func<uint, bool> PlainSpliceRetirementProof98(byte[] original, byte[] current)
    {
        var before""", """    internal static Func<uint, bool> PlainSpliceRetirementProof98(byte[] original, byte[] current)
    {
        if (VerifyUnchangedHighlandHistory98(original, current)) return _ => false;
        var before""")

edit("SurveyorTrackGraph.Split98.cs", """        // Null is an unproved successor. Otherwise report whether the""",
    """        if (VerifyUnchangedHighlandHistory98(original, current)) return (_, _) => null;
        // Null is an unproved successor. Otherwise report whether the""")

edit("SurveyorTrackGraph20.cs", """    private void MembershipTail()
    {
        static void Check""", """    private void MembershipTail()
    {
        RequireLegacyTrackWriter98();
        static void Check""")

edit("SurveyorTrackGraph20.cs", """    public IReadOnlyList<SurveyorLayerReference20> LayerReferences(string relativeFile)
    {
        var model""", """    public IReadOnlyList<SurveyorLayerReference20> LayerReferences(string relativeFile)
    {
        if (_highlandSource98 is { } highland)
            return highland.SerializedLinks98.Keys.OrderBy(id => id).Select(id => new SurveyorLayerReference20(relativeFile, id, HighlandRouteLayer98)).ToArray();
        var model""")

edit("SurveyorTrackGraph20.cs", """        var before=Read(actualOriginal);var after=Read(edited);Validate(after);var parents=Parents20(after);""",
    """        if (IsHighlandSource98) return;
        var before=Read(actualOriginal);var after=Read(edited);Validate(after);var parents=Parents20(after);""")

edit("SurveyorTrackGraph20.cs", """    public void BeginStroke(){Owner();if(InStroke)""",
    """    public void BeginStroke(){Owner();RequireLegacyTrackWriter98();if(InStroke)""")

edit("SurveyorTrackGraph20.cs", """    private void Restore(byte[] bytes)
    {
        var old=ReadCurrentModel98();""", """    private void Restore(byte[] bytes)
    {
        if (IsHighlandSource98)
        {
            if (!bytes.AsSpan().SequenceEqual(_bytes))
                throw new InvalidDataException("Highland track restore differs from its authenticated original bank.");
            return;
        }
        var old=ReadCurrentModel98();""")
