using System.Text.Json;

namespace TrainzLab.Engine;

public enum SourceCameraOperation89 { ResolveTarget, UserSetCamera, GetTargetName, GetModeLabel, SetMode, SetFlags, Delay, Log, Complete }
public sealed record SourceCameraTarget89(string Kind,string Name,string ObjectType="");
public sealed record SourceCameraCall89(SourceCameraOperation89 Operation,SourceCameraTarget89? Target=null,
    string? TargetKey=null,string? Text=null,int Value=0,double Seconds=0);
public sealed record SourceCameraReply89(string? TargetKey=null,string? LocalisedName=null,bool? Focused=null,string? Text=null);
public sealed record SourceCameraPlan89(bool TargetEnabled,SourceCameraTarget89? Target,bool ModeEnabled,
    int ModeIndex,int? NativeMode,string ModeLabel,bool FlagsEnabled,int Flags);
public sealed record SourceCameraState89(int Stage=0,double? Due=null,string? TargetKey=null,string? TargetName=null);

/// <summary>Original SetCameraRule.SetCameraProperties selected-group decoder
/// and ordered logical emitter. All real object/camera APIs are external;
/// source one-second sleeps are explicit durable deadlines, never wall timers.</summary>
public static class SourceAuthoredCameraRule89
{
    private static readonly string[] FlagNames=["internal","external","tracking","roaming","switchview","switchvehicle","switchtrain","adjust"];
    private static readonly int[] FlagBits=[1,2,4,128,8,16,32,64];
    private static bool Setting(JsonElement owner,string key,string name,bool fallback=false)
    {
        if(CompiledSessionProperties83.Find(owner,key)is not{}items)return fallback;
        foreach(var row in items.EnumerateObject())
        {
            string text=CompiledSessionProperties83.Scalar(row.Value);int slash=text.IndexOf('/');
            if(slash>=0&&text[(slash+1)..]==name)return text[..slash]=="1";
        }
        return fallback;
    }
    private static JsonElement Group(JsonElement p,string name)
    {
        // Original CheckListGroupHandler.SetProperties reads these children after the inherited copy.
        if(CompiledSessionProperties83.Find(p,"checklistgrouphandler.subhandlers") is { } handlers &&
            CompiledSessionProperties83.Find(handlers,name) is { } explicitChild)return explicitChild;
        return CompiledSessionProperties83.Find(p,name)??throw new InvalidDataException("Selected original camera handler is absent: "+name);
    }
    public static SourceCameraPlan89 Decode(JsonElement p)
    {
        bool target=Setting(p,"checklistgrouphandler.items","cameraTarget"),mode=Setting(p,"checklistgrouphandler.items","cameraMode"),flags=Setting(p,"checklistgrouphandler.items","cameraFlags");
        SourceCameraTarget89? targetValue=null;
        if(target)
        {
            var group=Group(p,"cameratarget/item/");int selected=checked((int)CompiledSessionProperties83.Number(group,"radiobuttongrouphandler.currentselection"));
            string? key=selected switch{0=>"cameratarget/item/vehicle/item/",1=>"cameratarget/item/junction/item/",_=>null};
            if(key is not null)
            {
                var item=Group(group,key);targetValue=new(selected==0?"vehicle":"junction",CompiledSessionProperties83.Text(item,"enumeratedgameobjecthandler.gameobjectname"),CompiledSessionProperties83.Text(item,"enumeratedgameobjecthandler.gameobjecttype",selected==0?"traincar":"junction"));
            }
        }
        int index=-1;int? native=null;string label="";
        if(mode)
        {
            var group=Group(p,"cameramode/item/");index=checked((int)CompiledSessionProperties83.Number(group,"enumeratedpropertyhandler.itemindex",-1));
            native=index switch{0=>1,1=>2,2=>4,3=>128,_=>null};
            if(CompiledSessionProperties83.Find(group,"enumeratedpropertyhandler.itemslist")is{}items&&items.TryGetProperty(index.ToString(System.Globalization.CultureInfo.InvariantCulture),out var text))label=CompiledSessionProperties83.Scalar(text);
        }
        int mask=0;
        if(flags)
        {
            var group=Group(p,"cameraflags/item/");for(int i=0;i<8;i++)if(Setting(group,"checklistpropertyhandler.items",FlagNames[i],true))mask|=FlagBits[i];
        }
        return new(target,targetValue,mode,index,native,label,flags,mask);
    }
    public static void Validate(SourceCameraState89 state)
    {
        if(state.Stage is<0 or>4||state.Due is{}due&&(!double.IsFinite(due)||due<0)||
            (state.Stage is 1 or 2)!=(state.Due is not null)||state.Stage is 1 or 2&&
            string.IsNullOrEmpty(state.TargetKey)||state.Stage==2&&state.TargetName is null)
            throw new InvalidDataException("Invalid original camera-rule continuation.");
    }
    public static SourceCameraState89 Step(SourceCameraPlan89 p,SourceCameraState89 s,double clock,
        Func<SourceCameraCall89,SourceCameraReply89> emit)
    {
        Validate(s);if(!double.IsFinite(clock)||clock<0)throw new InvalidDataException("Invalid authoritative camera-rule clock.");
        void Log(string text)=>emit(new(SourceCameraOperation89.Log,Text:text));
        if(s.Stage==4||s.Due is{}due&&clock<due)return s;
        if(s.Stage==0)
        {
            if(p.TargetEnabled)
            {
                if(p.Target is null)Log("# SetCameraRule.SetCameraProperties> ERROR: invalid target object handler!");
                var resolved=p.Target is{}target?emit(new(SourceCameraOperation89.ResolveTarget,Target:target)):new SourceCameraReply89();
                if(resolved.TargetKey is not null)
                {
                    if(resolved.TargetKey.Length==0)throw new InvalidDataException("Original camera target service omitted its exact resolved identity.");
                    emit(new(SourceCameraOperation89.Delay,Seconds:1));return new(1,clock+1,resolved.TargetKey);
                }
                Log("# SetCameraRule.SetCameraProperties> ERROR: Invalid target object selected!");
            }
            s=s with{Stage=3,Due=null};
        }
        if(s.Stage==1)
        {
            var reply=emit(new(SourceCameraOperation89.UserSetCamera,Target:p.Target,TargetKey:s.TargetKey));
            if(reply.Focused is not{}focused)throw new InvalidDataException("World.UserSetCamera has no actual bool result.");
            string name=emit(new(SourceCameraOperation89.GetTargetName,Target:p.Target,TargetKey:s.TargetKey)).LocalisedName
                ??throw new InvalidDataException("Original MapObject.GetLocalisedName omitted its actual string.");
            if(focused)
            {
                Log("# SetCameraRule.SetCameraProperties> INFO: Setting camera to object '"+name+"'!");
                emit(new(SourceCameraOperation89.Delay,Seconds:1));return s with{Stage=2,Due=clock+1,TargetName=name};
            }
            Log("# SetCameraRule.SetCameraProperties> ERROR: Unable to focus camera on game object '"+name+"'!");s=s with{Stage=3,Due=null};
        }
        if(s.Stage==2)s=s with{Stage=3,Due=null};
        if(s.Stage==3)
        {
            if(p.ModeEnabled)
            {
                if(p.NativeMode is{}mode){string label=emit(new(SourceCameraOperation89.GetModeLabel,Text:p.ModeLabel,Value:p.ModeIndex)).Text??throw new InvalidDataException("Original enumerated camera mode omitted GetItemFull string.");Log("# SetCameraRule.SetCameraProperties> INFO: Setting camera mode to: '"+label+"'");emit(new(SourceCameraOperation89.SetMode,Value:mode));}
                else Log("# SetCameraRule.SetCameraProperties> ERROR: Invalid camera mode selected!");
            }
            if(p.FlagsEnabled&&p.Flags!=0){Log("# SetCameraRule.SetCameraProperties> INFO: Setting camera flags!");emit(new(SourceCameraOperation89.SetFlags,Value:p.Flags));}
            emit(new(SourceCameraOperation89.Complete));return s with{Stage=4,Due=null};
        }
        throw new InvalidDataException("Original camera-rule state did not progress.");
    }
}
