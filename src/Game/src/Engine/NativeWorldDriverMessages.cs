namespace TrainzLab.Engine;

/// <summary>Original World42dcb4 formatting inputs, before its DriverMode
/// observer3d56a4 receives text. Pending delivery is an explicit desktop
/// thread-boundary adapter; it is not a native GSL posted-message route.</summary>
public sealed class NativeWorldDriverMessages
{
    private const string LocalDecoupleFormat = "$train_fmt_msg_consist_decoupled";
    private const string MissingLeverFormat = "$msg_driverspec_worldstate_dest_check_3";
    private const string MissingLeverAfterFormat = "$msg_driverspec_worldstate_dest_check_3a";

    public sealed record Event(string FormatKey,uint ConsistId,uint FormattingFlag)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public uint? SecondConsistId { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? JunctionName98 { get; init; }
    }
    private readonly Queue<Event> pending=new();
    public int Posted {get;private set;}
    public int ReadyCount=>pending.Count;
    public NativeDriverMessageHistory History {get;}=new();
    public IReadOnlyList<Event> Capture()=>pending.ToArray();
    public void Post(string formatKey,uint consistId,uint formattingFlag=1)
    {
        Post(new Event(formatKey,consistId,formattingFlag));
    }
    internal void PostLocalDecouple(uint peerConsistId, uint selectedConsistId)
        => Post(new Event(LocalDecoupleFormat, peerConsistId, 1) { SecondConsistId = selectedConsistId });

    internal void PostMissingNavigationLever98(uint consistId, string? previousJunctionName)
        => Post(new Event(previousJunctionName is null ? MissingLeverFormat : MissingLeverAfterFormat, consistId, 1)
            { JunctionName98 = previousJunctionName });

    private void Post(Event entry)
    {
        Validate(entry);
        pending.Enqueue(entry);
        Posted++;
    }
    public bool TryTakeReady(out Event? entry)=>pending.TryDequeue(out entry);
    public void Restore(IReadOnlyList<Event> saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        foreach(var entry in saved)Validate(entry);
        pending.Clear();foreach(var entry in saved)pending.Enqueue(entry);
    }
    public static void Validate(Event entry)
    {
        if(entry is null||string.IsNullOrEmpty(entry.FormatKey)||entry.FormatKey.Contains('\0')||entry.FormattingFlag!=1||
           (entry.FormatKey==LocalDecoupleFormat)!=entry.SecondConsistId.HasValue ||
           (entry.FormatKey==MissingLeverAfterFormat)!=(entry.JunctionName98 is not null) ||
           (entry.JunctionName98?.Contains('\0') ?? false))
            throw new InvalidDataException("Invalid saved original driver-message formatting inputs.");
    }
    public void Retire()=>pending.Clear();
}
