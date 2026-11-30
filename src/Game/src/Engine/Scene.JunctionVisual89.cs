using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private sealed class JunctionVisual89
    {
        public required NativeJunctionVisualDefinition89 Definition;
        public required SceneryBatch[] Batches;
        public required int[] Slots;
        public uint? Knot;
        public int Mode=-1;
        public sbyte LastState=sbyte.MinValue;
    }
    private Dictionary<int,NativeJunctionVisualDefinition89>? _junctionDefinitions89;
    private readonly List<JunctionVisual89> _junctionVisuals89=new();
    private readonly Dictionary<int,(SceneryBatch Batch,int Fill)> _junctionModeBatches89=new();
    public int JunctionVisualCount89=>_junctionVisuals89.Count;
    public int JunctionVisualChanges89 {get;private set;}

    private void BindJunctionVisual89(SceneAssets assets,int placementIndex,SceneryPlacementData placement,
        SceneryBatch initial,int slot,Matrix4 model)
    {
        if(_junctionDefinitions89 is null)
        {
            _junctionDefinitions89=NativeJunctionVisualCatalogue89.Load(assets);
            if(assets.NativeRemainingPlan93 is null && assets.NativeCompletion93 is not null)
                foreach(var pair in NativeCompletionBindings93.Require(assets).Junctions.Visuals)
                    if(!_junctionDefinitions89.TryAdd(pair.Key,pair.Value))throw new InvalidDataException("Current native junction visual duplicates an original placement owner.");
        }
        if(!_junctionDefinitions89.TryGetValue(placementIndex,out var definition))return;
        if(placement.MeshId!=definition.ModeMeshes[0])
            throw new InvalidDataException("Original junction mode0 placement mesh differs.");
        int count=definition.ModeMeshes.Length;
        var batches=new SceneryBatch[count];var slots=new int[count];batches[0]=initial;slots[0]=slot;
        initial.HiddenSlots89??=new bool[initial.Count];
        for(int i=1;i<count;i++)
        {
            int meshId=definition.ModeMeshes[i];
            var source=assets.Meshes[meshId];
            var bounds=TransformAabb(source.AabbMin,source.AabbMax,model);
            if(!_junctionModeBatches89.TryGetValue(meshId,out var shared))
            {
                int capacity=_junctionDefinitions89.Values.Count(d=>d.ModeMeshes.Skip(1).Contains(meshId));
                var batch=new SceneryBatch
                {
                    Mesh=new InstancedMesh(source.Vertices,source.Indices,MeshData.VertexStrideFloats,capacity),
                    Material=Materials[source.MaterialId],Models=new Matrix4[capacity],WorldMin=new Vector3[capacity],WorldMax=new Vector3[capacity],
                    MeshName=source.Name,HiddenSlots89=Enumerable.Repeat(true,capacity).ToArray()
                };
                shared=(batch,0);SceneryBatches.Add(batch);
            }
            int alternateSlot=shared.Fill;
            shared.Batch.Models[alternateSlot]=model;
            shared.Batch.WorldMin[alternateSlot]=bounds.Item1;shared.Batch.WorldMax[alternateSlot]=bounds.Item2;
            _junctionModeBatches89[meshId]=(shared.Batch,alternateSlot+1);
            batches[i]=shared.Batch;slots[i]=alternateSlot;
        }
        _junctionVisuals89.Add(new(){Definition=definition,Batches=batches,Slots=slots});
    }

    /// <summary>Poll committed source bytes at presentation, including paused
    /// manual changes and cold restore. Never requests or changes a point.</summary>
    public void UpdateJunctionVisual89()
    {
        if(Network.JunctionController is not {} owner||Assets.AuthoredRoute is not {} route)return;
        foreach(var visual in _junctionVisuals89)
        {
            var d=visual.Definition;
            if(visual.Knot is null)
            {
                if(!owner.TryResolveLeverKnot(d.Handle,d.Distance,d.Forward,out uint knot))continue;
                visual.Knot=knot;
            }
            uint id=visual.Knot.Value;
            sbyte state=owner.Branch(id);
            if(state==visual.LastState)continue;
            if(!NativeJunctionDisplay.TryCode(route,id,d.Handle,d.Forward,state,out int code))continue;
            int mode=NativeJunctionVisual89.MeshMode(code,d.ModeMeshes.Length);
            visual.LastState=state;
            if(mode==visual.Mode)continue;
            for(int i=0;i<visual.Batches.Length;i++)visual.Batches[i].HiddenSlots89![visual.Slots[i]]=i!=mode;
            visual.Mode=mode;JunctionVisualChanges89++;
        }
    }
}
