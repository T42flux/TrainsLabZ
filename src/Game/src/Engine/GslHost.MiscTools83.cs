using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

public sealed record SourceMiscToolsUiContext83(bool MessageWindowVisible,bool JunctionOverlayVisible,bool Metric,bool DecoupleMode);
public sealed record SourceMiscToolsRow83(int Index,string Kind,string Label,string? Major,string? Minor,string? Icon);
public sealed record SourceMiscToolsEffect83(ulong Seq,string Operation,bool? Flag,int? Duration);
public sealed record SourceMiscToolsState83(string Context,bool Managed,ulong Generation,bool Open,
    IReadOnlyList<SourceMiscToolsRow83> Rows,ulong EffectSequence,ulong EffectAck,IReadOnlyList<SourceMiscToolsEffect83> Effects,SourceResourcePanel83? ResourcePanel);

public sealed partial class GslHost
{
    public SourceMiscToolsState83? MiscTools83State {get;private set;}
    private SourceMiscToolsUiContext83? miscTools83Input;
    private string? miscTools83Context;
    public ulong MiscTools83Applied {get;private set;}
    internal object? MiscTools83Input=>miscTools83Input is{}v?new{messageWindowVisible=v.MessageWindowVisible,
        junctionOverlayVisible=v.JunctionOverlayVisible,metric=v.Metric,decoupleMode=v.DecoupleMode}:null;
    internal ulong? MiscTools83Ack=>miscTools83Context is null?null:MiscTools83Applied;
    internal string? MiscTools83Context=>miscTools83Context;
    public void SetMiscTools83UiContext(SourceMiscToolsUiContext83 value)=>miscTools83Input=value;
    private string WithMiscTools83(string json)
    {
        if(!json.EndsWith('}'))throw new InvalidDataException("Invalid source tools request envelope.");
        return json[..^1]+",\"misc_tools83\":"+JsonSerializer.Serialize(MiscTools83Input)+
            ",\"misc_tools_ack83\":"+JsonSerializer.Serialize(MiscTools83Ack)+
            ",\"misc_tools_context83\":"+JsonSerializer.Serialize(MiscTools83Context)+"}";
    }

    internal static SourceMiscToolsState83 ReadSourceMiscTools83(JsonElement r)
    {
        static string Text(JsonElement r,string key,int limit=65536)
        {string value=r.GetProperty(key).GetString()??throw new InvalidDataException("Null source tools text.");
            if(value.Length>limit||value.Contains('\0'))throw new InvalidDataException("Invalid source tools text.");return value;}
        string context=Text(r,"context",32);
        if(!Regex.IsMatch(context,"^[0-9a-f]{32}$"))throw new InvalidDataException("Invalid source tools context.");
        bool managed=r.GetProperty("managed").GetBoolean(),open=r.GetProperty("open").GetBoolean();
        ulong generation=r.GetProperty("generation").GetUInt64(),sequence=r.GetProperty("effectSequence").GetUInt64(),ack=r.GetProperty("effectAck").GetUInt64();
        if(ack>sequence||open&&!managed)throw new InvalidDataException("Inconsistent source tools state.");
        List<SourceMiscToolsRow83> rows=[];
        foreach(var row in r.GetProperty("rows").EnumerateArray())
        {
            int index=row.GetProperty("index").GetInt32();string kind=Text(row,"kind",16),label=Text(row,"label");
            if(index!=rows.Count||rows.Count>=1024||kind is not("item" or "separator"))throw new InvalidDataException("Invalid source tools row.");
            string? major=null,minor=null,icon=null;
            if(kind=="item")
            {
                major=Text(row,"major");minor=Text(row,"minor");
                if(major.Length==0)throw new InvalidDataException("Source tools row has no message topic.");
                if(row.GetProperty("icon").ValueKind!=JsonValueKind.Null)
                {icon=Text(row,"icon",80);if(!Regex.IsMatch(icon,@"^-?\d+:\d+:\d+$"))throw new InvalidDataException("Invalid source tools icon KUID.");}
            }
            else if(label.Length!=0)throw new InvalidDataException("Invalid source separator transport.");
            rows.Add(new(index,kind,label,major,minor,icon));
        }
        if(!open&&rows.Count!=0)throw new InvalidDataException("Closed source tools popup has rows.");
        List<SourceMiscToolsEffect83> effects=[];ulong expected=ack;
        foreach(var effect in r.GetProperty("effects").EnumerateArray())
        {
            ulong number=effect.GetProperty("seq").GetUInt64();string operation=Text(effect,"operation",32);
            if(effects.Count>=1024||expected==ulong.MaxValue||number!=++expected)throw new InvalidDataException("Source UI effect sequence has a gap.");
            bool? flag=null;int? duration=null;
            if(operation=="blink")duration=effect.GetProperty("value").GetInt32();
            else if(operation is "messageWindowVisible" or "junctionOverlayVisible" or "metric" or "decoupleMode")flag=effect.GetProperty("value").GetBoolean();
            else throw new InvalidDataException("Unknown original tools UI operation.");
            effects.Add(new(number,operation,flag,duration));
        }
        if(expected!=sequence)throw new InvalidDataException("Incomplete source tools UI effects.");
        return new(context,managed,generation,open,rows,sequence,ack,effects,
            r.TryGetProperty("resourcePanel83",out var resource)?ReadSourceResourcePanel83(resource):null);
    }

    private void ParseMiscTools83(JsonElement root)
    {
        if(!root.TryGetProperty("miscTools83",out var row))return;
        var next=ReadSourceMiscTools83(row);
        if(miscTools83Context!=next.Context)
        {miscTools83Context=next.Context;MiscTools83Applied=next.EffectAck;}
        if(MiscTools83Applied<next.EffectAck||MiscTools83Applied>next.EffectSequence)
            throw new InvalidDataException("Source tools UI acknowledgement differs from the committed context.");
        MiscTools83State=next;
    }
    public void AcknowledgeMiscTools83(ulong sequence)
    {
        if(MiscTools83State is not{}page||sequence!=MiscTools83Applied+1||sequence>page.EffectSequence)
            throw new InvalidOperationException("Source tools effects must be applied once in order.");
        MiscTools83Applied=sequence;
    }
    public bool ActivateMiscTools83(string action,ulong? generation,int? index,out string? error)
    {
        error=null;
        try
        {
            double deadline=Now()+15;
            while(_frameInFlight&&_available&&Now()<deadline)
            {Poll();if(_frameInFlight)_nativeDriverTraffic.WaitOne(TimeSpan.FromMilliseconds(2));}
            if(!_available||_frameInFlight)throw new InvalidOperationException("The previous source frame has not completed.");
            Poll();if(MiscTools83State is not{Managed:true}page)throw new InvalidOperationException("No current original tools owner.");
            int request=NextId();RememberCurrentNativeControlIdentities(request);
            string reply=RequestSync(JsonSerializer.Serialize(new{id=request,cmd="misc-tools83",action,
                context=page.Context,generation,index,misc_tools83=MiscTools83Input,
                misc_tools_ack83=MiscTools83Ack,misc_tools_context83=MiscTools83Context}),"original tools menu",15);
            using var doc=JsonDocument.Parse(reply);
            if(!doc.RootElement.GetProperty("ok").GetBoolean())
            {error=doc.RootElement.GetProperty("error").GetString();return false;}
            ParseFrame(reply);return true;
        }
        catch(Exception e)when(e is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=e.Message;return false;}
    }
}
