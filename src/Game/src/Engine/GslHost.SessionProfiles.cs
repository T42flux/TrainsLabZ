using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Explicit application module/rights context. The original ang1gs
/// getter44d68c always returns Tablet3; this is not a physical-phone setting.</summary>
public sealed record GslProfileContext(int Module,int DeviceFormFactor,int[] InstallationRights);

/// <summary>A selected original profile object's applied rail binding. Source
/// coordinates remain separate from the current engine edge/pose.</summary>
public sealed record GslProfileObjectFeed(int RecordId,string RouteObjectId,string Kuid,
    string ClassName,string Kind,int Edge,float T,int Facing,Vector3 Position,
    uint SourceHandle,float SourceDistance,bool SourceForward)
{
    public string? Name { get; init; }
}

public sealed class GslProfileRuleResult
{
    public int Index {get;set;}
    public string ClassName {get;set;}="";
    public bool Initialized {get;set;}
    public string? Phase {get;set;}
    public string? Error {get;set;}
    public string[] UnprovenHosts {get;set;}=[];
}
public sealed class GslProfileResult
{
    [JsonPropertyName("ok")]public bool Success {get;set;}
    public string? Error {get;set;}
    [JsonPropertyName("profileId")]public string Id {get;set;}="";
    public string Kuid {get;set;}="";
    public string SourceSha256 {get;set;}="";
    public string DataSha256 {get;set;}="";
    public bool Bound {get;set;}
    public bool Active {get;set;}
    public bool ReadyToActivate {get;set;}
    public bool LifecycleStarted {get;set;}
    public string? LifecycleQualification {get;set;}
    public int RuleCount {get;set;}
    public int Initialized {get;set;}
    public int ObjectCount {get;set;}
    public int RegisteredObjects {get;set;}
    public GslProfileRuleResult[] Objects {get;set;}=[];
    public GslProfileRuleResult[] Rules {get;set;}=[];
    public string[] BlockingHosts {get;set;}=[];
    public string[] Remaining {get;set;}=[];
    public string? ContextQualification {get;set;}
}

public sealed partial class GslHost
{
    public GslProfileResult? CurrentSession {get;private set;}

    public string CaptureSessionRuntime()
    {
        if(IsInProcess83)return CaptureCompiledSessionRuntime83();
        if(!_available)throw new InvalidOperationException("The script runtime is unavailable.");
        return RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="session-runtime"}),"source session runtime inventory",10);
    }

    /// <summary>Resume the already bound source rule roots in their original
    /// native manager order. LifecycleStarted is actual dispatch state; it does
    /// not imply objective, navigation, UI or original native-save acceptance.</summary>
    public GslProfileResult StartRegisteredSession()
    {
        if(!_available||CurrentSession is not{Bound:true} selected)
            return new(){Error="No selected authored profile is registered in the live runtime."};
        if(_frameInFlight)return new(){Error="Complete the authoritative world frame before source root resume."};
        try
        {
            string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="session-start"}),
                "original source root resume",30);
            var result=JsonSerializer.Deserialize<GslProfileResult>(reply,
                new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??new(){Error="No source root result."};
            if(result.Bound)
            {
                if(result.Id!=selected.Id||result.Kuid!=selected.Kuid||result.SourceSha256!=selected.SourceSha256||
                   result.DataSha256!=selected.DataSha256||result.RuleCount!=selected.RuleCount||
                   result.Initialized!=selected.Initialized)
                    throw new InvalidDataException("Source root resume returned a different selected profile identity.");
                CurrentSession=result;
            }
            return result;
        }
        catch(Exception error) when(error is IOException or InvalidOperationException or JsonException or TimeoutException)
        {return new(){Error=error.Message};}
    }

    /// <summary>Bind a selected profile's original compiled rule receivers after
    /// the actual scene roster/assignments exist. This is a registration boundary;
    /// Active/ReadyToActivate remain false until native startup/command services
    /// have positive normal-play acceptance. Never substitute another profile.</summary>
    public GslProfileResult RegisterSessionProfile(string session,IGslStateSource source,
        double clock,GslProfileContext context,bool activate=false,
        IReadOnlyList<GslProfileObjectFeed>? objects=null)
    {
        ArgumentNullException.ThrowIfNull(source);ArgumentNullException.ThrowIfNull(context);
        if(!_available)return new(){Error="The script runtime is unavailable."};
        if(_frameInFlight)return new(){Error="An authoritative world feed is still in flight; registration must follow its completed reply."};
        if(string.IsNullOrWhiteSpace(session)||!double.IsFinite(clock)||context.Module!=2||context.DeviceFormFactor is <1 or >3||context.InstallationRights is null||
           context.InstallationRights.Any(right=>right<0)||context.InstallationRights.Distinct().Count()!=context.InstallationRights.Length)
            return new(){Error="Invalid selected-profile identity or explicit engine capability context."};
        try
        {
            // BuildFrame is the ONE wire producer for the actual cars, drivers,
            // point state and installed/used command assets. Registration feeds
            // those same identities without advancing a VM scheduler frame.
            var request=JsonNode.Parse(BuildFrame(clock,source))!.AsObject();
            request["cmd"]="session-profile";request["dt"]=0;request["session"]=session;
            request["activate"]=activate;
            if(objects is not null)
                request["source_objects"]=JsonSerializer.SerializeToNode(objects.Select(item=>new {
                    recordId=item.RecordId,routeObjectId=item.RouteObjectId,kuid=item.Kuid,
                    className=item.ClassName,kind=item.Kind,edge=item.Edge,t=item.T,facing=item.Facing,
                    position=new[]{item.Position.X,item.Position.Y,item.Position.Z},
                    sourceHandle=item.SourceHandle,sourceDistance=item.SourceDistance,sourceForward=item.SourceForward}));
            request["context"]=JsonSerializer.SerializeToNode(new{module=context.Module,
                deviceFormFactor=context.DeviceFormFactor,installationRights=context.InstallationRights});
            string reply=RequestSync(request.ToJsonString(),"selected profile registration",60);
            using(var publicationReply=JsonDocument.Parse(reply))
                ParseSignalQueryAcknowledgement83(publicationReply.RootElement);
            var result=JsonSerializer.Deserialize<GslProfileResult>(reply,
                new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??new(){Error="No profile registration result."};
            if(result.Bound)
            {
                if(string.IsNullOrWhiteSpace(result.Kuid)||result.SourceSha256.Length!=64||result.DataSha256.Length!=64||
                   result.RuleCount is <0 or >4096||result.Initialized<0||result.Initialized>result.RuleCount||result.Rules.Length!=result.RuleCount||
                   result.Rules.Select(row=>row.Index).Distinct().Count()!=result.RuleCount||
                   result.Rules.Any(row=>row.Index<0||row.Index>=result.RuleCount)||
                   result.ObjectCount<0||result.RegisteredObjects<0||result.RegisteredObjects>result.ObjectCount||
                   result.Objects.Length!=result.ObjectCount||result.Objects.Select(item=>item.Index).Distinct().Count()!=result.ObjectCount||
                   result.Success&&result.RegisteredObjects!=result.ObjectCount||
                   result.Success&&result.Initialized!=result.RuleCount)
                    throw new InvalidDataException("Selected profile registration returned an inconsistent source identity or rule population.");
                CurrentSession=result;
            }
            return result;
        }
        catch(Exception error) when(error is IOException or InvalidOperationException or JsonException or TimeoutException)
        {return new(){Error=error.Message};}
    }
}
