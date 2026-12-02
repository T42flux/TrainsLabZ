using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed record SurveyorRecoveryContext93(string RouteId,string SessionId,string SourceSha256,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? ClassicLocalSessionId98=null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Key=>SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(
        ClassicLocalSessionId98 is { } id ? new[]{RouteId,SessionId,SourceSha256,id} : new[]{RouteId,SessionId,SourceSha256}));
    public void Require(SurveyorAuthoringDocument93 document)
    {if(document.RouteId!=RouteId||document.SessionId!=SessionId||document.SourceSha256!=SourceSha256||
        document.ClassicLocalSessionId98!=ClassicLocalSessionId98)throw new InvalidDataException("Recovery belongs to a different route or session.");}
}
public sealed record SurveyorRecoveryMetadata93(string Schema,SurveyorRecoveryContext93 Context,string FingerprintHash,DateTimeOffset Utc);
public sealed record SurveyorRecoveryRow93(string Path,DateTimeOffset Utc,string? Error);
public readonly record struct SurveyorRecoveryState93(bool Dirty,string FingerprintHash);

/// <summary>Owner-thread monotonic idle scheduler, not a timer/worker or simulated
/// world clock. Original GS option is minutes15..120/15,120=disabled. Recovery
/// writes never acknowledge a manual save and never overwrite/delete user work.</summary>
public sealed class SurveyorAutosave93
{
    public const string MetadataFile="autosave93.json";
    public const int MaximumRecoveryDirectories=3; // Explicit port disk-safety policy, NOT a recovered native retention rule.
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly SurveyorRecoveryContext93 _context;
    private readonly string _root;
    private readonly string? _legacyRoot;
    private double _due,_lastClock;
    private int _interval=-1;
    private long _manualGeneration=-1;
    private string? _lastRecoveryFingerprint;
    private bool _busy,_paused;
    public string Status {get;private set;}="";
    public string? LastRecoveryPath {get;private set;}
    public bool Paused=>_paused;
    public long StatusRevision {get;private set;}
    public SurveyorAutosave93(string root, SurveyorRecoveryContext93 context)
        : this(root, context, null) { }

