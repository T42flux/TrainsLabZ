using System.Text.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

// Exact native inputs and publication metadata. Native rendering/time policy is
// owned by the desktop overlay consumer, never by a second rule or VM tick.
public sealed record SourceOverlayCommand83(float[] Values,double SourceClock);
public sealed record SourceScenarioEffect83(ulong Seq,string Kind,double SourceClock,
    SourceOverlayCommand83? Overlay,ulong? RouterSequence,uint? NativeWorldIdentity,bool? NativeBaseHandled);
public sealed record SourceNativeOverlayState83(ulong AppliedSequence,uint[] Words);
public sealed record SourceScenarioLifecycleState83(string Context,double Clock,
    SourceOverlayCommand83? Overlay,SourceNativeOverlayState83? NativeOverlay,ulong EffectSequence,ulong EffectAck,
    IReadOnlyList<SourceScenarioEffect83> Effects);

public sealed partial class GslHost
{
    internal Action? BeforeScenarioLifecycle83SourceRequest {get;set;}
    public SourceScenarioLifecycleState83? ScenarioLifecycle83State {get;private set;}
    private string? scenarioLifecycle83Context;
    private SourceNativeOverlayState83? scenarioLifecycle83NativeInput;
    public ulong ScenarioLifecycle83Applied {get;private set;}
    internal ulong? ScenarioLifecycle83Ack=>scenarioLifecycle83Context is null?null:ScenarioLifecycle83Applied;
    internal string? ScenarioLifecycle83Context=>scenarioLifecycle83Context;
    internal object? ScenarioLifecycle83NativeInput=>scenarioLifecycle83NativeInput is{}v?
        new{appliedSequence=ScenarioLifecycle83Applied,words=v.Words}:null;

    private void AppendScenarioLifecycle83(StringBuilder output)
    {
        output.Append(",\"scenario_lifecycle_ack83\":").Append(JsonSerializer.Serialize(ScenarioLifecycle83Ack));
        output.Append(",\"scenario_lifecycle_context83\":").Append(JsonSerializer.Serialize(ScenarioLifecycle83Context));
        output.Append(",\"scenario_lifecycle_overlay83\":").Append(JsonSerializer.Serialize(ScenarioLifecycle83NativeInput));
    }

    // Capture the actual nine native lyrDriverHUD float fields after applying
    // effects and before the ordinary source frame/save request is submitted.
    public void SetScenarioLifecycle83NativeOverlay(ReadOnlySpan<float> fields)
    {
        if(fields.Length!=9)
            throw new InvalidDataException("Invalid actual native HUD overlay state.");
        // Original inactive target words need not be initialized. Transfer raw
        // bits so JSON never normalizes inactive NaN payloads or signed zero.
        scenarioLifecycle83NativeInput=new(ScenarioLifecycle83Applied,
            fields.ToArray().Select(BitConverter.SingleToUInt32Bits).ToArray());
    }

    public void SetScenarioLifecycle83NativeOverlayWords(ReadOnlySpan<uint> words)
    {
        if(words.Length!=9)throw new InvalidDataException("Native HUD overlay requires exactly nine raw words.");
        scenarioLifecycle83NativeInput=new(ScenarioLifecycle83Applied,words.ToArray());
    }

    private string WithScenarioLifecycle83(string json)
    {
        if(!json.EndsWith('}'))throw new InvalidDataException("Invalid source lifecycle request envelope.");
        return json[..^1]+",\"scenario_lifecycle_ack83\":"+JsonSerializer.Serialize(ScenarioLifecycle83Ack)+
            ",\"scenario_lifecycle_context83\":"+JsonSerializer.Serialize(ScenarioLifecycle83Context)+
            ",\"scenario_lifecycle_overlay83\":"+JsonSerializer.Serialize(ScenarioLifecycle83NativeInput)+"}";
    }

