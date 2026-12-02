using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public enum SurveyorScope93 { Route, Session }
public enum SurveyorNavigationIcon93 { Forward, Left, Right, Stop, Turnaround, Load, Unload, Couple, Decouple }
/// <summary>DerailLevel: null = Default (player's own Settings choice); 0 None,
/// 1 Arcade, 2 Realistic (original startupoptions.derailtype levels). Omitted
/// from JSON when null so earlier authoring documents encode unchanged.</summary>
public sealed record SurveyorEnvironment93(double Hours,int RateIndex,int WeatherKind,int WeatherMode,string? IsoDate=null,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? DerailLevel=null,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] float[][]? LightingKeys97f11=null,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] float[]? WaterColour97f11=null,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? SkyAsset97f11=null,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? WaterAsset97f11=null,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] float? Precipitation97f11=null,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] float? WindStrength97f11=null,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] float? SnowLine97f11=null)
{
    public static readonly string[] DerailNames={"Default (player setting)","None","Arcade","Realistic"};
    public void Validate()
    {
        if(!double.IsFinite(Hours)||Hours<0||Hours>=24||RateIndex<0||RateIndex>14||WeatherKind<0||WeatherKind>7||WeatherMode<0||WeatherMode>2)
            throw new ArgumentOutOfRangeException(nameof(Hours),"Invalid source clock/weather value.");
        if(DerailLevel is <0 or >2)throw new ArgumentOutOfRangeException(nameof(DerailLevel),"Derailment type must be Default, None, Arcade or Realistic.");
        if (Precipitation97f11 is { } rain && (!float.IsFinite(rain) || rain is < 0 or > 1))
            throw new ArgumentOutOfRangeException(nameof(Precipitation97f11));
        if (WindStrength97f11 is { } wind && (!float.IsFinite(wind) || wind is < 0 or > 1))
            throw new ArgumentOutOfRangeException(nameof(WindStrength97f11));
        if (SnowLine97f11 is { } snow && (!float.IsFinite(snow) || snow is < -3000 or > 3000))
            throw new ArgumentOutOfRangeException(nameof(SnowLine97f11));
        if (LightingKeys97f11 is { } keys && !SurveyorLighting97f11.Valid(keys))
            throw new InvalidDataException("Invalid diurnal lighting keys.");
        if (WaterColour97f11 is { } water && (water.Length != 3 || water.Any(v => !float.IsFinite(v) || v is < 0 or > 1)))
            throw new InvalidDataException("Invalid water colour.");
        if(IsoDate is not null&&(!DateOnly.TryParseExact(IsoDate,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out _)))
            throw new ArgumentException("Use an ISO calendar date.");
    }
}
public sealed record SurveyorProperties93(string Name,string Description);
// SourceKey is the exact source rules-array ordinal, NOT a fabricated native rule ID.
public sealed record SurveyorRule93(string SourceKey,string Script,string Kuid,JsonElement Instance,int SourceOffset=-1,int? SourceRecordId=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? SessionDisplayLabel98=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Dictionary<string,string>? NavigationSessionStrings98=null);
public sealed record SurveyorNavigationMarker93(string Id,string ObjectiveId,string RuleId,
    SurveyorNavigationIcon93 Icon,double X,double Y,double Z,string TargetEntityId,string CompletionAssociation,bool Enabled=true);
public sealed record SurveyorAuthoringDocument93(string Schema,string RouteId,string SessionId,string SourceSha256,
    SurveyorProperties93 RouteProperties,SurveyorProperties93 SessionProperties,
    SurveyorEnvironment93? RouteEnvironment,SurveyorEnvironment93? SessionEnvironment,
    SurveyorRule93[] Rules,SurveyorNavigationMarker93[] Markers,SurveyorRuleGraph93? RuleGraph=null,TrainAuthoring.NativeTrainAuthoringSave93? TrainAuthoring93=null,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] JsonElement? ToolExtras97f11=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? MessagePopupText98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    SurveyorDirectStockJunctionRetirement98[]? StockJunctionRetirements98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    SurveyorProfileJunctionEdit98[]? ProfileJunctions98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    SurveyorStockJunctionMove98[]? StockJunctionMoves98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    SurveyorHighlandJunctionEdits98? HighlandJunctions98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    SurveyorHighlandRosterEdits98? HighlandRoster98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    TrainzLab.Assets.SurveyorHighlandEndpointMove98[]? HighlandEndpoints98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    bool? HighlandEditorSessionScope98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    string? ClassicLocalSessionId98=null);

