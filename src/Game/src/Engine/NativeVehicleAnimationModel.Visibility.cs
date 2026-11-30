using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class NativeVehicleAnimationModel
{
    private NativeVehicleMeshVisibility? _visibility;
    private bool _visibilityNeedsAdmission;
    private string _visibilityMetadataSha256="";
    private NativeVehicleVisibilityCatalogue? _visibilityCatalogue922;
    private string VisibilityFingerprint922(NativeVehicleMeshVisibility.Snapshot saved)
        =>saved.MetadataSha256!=_visibilityMetadataSha256&&_visibilityCatalogue922?.AcceptsMetadata922(saved.MetadataSha256)==true?saved.MetadataSha256:_visibilityMetadataSha256;
    private readonly Dictionary<int,int[]> _visibilityPartOwners=[];
    private readonly Dictionary<string,int> _visibilitySlotIndices=new(StringComparer.Ordinal);
    private readonly Dictionary<int,IReadOnlyList<float>> _slotPartAlphas=[];
    private Matrix4[] _visibilityPoseScratch=[];
    private float[] _visibilityAlphaScratch=[];
    public NativeVehicleMeshVisibility? Visibility=>_visibility;
    public void ConfigureVisibility(NativeVehicleVisibilityCatalogue? catalogue)
    {
        if(catalogue?.Find(Definition.Kuid) is not {} definition)return;
        if(_visibility is not null)
        {
            if(_visibilityMetadataSha256!=catalogue.MetadataSha256)throw new InvalidDataException("Cannot replace a live source visibility table.");
            return;
        }
        _visibilityMetadataSha256=catalogue.MetadataSha256;
        _visibilityCatalogue922=catalogue;
        for(int i=0;i<definition.Slots.Count;i++)_visibilitySlotIndices.Add(definition.Slots[i].Name,i);
        _visibility=new(definition,name=>_meshSlots.ContainsKey(name),
            name=>{if(_meshSlots.TryGetValue(name,out var slot))slot.Admit();},
            (name,preserveClock)=>
            {
                if(!_meshSlots.TryGetValue(name,out var slot))return;
                slot.Holder.SetModifierAvailable(false);
                if(!preserveClock)slot.Initialized=false;
            });
        int maximum=0;
        foreach(var part in Definition.Parts)
        {
            int[] owners=definition.Slots.Select((s,i)=>(s,i)).Where(p=>p.s.Parts.Contains(part.Ordinal)).Select(p=>p.i).ToArray();
            if(owners.Length==0)continue;
            _visibilityPartOwners.Add(part.Ordinal,owners);maximum=Math.Max(maximum,owners.Length);
        }
        _visibilityPoseScratch=new Matrix4[maximum];_visibilityAlphaScratch=new float[maximum];
    }
    public void PollMeshVisibilityResources(Func<int,bool> partResident)
    {
        if(_visibility is not {} visibility)return;
        long acquired=visibility.Acquisitions,released=visibility.Releases;
        visibility.PollResources(partResident);
        if(Ready&&(_visibilityNeedsAdmission||acquired!=visibility.Acquisitions||released!=visibility.Releases))
        {_visibilityNeedsAdmission=false;AdmitCargoQueues();PublishPose();}
    }
    public bool SetMeshVisible(string name,bool visible,float duration)
    {
        if(_visibility is null)return false;
        if(!_visibilitySlotIndices.TryGetValue(name,out int index))return true;
        if(visible&&_visibility.Definition.Slots[index].Parts.Count==0)return false;
        _visibility.SetVisible(name,visible,duration);PublishPose();return true;
    }
    public void SetMeshGlobalVisible(bool visible,float duration)
    {
        if(_visibility is null)throw new InvalidOperationException("Original per-slot visibility table is absent.");
        _visibility.SetGlobalVisible(visible,duration);PublishPose();
    }
    /// <summary>Aligned with PartInstancePoses. Null retains the legacy
    /// fully opaque occurrence. Alpha belongs to this slot, never its material.</summary>
    public IReadOnlyList<float>? PartInstanceOpacities(int ordinal)=>Ready?_slotPartAlphas.GetValueOrDefault(ordinal):null;
    private void PublishVisibilityPoses()
    {
        var visibility=_visibility!;
        foreach(var part in Definition.Parts)
        {
            if(!_visibilityPartOwners.TryGetValue(part.Ordinal,out var owners))continue;
            Matrix4 original=_parts[part.Ordinal]??Matrix4.Identity;int count=0;
            foreach(int i in owners)
            {
                float alpha=visibility.Opacity(i);if(!(alpha>0))continue;
                string name=visibility.Definition.Slots[i].Name;
                Matrix4 pose=_meshSlots.TryGetValue(name,out var slot)?slot.Pose(part.Parent):original;
                _visibilityPoseScratch[count]=pose;_visibilityAlphaScratch[count++]=alpha;
            }
            var prior=_slotPartInstances.GetValueOrDefault(part.Ordinal);var priorAlpha=_slotPartAlphas.GetValueOrDefault(part.Ordinal);
            bool samePose=prior is not null&&prior.Count==count,sameAlpha=priorAlpha is not null&&priorAlpha.Count==count;
            for(int i=0;samePose&&i<count;i++)samePose=prior![i]==_visibilityPoseScratch[i];
            for(int i=0;sameAlpha&&i<count;i++)sameAlpha=priorAlpha![i]==_visibilityAlphaScratch[i];
            if(!samePose)_slotPartInstances[part.Ordinal]=Array.AsReadOnly(_visibilityPoseScratch.AsSpan(0,count).ToArray());
            if(!sameAlpha)_slotPartAlphas[part.Ordinal]=Array.AsReadOnly(_visibilityAlphaScratch.AsSpan(0,count).ToArray());
            if(count>0)_parts[part.Ordinal]=_visibilityPoseScratch[0];
        }
        foreach(var slot in _meshSlots.Values)
        {
            slot.Visible=_visibilitySlotIndices.TryGetValue(slot.Definition.Name,out int index)&&visibility.Opacity(index)>0;
        }
    }
}
