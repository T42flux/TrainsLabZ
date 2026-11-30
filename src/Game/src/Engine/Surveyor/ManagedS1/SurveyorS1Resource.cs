using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

/// <summary>Resolved original S1 resource and its real converted mesh occurrences.
/// Only the original simple Hilux contract is admitted here. Other resources must
/// acquire their own constructor/script/snap/assembly contracts before admission.</summary>
public sealed partial class SurveyorS1Resource
{
// ROOT guarded member insertion into sealed SurveyorS1Resource, not a full-file
// replacement. Existing LoadHilux/hardcoded original hash checks remain intact.
private readonly Dictionary<int,string> _simpleGeometry18=new();
private static string GeometryHash18(TrainzLab.Assets.MeshData mesh)
{
    if (!BitConverter.IsLittleEndian)
        return GeometryHashBinaryWriter98(mesh);

    // Preserve the BinaryWriter stream: little-endian material, float and index words.
    Span<byte> material = stackalloc byte[sizeof(int)];
    System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(material, mesh.MaterialId);
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    hash.AppendData(material);
    hash.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(mesh.Vertices.AsSpan()));
    hash.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
    return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
}

private static string GeometryHashBinaryWriter98(TrainzLab.Assets.MeshData mesh)
{
    using var bytes = new MemoryStream();
    using (var writer = new BinaryWriter(bytes, System.Text.Encoding.UTF8, leaveOpen: true))
    {
        writer.Write(mesh.MaterialId);
        foreach (float value in mesh.Vertices) writer.Write(value);
        foreach (uint index in mesh.Indices) writer.Write(index);
    }
    return Convert.ToHexString(SHA256.HashData(bytes.ToArray())).ToLowerInvariant();
}
internal static SurveyorS1Resource FromOriginalSimple18(SurveyorNativeKuid key,byte[] exactConfig,System.Text.Json.JsonElement assembly,
    IReadOnlyList<TrainzLab.Assets.MeshData> actualMeshes,IReadOnlyDictionary<string,byte[]> originalMeshes)
{
    return FromOriginalSimpleCore26(key,exactConfig,assembly,actualMeshes,originalMeshes,null);
}
private static SurveyorS1Resource FromOriginalSimpleCore26(SurveyorNativeKuid key,byte[] exactConfig,JsonElement assembly,
    IReadOnlyList<TrainzLab.Assets.MeshData> actualMeshes,IReadOnlyDictionary<string,byte[]> originalMeshes,Action? dormantAdmission26)
{
    var config=new SurveyorNativeConfig(exactConfig);if(config.ReadText("kind")!="scenery")throw new NotSupportedException("Not a simple scenery definition.");
    var kuid=config.Fields.Single(f=>f.Name=="kuid");
    if(kuid.Kind==13)
    {if(config.ReadKuid("kuid")!=key)throw new System.IO.InvalidDataException("Actual original configuration/full wire KUID mismatch.");}
    else if(kuid.Kind==1&&kuid.Value.Length==4)
    {
        if(NativeBytes.U32(kuid.Value,0)!=key.Content)throw new System.IO.InvalidDataException("Original compact builtin content ID mismatch.");
        string directory=assembly.GetProperty("directory").GetString()??throw new System.IO.InvalidDataException("Missing source directory.");
        var parsed=TrainzLab.Backend.JaDatabase.ParseKuidFromPath(directory+"/config.chump");
        if(parsed is not {} identity||unchecked((uint)identity.User)!=key.PackedUser||unchecked((uint)identity.Content)!=key.Content)throw new System.IO.InvalidDataException("Original compact builtin directory/native wire key mismatch.");
    }
    else throw new NotSupportedException("Unsupported original KUID configuration type.");
#if TRAINZLAB_SURVEYOR_90S1
    if(dormantAdmission26 is null)TrainzLab.Engine.Surveyor.Backend24.SurveyorStaticResourceAdmission24.RequireMeshOnly(config,assembly);
    else dormantAdmission26();
#endif
    // Restricted to the shared simple JBOm factory and absence of authored
    // position/rotation-mode overrides. Explicit rotstep overrides are read from
    // original typed numeric bytes; the simple class default retains R15's step.
    uint step=0x3c8efa35;
    var rotation=config.Fields.Where(f=>f.Name=="rotstep").ToArray();
    if(rotation.Length>1)throw new System.IO.InvalidDataException("Duplicate original rotstep definition.");
    if(rotation.Length==1)
    {
        var field=rotation[0];if(field.Value.Length!=4||field.Kind is not (1 or 2))throw new NotSupportedException("Unknown original rotstep numeric type.");
        float degrees=field.Kind==1?NativeBytes.I32(field.Value,0):NativeBytes.F32(field.Value,0);
        if(!float.IsFinite(degrees)||degrees<0)throw new NotSupportedException("Unsupported original rotation step.");
        step=BitConverter.SingleToUInt32Bits(Multiply(degrees,BitConverter.UInt32BitsToSingle(0x3c8efa35)));
    }
    var pieces=new List<(int,TrainzLab.Assets.MeshData,bool)>();
    foreach(var row in assembly.GetProperty("meshes").EnumerateArray())
    {
        int id=row.GetProperty("meshId").GetInt32();string file=row.GetProperty("file").GetString()??throw new System.IO.InvalidDataException("Missing original mesh path.");
        if(id<0||id>=actualMeshes.Count||row.GetProperty("parent").ValueKind!=System.Text.Json.JsonValueKind.Null||row.GetProperty("nightMesh").GetBoolean()||!originalMeshes.TryGetValue(file,out var original)||original.Length==0)throw new NotSupportedException("Unresolved/advanced original mesh occurrence.");
        Validate(actualMeshes[id]);pieces.Add((id,actualMeshes[id],false));
    }
    if(pieces.Count==0||pieces.Select(p=>p.Item1).Distinct().Count()!=pieces.Count)throw new System.IO.InvalidDataException("Missing/duplicate simple scenery assembly occurrences.");
    // Some genuine legacy definitions (e.g. -10:227) have no username.
    // The port palette shows their ACTUAL source asset-filename instead; this
    // is only a label, never a resource-key/mesh/constructor substitution.
    string labelField=config.Fields.Any(f=>f.Name=="username")?"username":"asset-filename";
    var resource=new SurveyorS1Resource(key,config.ReadText(labelField),step,NativeBytes.Hash(exactConfig),pieces);
    foreach(var p in pieces)resource._simpleGeometry18.Add(p.Item1,GeometryHash18(p.Item2));
    return resource;
}