/// <summary>Single-thread, copy-on-write authoring state. Unknown rule properties
/// remain intact; preview state is deliberately absent from the persistent DTO.
/// Native geometry/history remains owned by SurveyorEditorSession.</summary>
public sealed partial class SurveyorAuthoring93
{
    public const string Schema="trainslabz-surveyor-authoring/1";
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly bool _allowRoute,_allowSession;
    private SurveyorAuthoringDocument93 _document;
    private SurveyorEnvironment93? _preview;
    private SurveyorScope93? _previewScope;
    private byte[] _saved;
    private readonly List<(byte[] Before,byte[] After)> _history=new();
    private int _cursor;
    private HashSet<string>? _canonicalTargets93;
    private Dictionary<string,SessionNavigationLocation93>? _canonicalTargetLocations93;
    public event Action? BeforeChange;
    public event Action<byte[],byte[],string>? Changed;
    public long Revision {get;private set;}
    public long EnvironmentRevision {get;private set;}
    public bool PreviewActive=>_previewScope.HasValue;
    public bool HasUnsavedChanges=>!Encode().AsSpan().SequenceEqual(_saved);
    public bool CanUndo=>_cursor>0;
    public bool CanRedo=>_cursor<_history.Count;
    public bool GlobalHistoryAttached {get;internal set;}
    internal SurveyorEnvironment93? CommittedEnvironment98=>_document.SessionEnvironment??_document.RouteEnvironment;
    public SurveyorEnvironment93? EffectiveEnvironment=>_preview??CommittedEnvironment98;
    public SurveyorAuthoringDocument93 Snapshot()=>Decode(Encode());
    public static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    [JsonSourceGenerationOptions(GenerationMode=JsonSourceGenerationMode.Metadata,WriteIndented=true,UseStringEnumConverter=true)]
    [JsonSerializable(typeof(SurveyorAuthoringDocument93))]
    private sealed partial class AuthoringJson98 : JsonSerializerContext;

    internal static readonly JsonSerializerOptions Json=AuthoringJson98.Default.Options;
    public byte[] Encode(){Thread();return JsonSerializer.SerializeToUtf8Bytes(_document,Json);}

