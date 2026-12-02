using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private sealed record IndustryPart922(int Offset,string Slot,string? Parent,Matrix4 SlotMatrix);
    private sealed record IndustryDraw922(IndustryPart922 Part,SceneryBatch Batch,int Slot,MeshData Source,Matrix4 Placement);
    private Dictionary<int,IndustryPart922>? industryParts922;
    private readonly List<IndustryDraw922> industryDraws922=[];
    internal Func<int,IndustryRuntime922?>? IndustryRuntimeProvider922 {get;set;}
    private readonly Dictionary<int,IndustryParticles922> industryParticles922=[];
    private NativeOriginalRandom? industryParticleRandom922;
    private double? industryParticleClock922;
    internal IReadOnlyList<EngineSmokeParticle> IndustryParticleDraw922 {get;private set;}=[];
    internal void SetIndustryPfx922(NativeIndustrySource83.Industry owner,string message)
    {
        if(!industryParticles922.TryGetValue(owner.RecordOffset,out var system))
        {
            // One explicit presentation RNG per scene, never the authoritative
            // simulation RNG or a private generator per emitter.
            industryParticleRandom922??=new NativeOriginalRandom(checked((uint)owner.RecordId));
            industryParticles922.Add(owner.RecordOffset,system=new(owner,industryParticleRandom922));
        }
        system.Command(message);
    }
    internal void TickIndustryPfx922(double clock,double day)
    {
        float dt=industryParticleClock922 is double old?(float)(clock-old):0;if(dt<0)throw new InvalidDataException("Industry PFX clock rewound without restoration.");industryParticleClock922=clock;
        foreach(var system in industryParticles922.Values)system.Tick(dt,clock,day);IndustryParticleDraw922=industryParticles922.Values.SelectMany(s=>s.Draw()).ToArray();
    }
    private void BindIndustryVisual922(SceneAssets assets,int index,SceneryBatch batch,int slot,MeshData source,Matrix4 placement)
    {
        if(assets.Placements[index] is { IndustryRecordOffset98: int offset, IndustryBone98: string bone })
        {
            industryDraws922.Add(new(new(offset,"default",bone,Matrix4.Identity),batch,slot,source,placement));
            return;
        }
        if(industryParts922 is null)
        {
            industryParts922=[];string path=Path.Combine(assets.AssetsDir,"maps",assets.MapId,"industry_visuals922.json");if(!File.Exists(path))return;
            using var doc=JsonDocument.Parse(File.ReadAllBytes(path));if(doc.RootElement.GetProperty("schema").GetString()!="original-industry-visuals/922")throw new InvalidDataException("Unknown industry source visual schema.");
            foreach(var p in doc.RootElement.GetProperty("parts").EnumerateArray())
            {
                int pi=p.GetProperty("placementIndex").GetInt32(),mid=p.GetProperty("meshId").GetInt32();
                if(pi<0||pi>=assets.Placements.Count||assets.Placements[pi].MeshId!=mid)throw new InvalidDataException("Industry source visual placement/mesh mismatch.");
                var position=p.GetProperty("slotPosition").EnumerateArray().Select(v=>v.GetSingle()).ToArray();var r=p.GetProperty("slotOrientation").EnumerateArray().Select(v=>v.GetSingle()).ToArray();if(position.Length!=3||r.Length!=9||position.Concat(r).Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Invalid original industry slot attachment.");
                var m=VehicleBoneCatalogue.ToRenderMatrix(new(position[0],position[1],position[2]),r[0],r[1],r[2],r[3],r[4],r[5],r[6],r[7],r[8]);
                industryParts922.Add(pi,new(p.GetProperty("recordOffset").GetInt32(),p.GetProperty("slot").GetString()!,p.GetProperty("parent").GetString(),m));
            }
        }
        if(industryParts922.TryGetValue(index,out var part))industryDraws922.Add(new(part,batch,slot,source,placement));
    }
    private void UpdateIndustryVisuals922()
    {
        if(IndustryRuntimeProvider922 is not{}provider)return;
        foreach(var binding in industryDraws922)
        {
            var p=binding.Part;var runtime=provider(p.Offset);if(runtime is null)continue;
            if(runtime.Animations.Pose(p.Slot,p.Parent)is not{}pose)continue;
            Matrix4 model=pose*p.SlotMatrix*binding.Placement;binding.Batch.Models[binding.Slot]=model;
            (binding.Batch.WorldMin[binding.Slot],binding.Batch.WorldMax[binding.Slot])=TransformAabb(binding.Source.AabbMin,binding.Source.AabbMax,model);
        }
    }
}
