"""Admit the two pinned Highland LYR4 files and its exact empty TRC8 route bank."""

edit("SurveyorNativeLayers.cs",
    '''    private byte[] _bytes;
    public uint Version''',
    '''    private const string HighlandRouteLayersSha98 = "9747d09e910e3671ea1fb3bd027d9c11ba8e58cf52dde9f5ed2b146479f1553f";
    private const string HighlandSessionLayersSha98 = "ae989a0ed700c6ffa8bce92c663913bfcf64db582ade60270366044e68fe6b7d";
    private byte[] _bytes;
    public uint Version''')
edit("SurveyorNativeLayers.cs",
    '''        Version=NativeBytes.U32(_bytes,0);if(Version is not (1 or 2))throw new NotSupportedException("Unknown original layer version; retain file opaque.");''',
    '''        Version=NativeBytes.U32(_bytes,0);
        bool highland = Version == 4;
        if (highland && NativeBytes.Hash(_bytes) != (Bank == 1 ? HighlandRouteLayersSha98 : HighlandSessionLayersSha98))
            throw new InvalidDataException("Unknown Highland LYR4 bank.");
        if(Version is not (1 or 2 or 4))throw new NotSupportedException("Unknown original layer version; retain file opaque.");''')
edit("SurveyorNativeLayers.cs",
    '''        if(Version==2&&Bank==2)''',
    '''        if((Version==2||highland)&&Bank==2)''')
edit("SurveyorNativeLayers.cs",
    '''        if(p!=_bytes.Length)throw new InvalidDataException("Unconsumed original layer bytes.");''',
    '''        if (highland)
        {
            // The two exact source tails stay opaque. Their independent pins
            // authenticate the differing route and profile byte words.
            p = checked(p + 4);
        }
        if(p!=_bytes.Length)throw new InvalidDataException("Unconsumed original layer bytes.");''')
edit("SurveyorNativeLayers.cs",
    '''    public void SetFlags(byte slot,byte mask,bool enabled)
    {var r=''',
    '''    public void SetFlags(byte slot,byte mask,bool enabled)
    {RequireMutable98();var r=''')
edit("SurveyorNativeLayers.cs",
    '''    public void Rename(byte slot,byte[] nulTerminatedName)
    {
        if(nulTerminatedName''',
    '''    private void RequireMutable98()
    {
        if (Version == 4) throw new NotSupportedException("Highland layer edits require their original LYR4 writer.");
    }
    public void Rename(byte slot,byte[] nulTerminatedName)
    {
        RequireMutable98();
        if(nulTerminatedName''')
edit("SurveyorNativeRecords.cs",
    '''    public SurveyorNativeRecords(byte[] bytes,int offset=0,uint? prefix=null)
    {
        _bytes=(byte[])bytes.Clone();int p=offset;''',
    '''    private static readonly byte[] HighlandEmptyTrc98 = Convert.FromHexString(
        "080000000c000000ffffffff10000000ebceedfe080000000c000000ffffffff");
    internal bool IsHighlandEmptyTrc98 { get; }
    public SurveyorNativeRecords(byte[] bytes,int offset=0,uint? prefix=null)
    {
        _bytes=(byte[])bytes.Clone();int p=offset;
        if (offset == 0 && prefix is null && _bytes.AsSpan().SequenceEqual(HighlandEmptyTrc98))
        {
            IsHighlandEmptyTrc98 = true;
            ContainerOffset = 0;
            ContainerMember = 12;
            EndOffset = _bytes.Length;
            return;
        }''')
edit("SurveyorNativeRoute.cs",
    '''        if(Trains.EndOffset!=FileAt("route/mapfile.trc").Length)''',
    '''        if ((RouteLayers.Version == 4 || SessionLayers.Version == 4 || Trains.IsHighlandEmptyTrc98) &&
            (RouteId != new SurveyorNativeKuid(100184, 852338) || SessionId != new SurveyorNativeKuid(100185, 852338) ||
             RouteLayers.Version != 4 || SessionLayers.Version != 4 || !Trains.IsHighlandEmptyTrc98 || !Track.IsPartitioned))
            throw new InvalidDataException("Native Highland layers and empty route trains belong to the exact paired profile.");
        if(Trains.EndOffset!=FileAt("route/mapfile.trc").Length)''')
