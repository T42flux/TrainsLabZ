using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>CPU-only original selection geometry. Never a GPU mesh or a durable source-clock owner.</summary>
public sealed class NativeCabCollisionProxies89
{
    public delegate bool Box(Vector3 origin,Vector3 direction,Vector3 min,Vector3 max,out float distance);
    public delegate bool Triangle(Vector3 origin,Vector3 direction,Vector3 a,Vector3 b,Vector3 c,out float distance);
    public sealed class Part
    {
        public required string Name {get;init;}
        public required string Parent {get;init;}
        public required string AttachmentPath {get;init;}
        public required int[] Anchors {get;init;}
        public required Matrix4 Relative {get;init;}
        public required Vector3[] Vertices {get;init;}
        public required uint[] Indices {get;init;}
        public required Vector3 Min {get;init;}
        public required Vector3 Max {get;init;}
        public Matrix4 Model {get;private set;}=Matrix4.Identity;
        internal void Bind(IReadOnlyDictionary<int,Matrix4> frames)
        {
            if(Anchors.Length==0||!frames.TryGetValue(Anchors[0],out var frame)||Anchors.Any(id=>!frames.TryGetValue(id,out var other)||other!=frame))
                throw new InvalidDataException("Original collision proxy has no unambiguous current parent frame: "+Name);
            Model=Relative*frame;
        }
    }
    private readonly List<Part> parts=[];
    public IReadOnlyList<Part> Parts=>parts;
    public void Bind(IReadOnlyDictionary<int,Matrix4> currentFrames)
    {foreach(var part in parts)part.Bind(currentFrames);}
    static Matrix4 Matrix(JsonElement row)
    {
        var a=row.EnumerateArray().Select(x=>x.GetSingle()).ToArray();
        if(a.Length!=16||a.Any(x=>!float.IsFinite(x)))throw new InvalidDataException("Invalid original proxy attachment matrix.");
        return new(a[0],a[1],a[2],a[3],a[4],a[5],a[6],a[7],a[8],a[9],a[10],a[11],a[12],a[13],a[14],a[15]);
    }
    static Vector3 Vector(JsonElement row)
    {var a=row.EnumerateArray().Select(x=>x.GetSingle()).ToArray();if(a.Length!=3||a.Any(x=>!float.IsFinite(x)))throw new InvalidDataException("Invalid original proxy vertex.");return new(a[0],a[1],a[2]);}
    public static NativeCabCollisionProxies89 Load(string assetsDir,string interior,IReadOnlyList<CabPartData> admitted)
    {
        var result=new NativeCabCollisionProxies89();string catalog=Path.Combine(assetsDir,"catalog");
        string path=Path.Combine(catalog,"cab",interior.Replace(':','_'),"cab_manifest.json");
        if(!File.Exists(path)&&interior!="523:55901")return result;
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var root=doc.RootElement;
        if(!root.TryGetProperty("collisionProxies",out var proxies)||proxies.GetArrayLength()==0)return result;
        // These original nested fixed-control resources are authenticated by the same manifest/control pins as the visual publisher.
        if(interior!="523:55901")throw new InvalidDataException("Original collision proxy attachment publisher is not recovered for "+interior);
        using var metadata=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(catalog,"cab_control_animation_resources118.json")));var binding=metadata.RootElement;
        if(binding.GetProperty("schema").GetString()!="trainzlab-original-cab-control-animation/1"||binding.GetProperty("interior").GetString()!=interior||root.GetProperty("asset").GetProperty("kuid").GetString()!=interior)
            throw new InvalidDataException("Original collision proxy catalogue identity differs.");
        void Pin(string file,string key)
        {if(!Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).Equals(binding.GetProperty(key).GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original proxy source binding changed.");}
        Pin(path,"cabManifestSha256");Pin(Path.Combine(catalog,"cab_control_sources.json"),"cabControlsSha256");
        var controls=CabControlSources.Load(catalog).Interiors[interior].Controls;
        var names=new HashSet<string>(StringComparer.Ordinal);
        foreach(var proxy in proxies.EnumerateArray())
        {
            string name=proxy.GetProperty("name").GetString()!,parent=proxy.GetProperty("parent").GetString()!,attachment=proxy.GetProperty("sourceAttachmentPath").GetString()!;
            if(!names.Add(name)||!controls.TryGetValue(name,out var definition)||definition.Kind!="collision-proxy"||!definition.AutoCreate||
                definition.Configuration.GetProperty("collision-parent").GetString()!=parent||definition.Configuration.GetProperty("att-parent").GetString()!=parent||proxy.GetProperty("control").GetString()!=parent||
                !proxy.GetProperty("sourceEntry").GetString()!.EndsWith('/'+definition.Mesh,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original proxy receiver differs from source.");
            string[] chain=attachment.Split('/');
            if(chain.Length!=2||!chain[0].StartsWith("a.",StringComparison.Ordinal)||chain[1]!=definition.Configuration.GetProperty("att").GetString())throw new InvalidDataException("Original proxy attachment hierarchy is unresolved.");
            string bone="b."+chain[0][2..];var slots=binding.GetProperty("slots").EnumerateArray().Where(s=>s.GetProperty("name").GetString()==parent).ToArray();
            if(slots.Length!=1)throw new InvalidDataException("Original proxy has no unique animated parent slot.");
            var slot=slots[0];var bones=slot.GetProperty("bones").EnumerateArray().ToArray();var world=new Matrix4[bones.Length];int anchor=-1;
            for(int i=0;i<bones.Length;i++)
            {
                var b=bones[i];var q=b.GetProperty("quaternion");var pose=NativeKinMath.NormalizeV100(Vector(b.GetProperty("translation")),new(q[0].GetSingle(),q[1].GetSingle(),q[2].GetSingle(),q[3].GetSingle()));
                int ancestor=b.GetProperty("parent").GetInt32();if(ancestor< -1||ancestor>=i)throw new InvalidDataException("Invalid original proxy parent skeleton.");
                var local=NativeVehicleAnimationModel.RenderMatrix(pose);world[i]=ancestor<0?local:local*world[ancestor];
                if(b.GetProperty("name").GetString()==bone){if(anchor>=0)throw new InvalidDataException("Ambiguous original proxy bone.");anchor=i;}
            }
            if(anchor<0||!float.IsFinite(world[anchor].Determinant)||MathF.Abs(world[anchor].Determinant)<1e-8f)throw new InvalidDataException("Original proxy bone is missing or singular.");
            int[] anchors=slot.GetProperty("parts").EnumerateArray().Where(p=>p.GetProperty("parent").GetString()==bone).Select(p=>p.GetProperty("meshId").GetInt32()).ToArray();
            if(anchors.Length==0||anchors.Any(id=>!admitted.Any(p=>p.MeshId==id&&p.ControlName==parent)))throw new InvalidDataException("Original proxy animated frame has no admitted source part.");
            // Exported ATCH is model-rest absolute. Remove the full rest-bone hierarchy exactly once before the current published parent Model.
            Matrix4 relative=Matrix(proxy.GetProperty("localMatrix"))*world[anchor].Inverted();
            foreach(var mesh in proxy.GetProperty("meshes").EnumerateArray())
            {
                var vertices=mesh.GetProperty("positions").EnumerateArray().Select(Vector).ToArray();var indices=mesh.GetProperty("indices").EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
                if(vertices.Length==0||indices.Length==0||indices.Length%3!=0||indices.Any(i=>i>=vertices.Length))throw new InvalidDataException("Invalid original proxy triangles.");
                var min=vertices.Aggregate(new Vector3(float.MaxValue),Vector3.ComponentMin);var max=vertices.Aggregate(new Vector3(float.MinValue),Vector3.ComponentMax);
                result.parts.Add(new(){Name=name,Parent=parent,AttachmentPath=attachment,Anchors=anchors,Relative=relative,Vertices=vertices,Indices=indices,Min=min,Max=max});
            }
        }
        return result;
    }
    public void Pick(Vector3 eye,Vector3 ray,IReadOnlyDictionary<string,CabControlRuntime.Control> controls,ref float nearest,ref CabControlRuntime.Control? selected,Box box,Triangle triangle)
    {
        foreach(var part in parts)
        {
            if(!controls.TryGetValue(part.Name,out var proxy)||!proxy.Visible||!proxy.TestsCollisions||proxy.CollisionParent!=part.Parent||!controls.TryGetValue(part.Parent,out var target)||!target.Visible)continue;
            if(DesktopCabInteraction16.Enabled&&DesktopCabInteraction16.EligibleTarget(proxy,controls) is null)continue;
            var inverse=part.Model.Inverted();var origin=Vector4.TransformRow(new Vector4(eye,1),inverse).Xyz;var direction=Vector4.TransformRow(new Vector4(ray,0),inverse).Xyz;
            if(!box(origin,direction,part.Min,part.Max,out float bound)||bound>nearest)continue;
            for(int i=0;i+2<part.Indices.Length;i+=3)
            {
                if(!triangle(origin,direction,part.Vertices[part.Indices[i]],part.Vertices[part.Indices[i+1]],part.Vertices[part.Indices[i+2]],out float distance)||distance>=nearest)continue;
                nearest=distance;selected=target is{PointerInteractive:true,Locked:false}?target:null;
            }
        }
    }
}
