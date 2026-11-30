using System;
using System.IO;
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Supported original dispatcher keys. Visible option defaults/ranges
/// are backed by original30501:1022 SurveyorSettings.gs; DisableUndo remains a
/// separate backend/migration key, not an invented row in the mobile page.</summary>
public sealed record SurveyorPreferenceValues93(bool RandomlyRotateNewObjects=false,bool FixedTrackVertexHeight=false,bool DisableUndo=false,
    bool DefaultToLastUsedAssets=false,bool LimitContextualInformation=false,uint? LastSceneryContent=null,uint? LastSceneryPackedUser=null,
    uint? LastTrackContent=null,uint? LastTrackPackedUser=null,uint? LastGroundContent=null,uint? LastGroundPackedUser=null,
    bool SplinePointRotation=SurveyorEditorSettings93.DefaultSplinePointRotation,int SplineEditingDetail=SurveyorEditorSettings93.DefaultSplineDetail,
    int AutosaveIntervalMinutes=SurveyorEditorSettings93.DefaultAutosaveMinutes,bool ShowCompass=SurveyorEditorSettings93.DefaultShowCompass,
    int CompassSpeed=SurveyorEditorSettings93.DefaultCompassSpeed,bool ThumbstickNavigation=false,bool AutomaticJunctionPlacement=SurveyorEditorSettings93.DefaultAutomaticJunctionPlacement,
    uint? LastScenerySplineContent=null,uint? LastScenerySplinePackedUser=null,
    uint? LastTrackObjectContent=null,uint? LastTrackObjectPackedUser=null,
    uint? LastTrainContent=null,uint? LastTrainPackedUser=null,
    uint? LastTrackmarkContent=null,uint? LastTrackmarkPackedUser=null)
{
    // Native Surveyor's independent display-option section. Null retains the
    // normal constructor defaults in existing portable preferences files.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ushort? MiniMapDisplayMask98 { get; init; }
    internal const ushort MiniMapDisplayMaskAll98 = (1 << 11) - 1;
}
public sealed partial class SurveyorPreferences93
{
    private sealed record Document(string Schema,SurveyorPreferenceValues93 Values);
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly string _path;
    private SurveyorPreferenceValues93 _values;
    public SurveyorPreferenceValues93 Values=>_values;
    internal string? PersistenceError98 { get; private init; }
    internal static SurveyorPreferences93 LoadForEditor98(string path)
    {
        try { return Load(path); }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        { return new(path,new()){PersistenceError98=error.Message}; }
    }
    public SurveyorPreferenceValues93 BeginEdit()=>_values with{};
    private SurveyorPreferences93(string path,SurveyorPreferenceValues93 values){_path=path;_values=values;}
    private static void NoLinks(string path)
    {
        for(var info=new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(path))!);info is not null;info=info.Parent)
            if(info.Exists&&(info.Attributes&FileAttributes.ReparsePoint)!=0&&!AppLinkPolicy95.OsManaged(info))throw new IOException("Surveyor preferences cannot traverse links.");
        if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Surveyor preferences cannot replace a linked file.");
    }
    public static SurveyorPreferences93 Load(string path)
    {
        path=Path.GetFullPath(path);NoLinks(path);
        byte[] bytes;
        try
        {
            using var stream=File.OpenRead(path);
            long length=stream.Length;
            if(length>65536)throw new InvalidDataException("Oversized Surveyor preferences.");
            bytes=new byte[(int)length];
            stream.ReadExactly(bytes);
            if(stream.ReadByte()!=-1)throw new IOException("Surveyor preferences changed during read.");
        }
        catch(Exception error) when(error is FileNotFoundException or DirectoryNotFoundException)
        {return new(path,new());}
        var document=JsonSerializer.Deserialize<Document>(bytes)??throw new InvalidDataException("Missing preferences.");
        if(document.Schema!="trainslabz-surveyor-preferences/1"||document.Values is null)throw new InvalidDataException("Unknown Surveyor preferences; preserve the file.");
        try{Validate(document.Values);}catch(ArgumentException error){throw new InvalidDataException("Stored Surveyor preferences contain an invalid original option range or incomplete asset identity; preserve the file.",error);}
        return new(path,document.Values);
    }
    private static void Validate(SurveyorPreferenceValues93 draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if(draft.MiniMapDisplayMask98 is > SurveyorPreferenceValues93.MiniMapDisplayMaskAll98)
            throw new ArgumentOutOfRangeException(nameof(draft.MiniMapDisplayMask98),"Unknown Surveyor Mini Map display option bits.");
        if(draft.CompassSpeed<SurveyorEditorSettings93.MinimumCompassSpeed||draft.CompassSpeed>SurveyorEditorSettings93.MaximumCompassSpeed||draft.CompassSpeed%SurveyorEditorSettings93.CompassSpeedStep!=0)throw new ArgumentOutOfRangeException(nameof(draft.CompassSpeed),"Original compass speed is0..100,step10.");
        _=SurveyorEditorSettings93.SplineDetailLabel(draft.SplineEditingDetail);SurveyorAutosave93.ValidateInterval(draft.AutosaveIntervalMinutes);
        if(draft.LastSceneryContent.HasValue!=draft.LastSceneryPackedUser.HasValue||draft.LastTrackContent.HasValue!=draft.LastTrackPackedUser.HasValue||draft.LastGroundContent.HasValue!=draft.LastGroundPackedUser.HasValue||
            draft.LastScenerySplineContent.HasValue!=draft.LastScenerySplinePackedUser.HasValue||
            draft.LastTrackObjectContent.HasValue!=draft.LastTrackObjectPackedUser.HasValue||
            draft.LastTrackmarkContent.HasValue!=draft.LastTrackmarkPackedUser.HasValue||
            draft.LastTrainContent.HasValue!=draft.LastTrainPackedUser.HasValue)throw new ArgumentException("Last-used assets need their complete original KUID pairs.");
    }
    // Cancel discards the immutable BeginEdit draft. Only Apply changes behavior.
    public void Apply(SurveyorPreferenceValues93 draft)
    {
        if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Preferences require their editor owner thread.");
        if(PersistenceError98 is not null)throw new InvalidOperationException(PersistenceError98);
        Validate(draft);
        NoLinks(_path);Directory.CreateDirectory(Path.GetDirectoryName(_path)!);NoLinks(_path);
        byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(new Document("trainslabz-surveyor-preferences/1",draft));
        string stage=_path+"."+Guid.NewGuid().ToString("N")+".tmp";
        using(var stream=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(bytes);stream.Flush(true);}
        if(!File.ReadAllBytes(stage).AsSpan().SequenceEqual(bytes))throw new IOException("Preference staging readback differs.");
        File.Move(stage,_path,true);_values=draft with{};
    }
}