#if TRAINZLAB_SURVEYOR_90S1
    private TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorDormantSceneryScope26? _dormantScope26;
    internal void RequireResourceOwner26()=>_dormantScope26?.RequireActive();
    internal static SurveyorS1Resource FromOriginalDormantEditor26(SurveyorNativeKuid key,byte[] exactConfig,JsonElement assembly,
        IReadOnlyList<MeshData> actualMeshes,IReadOnlyDictionary<string,byte[]> originalMeshes,
        TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorDormantSceneryScope26 owningEditor)
    {
        ArgumentNullException.ThrowIfNull(owningEditor);
        var resource=FromOriginalSimpleCore26(key,exactConfig,assembly,actualMeshes,originalMeshes,
            ()=>owningEditor.RequireOriginal(key,exactConfig,assembly,originalMeshes));
        owningEditor.RequireGeometry(key,resource._simpleGeometry18.Values);
        resource._dormantScope26=owningEditor;return resource;
    }
#endif
    public static readonly SurveyorNativeKuid Hilux=new(31,uint.MaxValue);
    public SurveyorNativeKuid Key {get;}
    public string Name {get;}
    public uint YawStepBits {get;}
    public IReadOnlyList<(int MeshId,MeshData Mesh,bool Night)> Pieces {get;}
    public string ConfigSha256 {get;}
    private SurveyorS1Resource(SurveyorNativeKuid key,string name,uint step,string hash,List<(int,MeshData,bool)> pieces)
    {Key=key;Name=name;YawStepBits=step;ConfigSha256=hash;Pieces=pieces.AsReadOnly();}

    public static SurveyorS1Resource LoadHilux(string originalConfigFile,string assemblyFile,IReadOnlyList<MeshData> loadedMeshes)
    {
        byte[] config=File.ReadAllBytes(originalConfigFile);string hash=Convert.ToHexString(SHA256.HashData(config)).ToLowerInvariant();
        if(hash!="db31ed88c2b66aff526dc23f4cd2d2d8e5fb34147e72fe39fe15160b2d17637c")throw new InvalidDataException("S1 original Hilux config identity changed.");
        var original=new SurveyorNativeConfig(config);
        if(original.ReadText("kind")!="scenery"||original.ReadText("asset-filename")!="hilux")throw new InvalidDataException("Not the admitted original scenery resource.");
        using var doc=JsonDocument.Parse(File.ReadAllBytes(assemblyFile));
        var asset=doc.RootElement.GetProperty("assets").GetProperty("-1:31");
        if(asset.GetProperty("directory").GetString()!="hash-1F/kuid _1 31"||asset.GetProperty("nightMode").GetString()!="none"||asset.GetProperty("attachmentEntries").GetArrayLength()!=0||asset.GetProperty("onDemand").GetArrayLength()!=0)throw new NotSupportedException("S1 assembly needs a different lifetime/attachment contract.");
        var pieces=new List<(int,MeshData,bool)>();
        foreach(var row in asset.GetProperty("meshes").EnumerateArray())
        {
            int id=row.GetProperty("meshId").GetInt32();
            if(id<0||id>=loadedMeshes.Count||row.GetProperty("file").GetString()!="hilux.im"||row.GetProperty("parent").ValueKind!=JsonValueKind.Null)throw new InvalidDataException("S1 assembly mesh is not resolved in the current catalog.");
            var mesh=loadedMeshes[id];Validate(mesh);VerifyMesh(id,mesh);pieces.Add((id,mesh,row.GetProperty("nightMesh").GetBoolean()));
        }
        if(pieces.Count!=2||pieces.Select(p=>p.Item1).Distinct().Count()!=pieces.Count||pieces.Any(p=>p.Item3))throw new InvalidDataException("Incomplete original Hilux mesh assembly.");
        // Original S1 actual resource+270, confirmed in two independent root runs.
        return new(Hilux,original.ReadText("username"),0x3c8efa35,hash,pieces);
    }
    internal static void Validate(MeshData mesh)
    {
        if (mesh.Vertices.Length == 0 || mesh.Vertices.Length % MeshData.VertexStrideFloats != 0 ||
            mesh.Indices.Length == 0 || mesh.Indices.Length % 3 != 0 || mesh.Indices.Any(i => i >= mesh.VertexCount) ||
            (mesh.Vertices.Any(v => !float.IsFinite(v)) && !MatchesOriginalExceptionalMesh98(mesh)))
            throw new InvalidDataException("Invalid actual resource geometry.");
    }
    // These exact stock parts contain authored NaN UVs or normals but finite positions.
    // Keep their recorded vertex and index words. A malformed imported mesh still fails validation.
    private static bool MatchesOriginalExceptionalMesh98(MeshData mesh)
    {
        string? expected = mesh.Name switch
        {
            "Building_Terminus/*terminus*52132D8B*pillars*m.onetex" => "d45e70dec6214504aed67e87ac4d00e723eb1920b4064838b04c0edea97b1f51",
            "Station_Metro/*metro*41480E2B*platform*m.onetex" => "9af1ab05b1e5079be072406610cc514e311ac5924f7bb5e2f0174f5ed265a5a0",
            "Station_Metro_Single/*metro_single*23253911*platform*m.onetex" => "b6f45b749f41e755f58e7814342f2d46941170a03d183a59af3ea90232d73c19",
            _ => null,
        };
        if (expected is null) return false;
        using var geometry = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        geometry.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(mesh.Vertices.AsSpan()));
        geometry.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
        return Convert.ToHexString(geometry.GetHashAndReset()).Equals(expected, StringComparison.OrdinalIgnoreCase);
    }

    private static void VerifyMesh(int id,MeshData mesh)
    {
        string expected=id switch{160=>"cc0a17573f76291a6e62e833a00aa5b0a1a3e80596153efe4ff2632dfa37188a",161=>"bbd94c4d8923a9445b40a9f989951411a22eae04e389cb9ec7fdea344e59af09",_=>throw new InvalidDataException("Unproved original Hilux mesh identity.")};
        using var stream=new MemoryStream();using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))
        {writer.Write(mesh.MaterialId);foreach(float value in mesh.Vertices)writer.Write(value);foreach(uint index in mesh.Indices)writer.Write(index);}
        if(Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant()!=expected)throw new InvalidDataException("Original converted geometry/material identity changed.");
    }
    internal void ValidateResolved(){
#if TRAINZLAB_SURVEYOR_90S1
        RequireResourceOwner26();
#endif
        if(_validated97)return; // build97: Scene meshes do not change during an editor session; prove each resource once
        foreach(var p in Pieces){Validate(p.Mesh);if(_simpleGeometry18.Count==0)VerifyMesh(p.MeshId,p.Mesh);else if(!_simpleGeometry18.TryGetValue(p.MeshId,out var expected)||GeometryHash18(p.Mesh)!=expected)throw new InvalidDataException("Resolved original scenery geometry/material changed.");}
        _validated97=true;}
    // Separate methods prevent an optimizing JIT from fusing/retaining an
    // unrounded intermediate across the original binary32 operation boundaries.
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Divide(float a,float b)=>a/b;
    [MethodImpl(MethodImplOptions.NoInlining)] private static float AddHalf(float a)=>a+0.5f;
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Multiply(float a,float b)=>a*b;
    public uint SnapYaw(uint input)
    {
        float yaw=BitConverter.UInt32BitsToSingle(input),step=BitConverter.UInt32BitsToSingle(YawStepBits);NativeBytes.Finite(yaw);
        float result=step==0?yaw:Multiply(MathF.Floor(AddHalf(Divide(yaw,step))),step);NativeBytes.Finite(result);
        return BitConverter.SingleToUInt32Bits(result);
    }
}