    public SurveyorAutosave93(string root, SurveyorRecoveryContext93 context, string? legacyRoot)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(context.RouteId) || string.IsNullOrWhiteSpace(context.SessionId) ||
            context.SourceSha256 is not { Length: 64 })
            throw new ArgumentException("Exact recovery source context required.");
        _context = context;
        _root = Path.Combine(Path.GetFullPath(root), context.Key);
        _legacyRoot = legacyRoot is null ? null : Path.Combine(Path.GetFullPath(legacyRoot), context.Key);
    }

    private IEnumerable<string> RecoveryDirectories()
    {
        foreach (string? root in new[] { _root, _legacyRoot })
        {
            if (!Directory.Exists(root)) continue;
            NoLinks(root);
            foreach (string path in Directory.EnumerateDirectories(root, "auto-*", SearchOption.TopDirectoryOnly))
                yield return path;
        }
    }
    private void Thread(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Autosave requires its editor owner thread.");}
    private void Say(string status){if(Status==status)return;Status=status;StatusRevision++;}
    public void ObserveVerifiedRecovery93(string path,string fingerprint)
    {Thread();_lastRecoveryFingerprint=fingerprint;LastRecoveryPath=Path.GetFullPath(path);}
    public void Retry(){Thread();_paused=false;Say("Autosave will retry at the next safe idle boundary.");}
    public void Tick(double monotonicSeconds,int intervalMinutes,long manualGeneration,bool eligible,
        Func<SurveyorRecoveryState93> capture,Action<string,SurveyorRecoveryMetadata93> saveRecovery)
    {
        Thread();if(_busy)return;if(!double.IsFinite(monotonicSeconds)||monotonicSeconds<0||monotonicSeconds<_lastClock)throw new ArgumentOutOfRangeException(nameof(monotonicSeconds));
        ValidateInterval(intervalMinutes);_lastClock=monotonicSeconds;
        bool intervalChanged=intervalMinutes!=_interval;
        if(intervalMinutes!=_interval||manualGeneration!=_manualGeneration)
        {_interval=intervalMinutes;_manualGeneration=manualGeneration;_due=monotonicSeconds+intervalMinutes*60d;}
        if(intervalChanged){_paused=false;Say(intervalMinutes==120?"Autosave disabled.":"Autosave interval: "+intervalMinutes+" min; waiting for changed unsaved work.");}
        if(intervalMinutes==120){Say("Autosave disabled.");return;}
        if(_paused||_busy||monotonicSeconds<_due)return;
        if(!eligible){Say("Autosave waiting for a safe idle editor boundary.");return;}
        _busy=true;
        try
        {
            var state=capture();
            if (!state.Dirty || HasCurrentRecovery93(state.FingerprintHash))
            {_due=monotonicSeconds+intervalMinutes*60d;Say("Autosave: no changed unsaved work.");return;}
            NoLinks(_root);Directory.CreateDirectory(_root);NoLinks(_root);
            if(RecoveryDirectories().Take(MaximumRecoveryDirectories).Count()>=MaximumRecoveryDirectories)
            {Pause("Autosave recovery limit reached; preserve/review existing recoveries and save a manual copy. No recovery was deleted.");return;}
            var utc=DateTimeOffset.UtcNow;string destination=Path.Combine(_root,"auto-"+utc.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N"));
            var metadata=new SurveyorRecoveryMetadata93("trainslabz-surveyor-autosave/1",_context,state.FingerprintHash,utc);
            saveRecovery(destination,metadata);
            // Validate the committed recovery cohort, not just a callback result.
            var actual=ValidateRecovery(destination,_context);
            if(actual.FingerprintHash!=state.FingerprintHash)throw new InvalidDataException("Committed recovery fingerprint differs from the captured editor state.");
            _lastRecoveryFingerprint=state.FingerprintHash;LastRecoveryPath=destination;_due=monotonicSeconds+intervalMinutes*60d;Say("Autosave recovery written: "+destination);
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or NotSupportedException or ArgumentException or JsonException)
        {Pause("Autosave failed; unsaved work remains dirty: "+error.Message);}
        finally{_busy=false;}
    }
    private bool HasCurrentRecovery93(string fingerprint)
    {
        if (fingerprint != _lastRecoveryFingerprint || LastRecoveryPath is not { } path) return false;
        try
        {
            if (Directory.Exists(path) && ValidateRecovery(path,_context).FingerprintHash == fingerprint)
                return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or ArgumentException)
        {
            DebugLog.Add(DebugSeverity.Warning,"surveyor-autosave","Previous recovery could not be verified: " + error.Message);
        }
        _lastRecoveryFingerprint=null;
        LastRecoveryPath=null;
        return false;
    }

    private void Pause(string message){_paused=true;Say(message);}
    public IReadOnlyList<SurveyorRecoveryRow93> ListRecoveries()
    {
        Thread();var rows=new List<SurveyorRecoveryRow93>();
        foreach(string path in RecoveryDirectories().Take(64))
            try
            {
                var metadata=ReadMetadata(path);
                if(metadata.Context!=_context)throw new InvalidDataException("Recovery context mismatch.");
                _context.Require(SurveyorAuthoringStore93.PreflightRecovery98(path));
                rows.Add(new(path,metadata.Utc,null));
            }
            catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or ArgumentException)
            {rows.Add(new(path,DateTimeOffset.MinValue,error.Message));}
        return rows.OrderByDescending(r=>r.Utc).ThenBy(r=>r.Path,StringComparer.Ordinal).ToArray();
    }
    public string RequireRecoveryForOpen(string path)
    {
        Thread();string full=Path.GetFullPath(path),parent=Path.GetDirectoryName(full)!;
        if (!parent.Equals(_root, StringComparison.OrdinalIgnoreCase) &&
            !parent.Equals(_legacyRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a recovery belonging to this editor source.");
        _=ValidateRecovery(full,_context);return full;
    }
    public static void ValidateInterval(int minutes)
    {if(minutes<15||minutes>120||minutes%15!=0)throw new ArgumentOutOfRangeException(nameof(minutes),"Original autosave range is15..120minutes, step15;120is disabled.");}
    public static string Fingerprint(string sourceFingerprint)=>SurveyorAuthoring93.Hash(Encoding.UTF8.GetBytes(sourceFingerprint));
    public static void WriteMetadata(string envelopeStage,SurveyorRecoveryMetadata93 metadata)
    {
        ValidateMetadata(metadata);NoLinks(envelopeStage);string path=Path.Combine(envelopeStage,MetadataFile);byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(metadata);
        using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);file.Write(bytes);file.Flush(true);
    }
    public static SurveyorRecoveryMetadata93 ReadMetadata(string envelope)
    {
        NoLinks(envelope);string path=Path.Combine(envelope,MetadataFile);NoLinks(path);
        if(new FileInfo(path).Length>16384)throw new InvalidDataException("Recovery metadata exceeds bounded extent.");
        var metadata=JsonSerializer.Deserialize<SurveyorRecoveryMetadata93>(File.ReadAllBytes(path))??throw new InvalidDataException("Missing recovery metadata.");ValidateMetadata(metadata);return metadata;
    }
    public static SurveyorRecoveryMetadata93 ValidateRecovery(string envelope,SurveyorRecoveryContext93 expected)
    {
        var metadata=ReadMetadata(envelope);if(metadata.Context!=expected)throw new InvalidDataException("Recovery source context differs.");
        expected.Require(SurveyorAuthoringStore93.Open(envelope));return metadata;
    }
    private static void ValidateMetadata(SurveyorRecoveryMetadata93 metadata)
    {
        if(metadata.Schema!="trainslabz-surveyor-autosave/1"||metadata.Context is null||string.IsNullOrWhiteSpace(metadata.Context.RouteId)||string.IsNullOrWhiteSpace(metadata.Context.SessionId)||metadata.Context.SourceSha256 is not{Length:64}||metadata.Context.SourceSha256.Any(c=>!Uri.IsHexDigit(c))||metadata.FingerprintHash is not{Length:64}||metadata.FingerprintHash.Any(c=>!Uri.IsHexDigit(c))||metadata.Utc.Offset!=TimeSpan.Zero)
            throw new InvalidDataException("Invalid recovery metadata/schema/source.");
    }
    private static void NoLinks(string path)
    {
        for(var info=new DirectoryInfo(Path.GetFullPath(path));info is not null;info=info.Parent)
            if(info.Exists&&(info.Attributes&FileAttributes.ReparsePoint)!=0&&!AppLinkPolicy95.OsManaged(info))throw new IOException("Recovery storage cannot traverse linked directories.");
        if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Recovery storage cannot follow a linked file.");
    }
}