    internal static SourceScenarioLifecycleState83 ReadSourceScenarioLifecycle83(JsonElement r)
    {
        static void Shape(JsonElement row,params string[] fields)
        {
            if(row.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Source lifecycle row is not an object.");
            var keys=row.EnumerateObject().Select(p=>p.Name).ToArray();
            if(keys.Length!=fields.Length||keys.Distinct(StringComparer.Ordinal).Count()!=keys.Length||
               keys.Except(fields,StringComparer.Ordinal).Any())
                throw new InvalidDataException("Source lifecycle fields differ.");
        }
        static double Clock(JsonElement row,string key)
        {
            double value=row.GetProperty(key).GetDouble();
            if(!double.IsFinite(value)||value<0)throw new InvalidDataException("Invalid source lifecycle publication clock.");
            return value;
        }
        static SourceOverlayCommand83 Overlay(JsonElement row,double clock)
        {
            var values=row.GetProperty("values").EnumerateArray().Select(e=>
            {
                double word=e.GetDouble();float value=e.GetSingle();
                if(!float.IsFinite(value)||(double)value!=word)
                    throw new InvalidDataException("Source overlay value is not its exact native binary32 input.");
                return value;
            }).ToArray();
            double sourceClock=Clock(row,"sourceClock");
            if(values.Length!=5||sourceClock>clock)throw new InvalidDataException("Invalid source overlay publication.");
            return new(values,sourceClock);
        }
        Shape(r,"context","clock","overlay","nativeOverlay","effectSequence","effectAck","effects");
        string context=r.GetProperty("context").GetString()??"";
        if(!Regex.IsMatch(context,"^[0-9a-f]{32}$"))throw new InvalidDataException("Invalid source lifecycle transport context.");
        double clock=Clock(r,"clock");
        SourceOverlayCommand83? overlay=null;
        if(r.GetProperty("overlay").ValueKind!=JsonValueKind.Null)
        {Shape(r.GetProperty("overlay"),"values","sourceClock");overlay=Overlay(r.GetProperty("overlay"),clock);}
        ulong sequence=r.GetProperty("effectSequence").GetUInt64(),ack=r.GetProperty("effectAck").GetUInt64();
        if(ack>sequence)throw new InvalidDataException("Source lifecycle acknowledgement is ahead.");
        SourceNativeOverlayState83? native=null;
        if(r.GetProperty("nativeOverlay").ValueKind!=JsonValueKind.Null)
        {
            var n=r.GetProperty("nativeOverlay");Shape(n,"appliedSequence","words");
            ulong applied=n.GetProperty("appliedSequence").GetUInt64();
            uint[] words=n.GetProperty("words").EnumerateArray().Select(e=>e.GetUInt32()).ToArray();
            if(applied!=ack||words.Length!=9)throw new InvalidDataException("Native HUD overlay owner acknowledgement differs.");
            native=new(applied,words);
        }
        else if(ack>0)throw new InvalidDataException("Applied source lifecycle lacks actual native HUD overlay state.");
        List<SourceScenarioEffect83> effects=[];ulong expected=ack;
        foreach(var e in r.GetProperty("effects").EnumerateArray())
        {
            ulong number=e.GetProperty("seq").GetUInt64();string kind=e.GetProperty("kind").GetString()??"";
            if(effects.Count>=1024||expected==ulong.MaxValue||number!=++expected)
                throw new InvalidDataException("Source lifecycle effects have a gap.");
            double sourceClock=Clock(e,"sourceClock");
            if(sourceClock>clock)throw new InvalidDataException("Source lifecycle effect exceeds its VM clock.");
            SourceOverlayCommand83? command=null;ulong? router=null;uint? world=null;bool? baseHandled=null;
            if(kind=="overlay")
            {Shape(e,"seq","kind","values","sourceClock");command=Overlay(e,clock);}
            else if(kind=="quit")
            {
                Shape(e,"seq","kind","routerSequence","sourceClock","worldIdentity","baseHandled");router=e.GetProperty("routerSequence").GetUInt64();
                world=e.GetProperty("worldIdentity").GetUInt32();
                if(world is 0 or uint.MaxValue||e.GetProperty("baseHandled").ValueKind!=JsonValueKind.False)
                    throw new InvalidDataException("Due source Quit has no canonical unconsumed world base result.");
                baseHandled=false;
                if(router==0)throw new InvalidDataException("Source Quit has no actual router delivery identity.");
            }
            else throw new InvalidDataException("Unknown original source lifecycle effect.");
            effects.Add(new(number,kind,sourceClock,command,router,world,baseHandled));
        }
        if(expected!=sequence)throw new InvalidDataException("Source lifecycle effects are incomplete.");
        var pendingOverlay=effects.LastOrDefault(e=>e.Kind=="overlay")?.Overlay;
        if(pendingOverlay is not null&&(overlay is null||pendingOverlay.SourceClock!=overlay.SourceClock||
            !pendingOverlay.Values.SequenceEqual(overlay.Values)))
            throw new InvalidDataException("Current overlay differs from its latest source effect.");
        return new(context,clock,overlay,native,sequence,ack,effects);
    }

    private void ParseScenarioLifecycle83(JsonElement root)
    {
        if(!root.TryGetProperty("scenarioLifecycle83",out var row))return;
        if(!root.TryGetProperty("ok",out var ok)||ok.ValueKind!=JsonValueKind.True)
            throw new InvalidDataException("A failed source reply cannot publish lifecycle state.");
        var next=ReadSourceScenarioLifecycle83(row);
        ulong applied=scenarioLifecycle83Context!=next.Context?next.EffectAck:ScenarioLifecycle83Applied;
        if(applied<next.EffectAck||applied>next.EffectSequence)
            throw new InvalidDataException("Source lifecycle acknowledgement differs from its committed context.");
        if(scenarioLifecycle83Context!=next.Context)scenarioLifecycle83NativeInput=null;
        scenarioLifecycle83Context=next.Context;ScenarioLifecycle83Applied=applied;ScenarioLifecycle83State=next;
    }

    // The window owner calls this only AFTER its real overlay or terminal
    // operation succeeds. Reading a packet never acknowledges or closes it.
    public void AcknowledgeScenarioLifecycle83(ulong sequence)
    {
        if(ScenarioLifecycle83State is not{}page||ScenarioLifecycle83Applied==ulong.MaxValue||
           sequence!=ScenarioLifecycle83Applied+1||sequence>page.EffectSequence||scenarioLifecycle83NativeInput is null)
            throw new InvalidOperationException("Source lifecycle effects must be applied once in order.");
        ScenarioLifecycle83Applied=sequence;
    }

    private void ObserveScenarioLifecycle83Reply(string response)
    {
        using var document=JsonDocument.Parse(response);
        ParseScenarioLifecycle83(document.RootElement);
    }

    private string WithScenarioLifecycle83ForSend(string request)
    {
        // DriverCallChannel replies are an ABI within an in-flight command.
        // The lifecycle carrier belongs only to Server command requests.
        if(request.Contains("\"cmd\":\"native-driver-result\"",StringComparison.Ordinal))return request;
        BeforeScenarioLifecycle83SourceRequest?.Invoke();
        return WithScenarioLifecycle83(request);
    }
}