/// <summary>Real resolved-resource owner. No unknown-key or placeholder fallback.
/// Source leases retain CPU resources through undo/redo; Scene owns GPU objects.</summary>
public sealed partial class SurveyorS1Catalog : IDisposable
{
    private readonly Dictionary<SurveyorNativeKuid,SurveyorS1Resource> _resources;
    private int _leases;private bool _disposed;
    public SurveyorS1Catalog(IEnumerable<SurveyorS1Resource> resources)=>_resources=resources.ToDictionary(r=>r.Key);
    public IReadOnlyList<SurveyorS1Resource> Palette {get{Ready();return _palette97??=_resources.Values.OrderBy(r=>r.Name,StringComparer.Ordinal).ToArray();}}
    private void Ready(){if(_disposed)throw new ObjectDisposedException(nameof(SurveyorS1Catalog));}
    public SurveyorS1Resource Resolve(SurveyorNativeKuid key)
    {
        Ready();if(!_resources.TryGetValue(key,out var value))throw new KeyNotFoundException("S1 resource is not admitted/resolved: "+key);
#if TRAINZLAB_SURVEYOR_90S1
        value.RequireResourceOwner26();
#endif
        return value;
    }
    internal IDisposable Retain(){Ready();_leases++;return new Lease(this);}
    private sealed class Lease : IDisposable
    {private SurveyorS1Catalog? _owner;internal Lease(SurveyorS1Catalog owner)=>_owner=owner;public void Dispose(){if(_owner is {} owner){owner._leases--;_owner=null;}}}
    public void Dispose(){if(_leases!=0)throw new InvalidOperationException("Live S1 source/history still retains catalog resources.");_disposed=true;}
}
