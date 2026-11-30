#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend24;

/// <summary>Source-field lifecycle boundary for the actual mesh-only editor
/// resource factory. Not an asset blacklist: keys/names/meshes remain original,
/// readonly occurrences and their real renderer/audio/FX owners stay untouched.</summary>
public static class SurveyorStaticResourceAdmission24
{
    public sealed record MissingOwner(string Field,string ActualContract);
    private static bool Numbered(string name,string prefix)
    {
        if(!name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||name.Length==prefix.Length)return false;
        for(int i=prefix.Length;i<name.Length;i++)if(name[i]<'0'||name[i]>'9')return false;return true;
    }
    public static IReadOnlyList<MissingOwner> MissingOwners(SurveyorNativeConfig actualConfig)
    {
        var result=new List<MissingOwner>();
        foreach(var field in actualConfig.Fields)
        {
            string name=field.Name;
            if(Numbered(name,"smoke")||name.Equals("effects",StringComparison.OrdinalIgnoreCase))
                result.Add(new(name,"MapObject PFX emitter initialisation, placement/bone transform, live particle/credit state, overrides, relocation and retirement are not owned by the static instance factory."));
            else if(name.Equals("soundscript",StringComparison.OrdinalIgnoreCase))
                result.Add(new(name,"Actual ScenerySoundSystem placement/attachment position, admission/event voices and SoundScript stop/retirement need a joined owner."));
            else if(name is "script" or "class")
                result.Add(new(name,"Actual authored script/class constructor and property/lifecycle owner."));
            else if(name is "snapgrid" or "snapmode" or "rotate-yz")
                result.Add(new(name,"Actual authored placement/rotation constructor mode."));
            else if(name=="attached-track")
                result.Add(new(name,"Actual native attached-track/resource/spatial graph registration and dependent retirement."));
            else if(name=="animation-loop-speed")
                result.Add(new(name,"Actual animation clock, attachment frames and retirement."));
        }
        return result;
    }
    public static void RequireMeshOnly(SurveyorNativeConfig actualConfig,JsonElement actualAssembly)
    {
        if(actualConfig.ReadText("kind")!="scenery")throw new NotSupportedException("Original resource is not the supported ordinary scenery class.");
        var missing=MissingOwners(actualConfig);
        if(missing.Count>0)throw new NotSupportedException("READONLY original resource: "+string.Join(" | ",missing.Select(m=>m.Field+": "+m.ActualContract)));
        // Guard direct factory callers too, not just catalogue filtering.
        if(actualAssembly.GetProperty("meshTable").ValueKind!=JsonValueKind.Null||actualAssembly.GetProperty("nightMode").GetString()!="none"||actualAssembly.GetProperty("attachmentEntries").GetArrayLength()!=0||actualAssembly.GetProperty("onDemand").GetArrayLength()!=0)
            throw new NotSupportedException("READONLY original resource: actual mesh-table/night/attachment/on-demand lifetime is not the static instance owner.");
    }
}
#endif