    private SurveyorAuthoringDocument93? _fingerprintDocument97f11;
    private string _fingerprint97f11 = "";
    internal string Fingerprint97f11()
    {
        Thread();
        // A committed edit, rollback, or replay replaces the document. The
        // identity check also covers the synchronous Changed callback before
        // the authoring revision counter advances.
        if (!ReferenceEquals(_fingerprintDocument97f11, _document))
        {
            _fingerprint97f11 = Hash(Encode());
            _fingerprintDocument97f11 = _document;
        }
        return _fingerprint97f11;
    }
    public static SurveyorAuthoringDocument93 Decode(byte[] bytes)
    {
        if(bytes.Length>8*1024*1024)throw new InvalidDataException("Authoring document exceeds bounded extent.");
        var value=JsonSerializer.Deserialize<SurveyorAuthoringDocument93>(bytes,Json)??throw new InvalidDataException("Missing authoring document.");
        Validate(value);return value;
    }
    public SurveyorAuthoring93(SurveyorAuthoringDocument93 document,bool allowRoute,bool allowSession)
    {
        Validate(document);_document=Decode(JsonSerializer.SerializeToUtf8Bytes(document,Json));
        _allowRoute=allowRoute;_allowSession=allowSession;_saved=Encode();
    }
    public static SurveyorAuthoringDocument93 FromSource(string routeId,string profileId,string sourceSha256,
        string routeName,string profileName,JsonElement source)
    {
        var rules=new List<SurveyorRule93>();
        if(source.TryGetProperty("semantics",out var semantics)&&semantics.TryGetProperty("rules",out var rows))
        {
            int ordinal=0;foreach(var rule in rows.EnumerateArray())
            {
                string script=rule.TryGetProperty("script",out var s)?s.GetString()??"":"";
                if (script.Length == 0 && HighlandRetainedSessionRules98.Matches(routeId, profileId, sourceSha256))
                    script = rule.GetProperty("scriptClass").GetString() ?? throw new InvalidDataException("Missing original Highland rule class.");
                string kuid=rule.TryGetProperty("kuid",out var k)?k.GetString()??"":"";
                if(!rule.TryGetProperty("instance",out var instance)||instance.ValueKind!=JsonValueKind.Object)
                    throw new InvalidDataException("Source rule has no editable properties object; retain its source rather than dropping it.");
                rules.Add(new("rules/"+ordinal++,script,kuid,instance.Clone(),rule.TryGetProperty("offset",out var offset)?offset.GetInt32():-1,rule.TryGetProperty("recordId",out var recordId)&&recordId.ValueKind==JsonValueKind.Number?recordId.GetInt32():null));
            }
        }
        return new(Schema,routeId,profileId,sourceSha256,new(routeName,""),new(profileName,""),null,null,rules.ToArray(),Array.Empty<SurveyorNavigationMarker93>());
    }
    private void Thread(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Authoring requires its editor owner thread.");}
    private void Permit(SurveyorScope93 scope)
    {Thread();if(!Enum.IsDefined(scope)||(scope==SurveyorScope93.Route?!_allowRoute:!_allowSession))throw new InvalidOperationException("Editor does not own that bank.");}
    internal JsonElement? ToolExtras97f11 => _document.ToolExtras97f11;

    internal void CommitEditorTools97f11(JsonElement tools, SurveyorProperties93? routeProperties,
        SurveyorProperties93? sessionProperties = null)
    {
        if (routeProperties is not null) Permit(SurveyorScope93.Route);
        else Permit(_allowRoute ? SurveyorScope93.Route : SurveyorScope93.Session);
        if (sessionProperties is not null) Permit(SurveyorScope93.Session);
        Commit(_document with
        {
            ToolExtras97f11 = tools,
            RouteProperties = routeProperties ?? _document.RouteProperties,
            SessionProperties = sessionProperties ?? _document.SessionProperties
        }, routeProperties is null ? "Edit Surveyor tools" : "Edit route properties");
    }

    private void Commit(SurveyorAuthoringDocument93 next,string label)
    {
        Thread();if(PreviewActive)throw new InvalidOperationException("Apply or cancel the environment preview first.");
        Validate(next);byte[] before=Encode(),after=JsonSerializer.SerializeToUtf8Bytes(next,Json);
        if(before.AsSpan().SequenceEqual(after))return;
        bool environmentChanged=next.RouteEnvironment!=_document.RouteEnvironment||next.SessionEnvironment!=_document.SessionEnvironment;
        BeforeChange?.Invoke();_document=Decode(after);
        try{Changed?.Invoke(before,after,label);}
        catch{_document=Decode(before);throw;}
        if(_cursor<_history.Count)_history.RemoveRange(_cursor,_history.Count-_cursor);
        _history.Add((before,after));_cursor++;if(_history.Count>64){_history.RemoveAt(0);_cursor--;}
        Revision++;if(environmentChanged)EnvironmentRevision++;
    }
    public void SetProperties(SurveyorScope93 scope,SurveyorProperties93 value)
    {Permit(scope);Commit(scope==SurveyorScope93.Route?_document with{RouteProperties=value}:_document with{SessionProperties=value},"Edit "+scope+" properties");}
    public void SetRuleProperty(string sourceKey,string property,JsonElement value)
    {
        Permit(SurveyorScope93.Session);var rules=Snapshot().Rules;int index=Array.FindIndex(rules,r=>r.SourceKey==sourceKey);
        if(index<0)throw new KeyNotFoundException("Select an actual source rule.");
        var rule=rules[index];if(!rule.Instance.TryGetProperty(property,out var original))throw new KeyNotFoundException("Only existing source properties can be edited.");
        if(property.StartsWith("__",StringComparison.Ordinal))throw new InvalidOperationException("Serialized format metadata is not an editable rule property.");
        // Source chump numeric properties are commonly encoded as one-element
        // arrays. Accept a typed scalar from a control but retain the wire shape.
        if(original.ValueKind==JsonValueKind.Array&&original.GetArrayLength()==1&&value.ValueKind!=JsonValueKind.Array)
            value=JsonSerializer.SerializeToElement(new[]{value});
        ValidatePropertyShape(original,value);
        var properties=rule.Instance.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.Clone(),StringComparer.Ordinal);properties[property]=value.Clone();
        rules[index]=rule with{Instance=JsonSerializer.SerializeToElement(properties)};
        if (HighlandRetainedSessionRules98.Applies(_document))
            HighlandRetainedSessionRules98.Validate(rule, rules[index]);
        Commit(_document with{Rules=rules},"Edit source rule property");
    }
    private static void ValidatePropertyShape(JsonElement original,JsonElement value)
    {
        if(original.ValueKind is JsonValueKind.True or JsonValueKind.False&&value.ValueKind is JsonValueKind.True or JsonValueKind.False)return;
        if(original.ValueKind!=value.ValueKind)throw new NotSupportedException("Keep the original source property type.");
        if(original.ValueKind==JsonValueKind.Array)
        {
            if(original.GetArrayLength()!=value.GetArrayLength())throw new NotSupportedException("Keep the original typed property extent.");
            for(int i=0;i<original.GetArrayLength();i++)ValidatePropertyShape(original[i],value[i]);return;
        }
        if(original.ValueKind==JsonValueKind.Number)
        {if(!value.TryGetDouble(out var number)||!double.IsFinite(number)||original.TryGetInt64(out _)&&!value.TryGetInt64(out _))throw new ArgumentException("Retain a finite number and the original integer type.");return;}
        if(original.ValueKind==JsonValueKind.String)return;
        if(original.ValueKind==JsonValueKind.Null)return;
        if(original.ValueKind==JsonValueKind.Object)
        {
            var before=original.EnumerateObject().ToArray();var after=value.EnumerateObject().ToArray();
            if(!before.Select(p=>p.Name).SequenceEqual(after.Select(p=>p.Name)))throw new NotSupportedException("Keep original nested property membership/order; opaque fields cannot disappear.");
            for(int i=0;i<before.Length;i++)
                if(before[i].Name.StartsWith("__",StringComparison.Ordinal))
                {if(JsonSerializer.Serialize(before[i].Value)!=JsonSerializer.Serialize(after[i].Value))throw new InvalidOperationException("Nested source-format metadata is read-only.");}
                else ValidatePropertyShape(before[i].Value,after[i].Value);
            return;
        }
        throw new NotSupportedException("Unknown source property type remains read-only.");
    }
    public void SetRulePropertyPath93(string sourceKey,IReadOnlyList<string> path,JsonElement value)
    {
        Permit(SurveyorScope93.Session);if(path is null||path.Count==0||path.Count>32||path.Any(p=>string.IsNullOrEmpty(p)||p.StartsWith("__",StringComparison.Ordinal)))throw new ArgumentException("Choose an existing non-metadata source property path.");
        var rule=_document.Rules.SingleOrDefault(r=>r.SourceKey==sourceKey)??throw new KeyNotFoundException("Unknown source rule.");
        var root=JsonNode.Parse(rule.Instance.GetRawText())!;JsonNode? parent=root;JsonElement original=rule.Instance;
        for(int i=0;i<path.Count-1;i++)
        {
            if(original.ValueKind!=JsonValueKind.Object||!original.TryGetProperty(path[i],out var child))throw new NotSupportedException("Use an existing nested property-soup path; array structure remains fixed.");
            original=child;parent=parent?[path[i]];
        }
        if(original.ValueKind!=JsonValueKind.Object||!original.TryGetProperty(path[^1],out var before)||parent is null)throw new KeyNotFoundException("Missing original property path.");
        if(before.ValueKind==JsonValueKind.Array&&before.GetArrayLength()==1&&value.ValueKind!=JsonValueKind.Array)value=JsonSerializer.SerializeToElement(new[]{value});
        ValidatePropertyShape(before,value);parent[path[^1]]=JsonNode.Parse(value.GetRawText());
        // Reuse the same typed root operation, including complete sibling and
        // source-format metadata validation, for one ordered history entry.
        SetRuleProperty(sourceKey,path[0],JsonSerializer.SerializeToElement(root[path[0]]));
    }
    public void UpsertMarker(SurveyorNavigationMarker93 marker)
    {
        Permit(SurveyorScope93.Session);var markers=Snapshot().Markers.ToList();int index=markers.FindIndex(m=>m.Id==marker.Id);
        if(index<0)markers.Add(marker);else markers[index]=marker;
        var next=_document with{Markers=markers.ToArray()};
        if(_canonicalTargets93 is null)throw new InvalidOperationException("Bind actual canonical target keys before placing navigation; world coordinates are not target identities.");
        _=SurveyorNavigationBridge93.Project(next,_canonicalTargets93);Commit(next,"Place/edit navigation marker");
    }
    public void BindCanonicalNavigationTargets93(IEnumerable<string> actualCanonicalKeys)
    {Thread();ArgumentNullException.ThrowIfNull(actualCanonicalKeys);_canonicalTargets93=new(actualCanonicalKeys,StringComparer.Ordinal);_canonicalTargetLocations93=null;}
    public void BindCanonicalNavigationTargets93(IReadOnlyDictionary<string,SessionNavigationLocation93> actualCanonicalTargets)
    {
        Thread();ArgumentNullException.ThrowIfNull(actualCanonicalTargets);
        if(actualCanonicalTargets.Any(p=>string.IsNullOrWhiteSpace(p.Key)||!double.IsFinite(p.Value.X)||!double.IsFinite(p.Value.Y)||!double.IsFinite(p.Value.Z)))throw new InvalidDataException("Canonical target preview requires finite source-backed locations.");
        _canonicalTargetLocations93=actualCanonicalTargets.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);_canonicalTargets93=actualCanonicalTargets.Keys.ToHashSet(StringComparer.Ordinal);
    }
    public SessionNavigationLocation93? CanonicalNavigationTargetLocation93(string key)
    {Thread();return _canonicalTargetLocations93 is not null&&_canonicalTargetLocations93.TryGetValue(key,out var value)?value:null;}
    public IReadOnlyList<string> CanonicalNavigationTargets93=>_canonicalTargets93?.OrderBy(k=>k,StringComparer.Ordinal).ToArray()??Array.Empty<string>();
    public string ObjectiveIdForRule93(string sourceKey)
    {Thread();var graph=_document.RuleGraph??throw new InvalidOperationException("No admitted session rule metadata.");var node=graph.Nodes.Single(n=>n.SourceKey==sourceKey);return SurveyorNavigationBridge93.ObjectiveKey(graph.RuntimeSessionId,node.RuntimeIndex);}
    public SessionNavigationDocument93 NavigationDocument93()
    {Thread();return SurveyorNavigationBridge93.Project(_document,_canonicalTargets93);}
    public void DeleteMarker(string id)
    {
        Permit(SurveyorScope93.Session);if(!_document.Markers.Any(m=>m.Id==id))throw new KeyNotFoundException("Unknown marker.");
        Commit(_document with{Markers=_document.Markers.Where(m=>m.Id!=id).ToArray()},"Delete navigation marker");
    }
    public void BeginEnvironmentPreview(SurveyorScope93 scope,SurveyorEnvironment93 value)
    {Permit(scope);value.Validate();if(PreviewActive)throw new InvalidOperationException("An environment preview already owns the editor.");BeforeChange?.Invoke();_previewScope=scope;_preview=value;EnvironmentRevision++;}
    public void UpdateEnvironmentPreview(SurveyorEnvironment93 value)
    {Thread();if(!PreviewActive)throw new InvalidOperationException("No preview.");value.Validate();_preview=value;EnvironmentRevision++;}
    public void CancelEnvironmentPreview(){Thread();if(!PreviewActive)return;_preview=null;_previewScope=null;EnvironmentRevision++;}
    public void ApplyEnvironmentPreview() => ApplyEnvironmentPreview(null);

    internal void ApplyEnvironmentPreview(JsonElement? tools)
    {
        Thread();var scope=_previewScope??throw new InvalidOperationException("No preview.");var value=_preview!;
        _preview=null;_previewScope=null;
        long revision=EnvironmentRevision;
        try
        {
            Permit(scope);
            var next = scope == SurveyorScope93.Route
                ? _document with { RouteEnvironment = value } : _document with { SessionEnvironment = value };
            if (tools is { } extras) next = next with { ToolExtras97f11 = extras };
            Commit(next, "Apply " + scope + " environment");
            // A byte-identical Apply still exits live preview.
            if (EnvironmentRevision==revision) EnvironmentRevision++;
        }
        catch{_preview=value;_previewScope=scope;throw;}
    }
    public void ClearSessionEnvironment()
    {Permit(SurveyorScope93.Session);Commit(_document with{SessionEnvironment=null},"Use route environment defaults");}
    // Global editor history uses this method without creating another local entry.
    internal void RestoreHistory(byte[] bytes)
    {
        Thread();if(PreviewActive)throw new InvalidOperationException("Cancel preview before history replay.");var next=Decode(bytes);
        RequireIdentity(next,_document);bool environmentChanged=next.RouteEnvironment!=_document.RouteEnvironment||next.SessionEnvironment!=_document.SessionEnvironment;
        _document=next;Revision++;if(environmentChanged)EnvironmentRevision++;
    }
    public void Undo(){Thread();if(GlobalHistoryAttached)throw new InvalidOperationException("Use the editor's ordered Undo.");if(!CanUndo)throw new InvalidOperationException("No authoring undo.");BeforeChange?.Invoke();RestoreHistory(_history[_cursor-1].Before);_cursor--;}
    public void Redo(){Thread();if(GlobalHistoryAttached)throw new InvalidOperationException("Use the editor's ordered Redo.");if(!CanRedo)throw new InvalidOperationException("No authoring redo.");BeforeChange?.Invoke();RestoreHistory(_history[_cursor].After);_cursor++;}
    public void MarkSaved(byte[] exactSaved)
    {Thread();if(!Encode().AsSpan().SequenceEqual(exactSaved))throw new InvalidOperationException("Authoring changed during save.");_saved=(byte[])exactSaved.Clone();}
    /// <summary>Prepare the user-overlay source consumed by the existing typed
    /// session loader. Preserves every wrapper/unknown field; does not write the
    /// original JSON/native profile, start a runtime or change goal progress.</summary>
    public JsonElement ProjectSessionSource(JsonElement originalSource)
    {
        Thread();if(originalSource.GetProperty("sourceSha256").GetString()!=_document.SourceSha256)throw new InvalidDataException("Session rule overlay source hash differs.");
        if(_document.RuleGraph is not null)_=RequireRuleAdmission93();
        var source=FromSource(_document.RouteId,_document.SessionId,_document.SourceSha256,_document.RouteProperties.Name,_document.SessionProperties.Name,originalSource);
        ValidateSourceRules(_document,source);
        var root=JsonNode.Parse(originalSource.GetRawText())??throw new InvalidDataException("Missing session source.");
        if(_document.Rules.Length>0)
        {
            var rules=root["semantics"]?["rules"]?.AsArray()??throw new InvalidDataException("Missing actual source rules.");
            if(_document.RuleGraph is{}graph)
            {
                var projected=new JsonArray();
                foreach(var node in graph.Nodes)
                {
                    var row=node.GlobalRule98 is { } identity ? JsonNode.Parse(SurveyorGlobalRuleTemplates98.Source(identity).GetRawText())!
                        : rules[node.TemplateIndex]!.DeepClone();
                    var authored=_document.Rules[node.RuntimeIndex];
                    row["instance"]=JsonNode.Parse(authored.Instance.GetRawText());
                    if(authored.NavigationSessionStrings98 is { } navigationStrings)
                        row["navigationSessionStrings98"]=JsonSerializer.SerializeToNode(navigationStrings);
                    if(authored.SessionDisplayLabel98 is { } label)row["sessionDisplayLabel98"]=label;
                    row["parent"]=node.Parent;row["children"]=JsonSerializer.SerializeToNode(node.Children);
                    if(node.UserAdded)
                    {
                        foreach(string key in new[]{"offset","recordId","serializedId","nativeManagerIndex","prefixHex","serializedExtra","serializedAuthorWord","prefixFlags","prefixByte12","serializationVersion"})row.AsObject().Remove(key);
                        row["portUserAuthored"]=true;row["sourceKey"]=node.SourceKey;
                    }
                    projected.Add(row);
                }
                root["semantics"]!["rules"]=projected;root["semantics"]!["roots"]=JsonSerializer.SerializeToNode(SurveyorRuleStructure93.Roots98(graph));
            }
            else for(int i=0;i<_document.Rules.Length;i++)rules[i]!["instance"]=JsonNode.Parse(_document.Rules[i].Instance.GetRawText());
        }
        if(_document.MessagePopupText98 is { } message)root["messagePopupText98"]=message;
        root["name"]=_document.SessionProperties.Name;root["description"]=_document.SessionProperties.Description;
        root["userRouteProperties"]=JsonSerializer.SerializeToNode(_document.RouteProperties);
        root["userSessionProperties"]=JsonSerializer.SerializeToNode(_document.SessionProperties);
        root["portUserAuthored"]=true;root["authoringOverlaySha256"]=Hash(Encode());
        return JsonSerializer.SerializeToElement(root);
    }
    public static void RequireIdentity(SurveyorAuthoringDocument93 actual,SurveyorAuthoringDocument93 expected)
    {if(actual.RouteId!=expected.RouteId||actual.SessionId!=expected.SessionId||actual.SourceSha256!=expected.SourceSha256)throw new InvalidDataException("Authoring belongs to a different route/profile/source.");}
    public static SurveyorAuthoringDocument93 RebindLegacySourceRecordIds93(SurveyorAuthoringDocument93 legacy,SurveyorAuthoringDocument93 original)
    {
        RequireIdentity(legacy,original);var rules=legacy.Rules.ToArray();
        for(int i=0;i<Math.Min(rules.Length,original.Rules.Length);i++)
        {
            var before=rules[i];var source=original.Rules[i];
            // Script is a presentation field in older export JSON (some rows
            // had a filename, others resolved it only in compiledLibrary). The
            // native-source hash + exact byte offset + KUID establish identity;
            // never manufacture a native record from the ordinal.
            if((before.SourceRecordId is null||before.SourceRecordId==source.SourceRecordId)&&before.SourceKey==source.SourceKey&&before.SourceOffset==source.SourceOffset&&before.Kuid==source.Kuid)
                rules[i]=before with{SourceRecordId=source.SourceRecordId,Script=source.Script};
        }
        return legacy with{Rules=rules};
    }
    public static void ValidateSourceRules(SurveyorAuthoringDocument93 actual,SurveyorAuthoringDocument93 original)
    {
        RequireIdentity(actual,original);
        if(actual.RuleGraph is{}graph)
        {
            SurveyorRuleStructure93.Validate(graph,actual.Rules);
            if(actual.Rules.Length<original.Rules.Length||graph.OriginalEntry.GetProperty("sourceSha256").GetString()!=actual.SourceSha256)throw new InvalidDataException("Original source rules cannot be silently removed or rebound.");
        }
        else if(!actual.Rules.Select(r=>(r.SourceKey,r.Script,r.Kuid,r.SourceOffset)).SequenceEqual(original.Rules.Select(r=>(r.SourceKey,r.Script,r.Kuid,r.SourceOffset))))
            throw new InvalidDataException("Saved rules no longer match their actual source cohort.");
        for(int i=0;i<actual.Rules.Length;i++)
        {
            var node=actual.RuleGraph?.Nodes[i];
            int template=node?.TemplateIndex??i;
            var sourceRule=node?.GlobalRule98 is { } global ? SurveyorGlobalRuleTemplates98.FreshRule(global)
                : template>=0&&template<original.Rules.Length ? original.Rules[template]
                : throw new InvalidDataException("Rule template is absent from source.");
            var rule=actual.Rules[i];
            if(rule.Script!=sourceRule.Script||rule.Kuid!=sourceRule.Kuid||i<original.Rules.Length&&(rule.SourceKey!=sourceRule.SourceKey||rule.SourceOffset!=sourceRule.SourceOffset||rule.SourceRecordId!=sourceRule.SourceRecordId))throw new InvalidDataException("Source rule identity/class changed.");
            if (HighlandRetainedSessionRules98.Applies(actual))
            {
                HighlandRetainedSessionRules98.Validate(sourceRule, rule);
                continue;
            }
            var before=sourceRule.Instance.EnumerateObject().ToArray();var after=rule.Instance.EnumerateObject().ToArray();
            string? scalarEditor=sourceRule.Kuid switch
            {
                "122381:10009"=>"122381:10009:1",
                "190611:200000"=>"190611:200000:0",
                "60850:89004"=>"60850:89004:1",
                _=>null
            };
            if(scalarEditor is not null)
            {
                ValidateTypedRuleInstance98(scalarEditor,sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="82445:90001")
            {
                ValidateDriverSchedule98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="-18:1208")
            {
                ValidateResourceCheck98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="-18:1216")
            {
                ValidateMultiJunction98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid is "-18:1213" or "-18:1214")
            {
                ValidateFlashRule98(sourceRule.Instance,rule.Instance,sourceRule.Kuid=="-18:1213");
                continue;
            }
            if(sourceRule.Kuid is "-18:1217" or "-18:1215")
            {
                ValidateHudOptions98(sourceRule.Kuid,sourceRule.Instance,rule.Instance);
                continue;
            }
            if (sourceRule.Kuid == "60850:89005")
            {
                ValidateStationVisit98(sourceRule.Instance,rule.Instance);
                continue;
            }
            string navigationAsset = sourceRule.Kuid + ":0";
            if (navigationAsset==MapViewTransitionRule98.Asset)
            {
                MapViewTransitionRule98.Validate(sourceRule.Instance,rule.Instance);
                continue;
            }
            if (navigationAsset==PowerStationRule98.Asset)
            {
                ValidatePowerStationRule98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if (InputTableRule98.IsRevision(navigationAsset))
            {
                ValidateInputTable98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if (navigationAsset==TimetableRule98.Asset)
            {
                ValidateTimetable98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if (navigationAsset==LoadSessionRule98.Asset)
            {
                ValidateLoadSession98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if (navigationAsset==TriggerRule98.Asset)
            {
                ValidateLegacyTrigger98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if (navigationAsset is LegacyHtmlRule98.Asset or LegacyHtmlRule98.VideoAsset)
            {
                ValidateLegacyHtmlProperties98(sourceRule.Instance,rule.Instance,navigationAsset==LegacyHtmlRule98.VideoAsset);
                continue;
            }
            if (navigationAsset==MultiResourceRule98.Asset)
            {
                ValidateMultiResource98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if (navigationAsset==WaitDriverRules98.DriverAsset)
            {
                ValidateWaitDriverRule98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if (navigationAsset is DriverCommandRules98.CheckAsset or DriverCommandRules98.FilterAsset)
            {
                ValidateDriverCommandRule98(navigationAsset, sourceRule.Instance, rule.Instance);
                continue;
            }
            if (NavigationRules98.OwnsAsset(navigationAsset))
            {
                ValidateNavigationRule98(navigationAsset, rule);
                continue;
            }
            if(sourceRule.Kuid==ShowVariableRule98.Kuid)
            {
                ValidateShowVariable98(sourceRule.Instance,rule);
                continue;
            }
            if(sourceRule.Kuid=="-16:280742")
            {
                ValidateVehiclePhysics98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid is "-19:2039" or "-19:2040" or "-19:2041")
            {
                ValidateObjectiveProperties98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="-18:1212")
            {
                ValidateDriverHudIcons98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="-18:1264")
            {
                ValidateHelperPercent98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="-18:1255")
            {
                SurveyorCouplerMasks98.Validate(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="-18:1237")
            {
                ValidateSetJunctions98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="-3:10157")
            {
                ValidatePlayWave98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="61392:2005")
            {
                ValidateTimedHtml98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="-18:1263")
            {
                ValidateMessagePopup98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="-18:1244")
            {
                ValidateSetHtmlPages98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="-18:1234")
            {
                ValidateDisplayHtmlPages98(sourceRule.Instance,rule.Instance);
                continue;
            }
            if(sourceRule.Kuid=="401543:1184")after=ValidateQuickDriveAddedFields98(sourceRule.Instance,after);
            if(sourceRule.Kuid=="-16:2025")
            {
                after=ValidateDriverSetupAddedFields98(sourceRule.Instance,after);
                if(i>=original.Rules.Length&&!rule.Instance.TryGetProperty("drivers",out _)&&
                    !rule.Instance.TryGetProperty("driversetuprule.modified",out _))
                    before=before.Where(field=>field.Name is not ("drivers" or "driversetuprule.modified")).ToArray();
            }
            if(!before.Select(p=>p.Name).SequenceEqual(after.Select(p=>p.Name)))throw new InvalidDataException("Source rule property membership/order changed.");
            for(int p=0;p<before.Length;p++)
            {
                bool opaque=before[p].Name.StartsWith("__",StringComparison.Ordinal);
                if(opaque)
                {if(JsonSerializer.Serialize(before[p].Value)!=JsonSerializer.Serialize(after[p].Value))throw new InvalidDataException("Read-only source rule structure/metadata changed.");}
                else if(before[p].Name=="commands"&&sourceRule.Kuid=="-3:10057")
                    ValidateDriverCommandSoup98(before[p].Value,after[p].Value);
                else if(before[p].Name=="cab-requirement-kuid"&&sourceRule.Kuid=="401543:1184")
                {
                    if(!ValidQuickDriveExtra98(before[p].Name,after[p].Value)&&
                        !JsonSerializer.SerializeToUtf8Bytes(before[p].Value).AsSpan()
                            .SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(after[p].Value)))
                        throw new InvalidDataException("The QuickDrive achievement group is invalid.");
                }
                else if(before[p].Name=="drivers"&&sourceRule.Kuid=="-16:2025")
                {
                    if(before[p].Value.GetRawText()!=after[p].Value.GetRawText())ValidateDriverSetupRows98(after[p].Value);
                }
                else if((sourceRule.Kuid=="-18:1206" && before[p].Name is "triggerslist/" or "trainfilter/")||
                    (sourceRule.Kuid=="-18:1226" && before[p].Name=="trainfilter/")||
                    (sourceRule.Kuid=="-18:1207" && before[p].Name==ConsistFilterGroup98))
                    ValidateTriggerCheckGroup98(before[p].Name,before[p].Value,after[p].Value);
                else ValidatePropertyShape(before[p].Value,after[p].Value);
            }
        }
    }
    private static void Text(string value,int maximum)
    {if(value is null||value.Length>maximum||value.Contains('\0'))throw new InvalidDataException("Invalid authoring text.");}
    private static void Validate(SurveyorAuthoringDocument93 value)
    {
        if(value.Schema!=Schema||string.IsNullOrWhiteSpace(value.RouteId)||string.IsNullOrWhiteSpace(value.SessionId)||value.SourceSha256 is null||value.SourceSha256.Length!=64||value.SourceSha256.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidDataException("Invalid source identity/schema.");
        if(value.RouteProperties is null||value.SessionProperties is null||value.Rules is null||value.Markers is null)throw new InvalidDataException("Missing authoring banks.");
        if (value.TrainAuthoring93?.LocalSessionTrainBank98 is { } localTrains &&
            (value.ClassicLocalSessionId98 is null || localTrains.Length == 0 || Hash(localTrains) != value.TrainAuthoring93.ProfileSha256))
            throw new InvalidDataException("The local train bank requires its player session and exact TrainControls checksum.");
        if (value.HighlandEditorSessionScope98 is not null &&
            (value.RouteId != HighlandProfile4Placement98.RouteKuid || value.SessionId != HighlandProfile4Placement98.ProfileKuid ||
             value.SourceSha256 != HighlandProfile4Placement98.ProfileSha))
            throw new InvalidDataException("The Highland editor scope belongs to its exact authored route and profile.");
        Text(value.RouteProperties.Name,1024);Text(value.RouteProperties.Description,32768);Text(value.SessionProperties.Name,1024);Text(value.SessionProperties.Description,32768);
        value.RouteEnvironment?.Validate();value.SessionEnvironment?.Validate();
        if (value.HighlandEndpoints98 is { } endpoints &&
            (value.RouteId != HighlandProfile4Placement98.RouteKuid || value.SessionId != HighlandProfile4Placement98.ProfileKuid ||
             value.SourceSha256 != HighlandProfile4Placement98.ProfileSha || endpoints.Length is 0 or > 350 ||
             !endpoints.Select(edit => edit.Knot).SequenceEqual(endpoints.Select(edit => edit.Knot).Distinct().Order())))
            throw new InvalidDataException("Highland endpoint journal has a foreign source or repeated point.");
        if (value.HighlandJunctions98 is { } highlandJunctions)
            SurveyorHighlandJunctionBank98.ValidateDocument(value, highlandJunctions);
        if (value.HighlandRoster98 is { } highlandRoster)
            SurveyorHighlandRoster98.ValidateDocument(value, highlandRoster);
        if (value.ProfileJunctions98 is { } points &&
            (points.Length>1000000 || points.Any(point=>point is null || point.Actor>=1000000 || point.Knot==uint.MaxValue || point.Branch is <0 or >2) ||
             points.Select(point=>point.Actor).Distinct().Count()!=points.Length ||
             points.Select(point=>point.Knot).Distinct().Count()!=points.Length))
            throw new InvalidDataException("Invalid session junction direction receipt.");
        if (value.StockJunctionMoves98 is { } moves &&
            (moves.Any(row => row is null || row.OriginalRecordSha256 is not { Length:64 } original ||
                row.MovedRecordSha256 is not { Length:64 } moved ||
                original.Any(c => !Uri.IsHexDigit(c)) || moved.Any(c => !Uri.IsHexDigit(c))) ||
             moves.Select(row => (row.Session,row.Id)).Distinct().Count() != moves.Length))
            throw new InvalidDataException("Invalid stock junction movement receipt.");
        if (value.StockJunctionRetirements98 is { } retired &&
            (retired.Any(row => row?.OriginalRecordSha256 is not { Length:64 } hash || hash.Any(c => !Uri.IsHexDigit(c))) ||
             retired.Select(row => (row.Session,row.Id)).Distinct().Count() != retired.Length))
            throw new InvalidDataException("Invalid stock junction retirement receipt.");
        if (value.ToolExtras97f11 is { } extras && extras.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Surveyor tool state must be an object.");
        if(value.Rules.Any(r=>r is null)||value.Markers.Any(m=>m is null))throw new InvalidDataException("Missing authoring record.");
        if(value.Rules.Length>8192||value.Markers.Length>4096||value.Rules.Select(r=>r.SourceKey).Distinct(StringComparer.Ordinal).Count()!=value.Rules.Length||value.Markers.Select(m=>m.Id).Distinct(StringComparer.Ordinal).Count()!=value.Markers.Length)throw new InvalidDataException("Duplicate/oversized authoring records.");
        foreach(var rule in value.Rules){Text(rule.SourceKey,256);Text(rule.Script,1024);Text(rule.Kuid,256);if(rule.Instance.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Rule properties must retain their source object.");}
        foreach(var rule in value.Rules)
        {
            if(rule.SessionDisplayLabel98 is not { } label)continue;
            if(rule.Kuid!=ShowVariableRule98.Kuid)throw new InvalidDataException("Unexpected session display label.");
            Text(label,32768);
        }
        if(value.RuleGraph is{}ruleGraph)SurveyorRuleStructure93.Validate(ruleGraph,value.Rules);
        foreach(var marker in value.Markers)
        {
            Text(marker.Id,256);Text(marker.ObjectiveId,1024);Text(marker.RuleId,256);Text(marker.TargetEntityId,1024);Text(marker.CompletionAssociation,1024);
            if(string.IsNullOrWhiteSpace(marker.Id)||string.IsNullOrWhiteSpace(marker.ObjectiveId)||string.IsNullOrWhiteSpace(marker.CompletionAssociation)||!Enum.IsDefined(marker.Icon)||!double.IsFinite(marker.X)||!double.IsFinite(marker.Y)||!double.IsFinite(marker.Z))throw new InvalidDataException("Marker needs an objective, completion association, valid icon and finite world position.");
            if(!value.Rules.Any(r=>r.SourceKey==marker.RuleId))throw new InvalidDataException("Marker must associate with an actual source rule.");
        }
        if(value.RuleGraph is not null&&value.Markers.Length>0)_=SurveyorNavigationBridge93.Project(value);
    }
}
