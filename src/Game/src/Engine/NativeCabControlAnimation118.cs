using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original animated-lever/dial1f3cdc fixed frames. These poses are
/// derived from the current vehicle's durable control values, with no clock or
/// save owner in this shared GPU view. Original KIN/SKEL supply every transform.</summary>
public sealed class NativeCabControlAnimation118
{
    private sealed record Bone(string Name,int Parent,NativeKinPose Rest);
    private sealed record Part(int MeshId,int Bone,int Vertices);
    private sealed record Slot(string Name,string Kind,Bone[] Bones,Part[] Parts,
        NativeKinPose[][] Frames,Matrix4[] World,NativeMeshSlotAnimation Holder);
    private readonly Dictionary<string,Slot> slots=new(StringComparer.Ordinal);
    private readonly Dictionary<int,Matrix4> poses=[];
    public string Interior {get;}
    public bool Admitted {get;private set;}
    public int SourcePartCount=>slots.Values.Sum(s=>s.Parts.Length);
    private NativeCabControlAnimation118(string interior)=>Interior=interior;

    public static NativeCabControlAnimation118? Load(string assetsDir,string interior)
    {
        if(interior!="523:55901")return null;
        string catalog=Path.Combine(assetsDir,"catalog");
        using var document=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(catalog,"cab_control_animation_resources118.json")));
        var root=document.RootElement;
        if(root.GetProperty("schema").GetString()!="trainzlab-original-cab-control-animation/1"||root.GetProperty("interior").GetString()!=interior)
            throw new InvalidDataException("Fixed cab animation has a different original interior.");
        void Check(string file,string property)
        {if(!Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(catalog,file)))).Equals(root.GetProperty(property).GetString(),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Original fixed cab animation binding changed: "+file);}
        Check("cab_control_sources.json","cabControlsSha256");Check("cab/523_55901/cab_manifest.json","cabManifestSha256");
        var definition=CabControlSources.Load(catalog).Interiors[interior];
        var result=new NativeCabControlAnimation118(interior);
        foreach(var row in root.GetProperty("slots").EnumerateArray())
        {
            string name=row.GetProperty("name").GetString()!;string kind=row.GetProperty("kind").GetString()!;
            if(!definition.Controls.TryGetValue(name,out var control)||control.Kind!=kind||kind is not("animated-lever" or "animated-dial")||control.Mesh!=row.GetProperty("mesh").GetString())
                throw new InvalidDataException("Fixed cab animation has no original animated control receiver.");
            string resourcePath=Path.GetFullPath(Path.Combine(catalog,row.GetProperty("kin").GetString()!));
            if(!resourcePath.StartsWith(Path.GetFullPath(catalog)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Fixed cab KIN escapes its source catalog.");
            var resource=NativeKinAnimation.Read(File.ReadAllBytes(resourcePath),row.GetProperty("kinSha256").GetString());
            var bones=row.GetProperty("bones").EnumerateArray().Select(b=>
            {
                var t=b.GetProperty("translation");var q=b.GetProperty("quaternion");
                return new Bone(b.GetProperty("name").GetString()!,b.GetProperty("parent").GetInt32(),
                    NativeKinMath.NormalizeV100(new(t[0].GetSingle(),t[1].GetSingle(),t[2].GetSingle()),new(q[0].GetSingle(),q[1].GetSingle(),q[2].GetSingle(),q[3].GetSingle())));
            }).ToArray();
            if(bones.Length==0||bones.Select(b=>b.Name).Distinct(StringComparer.Ordinal).Count()!=bones.Length||bones.Where((b,i)=>b.Parent< -1||b.Parent>=i).Any())
                throw new InvalidDataException("Invalid original fixed cab SKEL hierarchy.");
            var parts=row.GetProperty("parts").EnumerateArray().Select(p=>
            {
                string? parent=p.GetProperty("parent").GetString();int bone=parent is null?-1:Array.FindIndex(bones,b=>b.Name==parent);
                int mesh=p.GetProperty("meshId").GetInt32(),vertices=p.GetProperty("vertices").GetInt32();
                if(parent is not null&&bone<0||vertices<=0||!definition.PartControls.TryGetValue(mesh,out var receiver)||receiver!=name)
                    throw new InvalidDataException("Fixed cab part has no original control/SKEL receiver.");
                return new Part(mesh,bone,vertices);
            }).ToArray();
            if(parts.Length==0)throw new InvalidDataException("Original animated control has no model parts.");
            var channels=resource.Bones.Select((b,i)=>(b.Name,i)).ToDictionary(p=>p.Name,p=>p.i,StringComparer.Ordinal);
            var frames=new NativeKinPose[resource.FrameCount][];
            for(int frame=0;frame<frames.Length;frame++)frames[frame]=bones.Select(b=>
                b.Name.StartsWith("b.",StringComparison.Ordinal)&&channels.TryGetValue(b.Name,out int channel)?NativeKinMath.ParentRelative(resource.Frame(frame,channel),b.Rest):new NativeKinPose(Vector3.Zero,Quaternion.Identity)).ToArray();
            var animation=new NativeAnimationState{Rate=0,Flags=0x200,FrameCount=(uint)resource.FrameCount,Duration=resource.Duration,Fps=resource.FramesPerSecond};
            var holder=new NativeMeshSlotAnimation(animation,(uint)resource.FrameCount,0,-1,()=>{},modifierAvailable:false);
            result.slots.Add(name,new(name,kind,bones,parts,frames,new Matrix4[bones.Length],holder));
        }
        string[] expected=["reverser","fire_plates","waterglass_right","waterglass_left"];
        if(result.slots.Count!=expected.Length||expected.Any(n=>!result.slots.ContainsKey(n)))throw new InvalidDataException("Original fixed cab control inventory changed.");
        return result;
    }

    public void AdmitRenderedParts(IReadOnlyDictionary<int,int> renderedParts)
    {
        if(slots.Values.SelectMany(s=>s.Parts).Any(p=>!renderedParts.TryGetValue(p.MeshId,out int vertices)||vertices!=p.Vertices))
            throw new InvalidDataException("Fixed cab animation GPU parts differ from original KIN/SKEL binding.");
        foreach(var slot in slots.Values)slot.Holder.SetModifierAvailable(true);
        Admitted=true;
    }
    public void ReleaseRenderedParts()
    {Admitted=false;poses.Clear();foreach(var slot in slots.Values)slot.Holder.SetModifierAvailable(false);}

    public void Publish(CabControlRuntime controls)
    {
        if(controls.Source.Kuid!=Interior)throw new InvalidDataException("Fixed cab animation received another vehicle's interior.");
        poses.Clear();if(!Admitted)return;
        foreach(var slot in slots.Values)
        {
            if(!controls.Controls.TryGetValue(slot.Name,out var control)||control.Kind!=slot.Kind)throw new InvalidDataException("Fixed cab animation control disappeared.");
            // No raw setter has published a transform: retain original rest.
            // In particular, switching vehicles cannot retain the old cab pose.
            if(!control.TransformApplied)continue;
            float fraction=NativeCabControlPose.Lever(control.Value,control.Minimum,control.Maximum,0,0).Fraction;
            slot.Holder.SetFrame((float)unchecked(slot.Holder.SpecificationFrameCount-1)*fraction,0);
            var animation=slot.Holder.Animation!;
            for(int index=0;index<slot.Bones.Length;index++)
            {
                var bone=slot.Bones[index];var rest=bone.Rest;
                var delta=NativeKinMath.Sample(slot.Frames[(int)animation.FrameA][index],slot.Frames[(int)animation.FrameB][index],animation.Blend);
                var translated=NativeKinMath.Rotate(rest.Rotation,delta.Translation);
                var pose=new NativeKinPose(new(rest.Translation.X+translated.X,rest.Translation.Y+translated.Y,rest.Translation.Z+translated.Z),NativeKinMath.Multiply(rest.Rotation,delta.Rotation));
                // KIN100 has already converted these authored hinge rotations to active quaternions.
                Matrix4 local = slot.Name == "fire_plates"
                    ? NativeVehicleAnimationModel.RenderActiveKinMatrix98(pose)
                    : NativeVehicleAnimationModel.RenderMatrix(pose);
                slot.World[index]=bone.Parent>=0?local*slot.World[bone.Parent]:local;
            }
            foreach(var part in slot.Parts)poses.Add(part.MeshId,part.Bone<0?Matrix4.Identity:slot.World[part.Bone]);
        }
    }
    public Matrix4? PartPose(int meshId)=>Admitted&&poses.TryGetValue(meshId,out var pose)?pose:null;
}
