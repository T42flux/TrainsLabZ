namespace TrainzLab.Engine;

/// <summary>The original TrainTimetableItem value fields. A timetable is only
/// installed by an actual authored rule owner; normal Train construction leaves
/// its timetable null. Modes are source MODE_INDUSTRY=1/MODE_TRACKMARK=2.</summary>
public sealed class InProcessTrainTimetableItem83
{
    public int Mode {get;set;}
    public string DestinationName {get;set;}="";
    public string TrackName {get;set;}="";
    public string? CommandKuid {get;set;}
    public float ArrivalTime {get;set;}
    public float DepartureTime {get;set;}
    public bool MsgLateSent {get;set;}
    public bool MsgEarlySent {get;set;}
    public bool ArrivedAtDestination {get;set;}
    public bool ArrivedLate {get;set;}
    public bool DepartEarly {get;set;}
    public bool DepartOnTime {get;set;}
    public bool ArriveEarly {get;set;}
}

/// <summary>Typed ScheduleRule_TrainTimetable interface state. This is not a
/// default timetable or captured replay. The actual source rule owns the list,
/// index, completion and scenery count and supplies their current values.</summary>
public sealed class InProcessTrainTimetable83
{
    public const string SourceBodySha256="2bca6c94081e4980ded511577e26a230843a46b6d646a5a11782d0b470d1491d";
    public required string SourceOwnerKey {get;init;}
    public required uint Manager {get;init;}
    public required string SourceVehicle {get;init;}
    public InProcessTrainTimetableItem83[] Schedule {get;set;}=[];
    public int CurrentIndex {get;set;}
    public bool Complete {get;set;}
    public int InScenery {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool StopPending98 {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ScheduleMonitorOwner98? RetainedOwner98 {get;set;}
    internal ScheduleMonitorOwner98? MonitorOwner98 {get;set;}

    internal InProcessTrainTimetable83 CaptureRetainedOwner98()
    {
        var captured = (InProcessTrainTimetable83)MemberwiseClone();
        captured.RetainedOwner98 = MonitorOwner98 ?? throw new InvalidDataException("Timetable monitor lost its admitted binding.");
        return captured;
    }    public InProcessTrainTimetableItem83? Current=>Complete||CurrentIndex>=Schedule.Length?null:Schedule[CurrentIndex];
    public IReadOnlyList<InProcessTrainTimetableItem83> GetCurrentTimetable(int hintMaxDesired)=>Schedule;
    public bool ArrivedAtDestination=>Schedule[CurrentIndex].ArrivedAtDestination;
    public bool IsLate=>Schedule[CurrentIndex].MsgLateSent;
    public bool IsAtDestination=>InScenery>0;
}
