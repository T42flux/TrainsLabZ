#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Original MOJunctionSpec provider, separate from ordinary/dormant
/// scenery admission. Reads this route's full region reference before selection.</summary>
public sealed partial class SurveyorJunctionResource27
{
    public SurveyorNativeKuid Key{get;}
    public string ConfigSha256{get;}
    public IReadOnlyList<(int MeshId,MeshData Mesh)> Modes{get;}
    private readonly byte[] _config;
    private readonly string[] _geometry;
    private readonly Func<bool> _exclusive;
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private SurveyorJunctionResource27(SurveyorNativeKuid key,byte[] config,List<(int,MeshData)> modes,Func<bool> exclusive)
    {Key=key;_config=(byte[])config.Clone();ConfigSha256=NativeBytes.Hash(config);Modes=modes.AsReadOnly();_geometry=modes.Select(p=>Geometry(p.Item2)).ToArray();_exclusive=exclusive;RequireActive();}
    public byte[] OriginalConfig(){RequireActive();return (byte[])_config.Clone();}
    private long _geometryChecked97f10=long.MinValue/2; // build97-fix10
    internal void RequireActive()
    {if(Environment.CurrentManagedThreadId!=_thread||!_exclusive())throw new InvalidOperationException("MOJunction factory has no live exclusive editor owner.");if(Environment.TickCount64-_geometryChecked97f10<5000)return;for(int i=0;i<Modes.Count;i++)if(Geometry(Modes[i].Mesh)!=_geometry[i])throw new InvalidDataException("Live MOJunction resource geometry/material changed.");_geometryChecked97f10=Environment.TickCount64;}
    private static string Geometry(MeshData mesh)
    {using var b=new MemoryStream();using(var w=new BinaryWriter(b,System.Text.Encoding.UTF8,true)){w.Write(mesh.MaterialId);foreach(float v in mesh.Vertices)w.Write(v);foreach(uint i in mesh.Indices)w.Write(i);}return NativeBytes.Hash(b.ToArray());}
    public static SurveyorJunctionResource27 Load(byte[] actualRouteConfig,string resources,string assemblyFile,IReadOnlyList<MeshData> meshes,Func<bool> exclusive)
    {
        var route=new SurveyorNativeConfig(actualRouteConfig);var region=route.ReadKuid("region");
        byte[] regionBytes=ReadOriginalRegion27(region);var regionConfig=new SurveyorNativeConfig(regionBytes);
        if(regionConfig.ReadKuid("kuid")!=region||regionConfig.ReadText("kind")!="region")throw new InvalidDataException("Original region identity/type mismatch.");
        var selected=regionConfig.ReadKuid("defaultjunction");
        if(selected!=new SurveyorNativeKuid(100553,uint.MaxValue))throw new NotSupportedException("Original region default junction requires its own MOJunctionSpec provider: "+selected);
        using var json=JsonDocument.Parse(File.ReadAllBytes(assemblyFile));
        if(json.RootElement.GetProperty("schema").GetString()!="source-scenery-assembly/1")throw new InvalidDataException("Unknown original junction assembly schema.");
        string key=$"{unchecked((int)selected.PackedUser)}:{selected.Content}";
        if(!json.RootElement.GetProperty("assets").TryGetProperty(key,out var assembly))throw new NotSupportedException("Selected region default MOJunction resource absent from actual map assembly: "+selected);
        const string directory="hash-40/kuid _1 100553";
        if(assembly.GetProperty("directory").GetString()!=directory||assembly.GetProperty("archive").GetString()!="Base.ja"||assembly.GetProperty("nightMode").GetString()!="none"||assembly.GetProperty("attachmentEntries").GetArrayLength()!=0)throw new NotSupportedException("Unreviewed MOJunction resource/attachment/night provider.");
        if(!assembly.GetProperty("onDemand").EnumerateArray().Select(e=>e.GetString()).SequenceEqual(new[]{"mode1"}))throw new NotSupportedException("Unreviewed MOJunction on-demand mode lifecycle.");
        byte[] config=File.ReadAllBytes(Path.Combine(resources,directory,"config.chump"));
        if(NativeBytes.Hash(config)!="e943692f8785ee3839e13bc8ec3ba77b1c4931a3a7667a3f62834bf200670055")throw new InvalidDataException("Original MOJunction config changed.");
        var parsed=new SurveyorNativeConfig(config);
        if(parsed.ReadKuid("kuid")!=selected||parsed.ReadText("kind")!="mojunction")throw new InvalidDataException("Original MOJunctionSpec full resource key/type mismatch.");
        // Two real original modes; mode1 is NOT discarded as unsupported/on-demand.
        var modes=new List<(int,MeshData)>();
        foreach(string file in new[]{"lever1.im","lever2.im"})
        {
            var rows=assembly.GetProperty("meshes").EnumerateArray().Where(r=>r.GetProperty("file").GetString()==file).ToArray();
            if(rows.Length!=1||rows[0].GetProperty("parent").ValueKind!=JsonValueKind.Null||rows[0].GetProperty("nightMesh").GetBoolean())throw new InvalidDataException("Incomplete/advanced original junction mode assembly.");
            int id=rows[0].GetProperty("meshId").GetInt32();if(id<0||id>=meshes.Count)throw new InvalidDataException("Junction mode is outside the actual loaded mesh catalogue.");
            var mesh=meshes[id];if(mesh.Vertices.Length==0||mesh.Vertices.Length%8!=0||mesh.Indices.Length==0||mesh.Indices.Length%3!=0||mesh.Vertices.Any(v=>!float.IsFinite(v))||mesh.Indices.Any(i=>i>=mesh.Vertices.Length/8))throw new InvalidDataException("Invalid actual junction geometry.");
            RequireOriginalMode27(file,File.ReadAllBytes(Path.Combine(resources,directory,file)),Geometry(mesh));modes.Add((id,mesh));
        }
        if(assembly.GetProperty("meshes").GetArrayLength()!=2)throw new NotSupportedException("Additional junction mode requires its proper provider.");
        return new(selected,config,modes,exclusive);
    }
    internal byte[] Construct(uint id,SurveyorNativeCoordinate position,uint yaw,byte layer,uint handle,bool forward,uint distanceBits=0)
    {
        RequireActive();if(id>=1000000||handle==uint.MaxValue||layer is >=64 and <128 or >=192)throw new InvalidDataException("Invalid actual junction identity/bank/attachment.");
        float distance = BitConverter.UInt32BitsToSingle(distanceBits);
        // This writer carries a distance from the coordinate's facing end.
        // The live graph validates the length before writing a full-span pose.
        if (distanceBits != 0 && (!float.IsFinite(distance) || distance <= 0))
            throw new InvalidDataException("Junction factory requires a start or end track coordinate.");
        NativeBytes.Finite(position.X);NativeBytes.Finite(position.Y);NativeBytes.Finite(position.Z);NativeBytes.Finite(BitConverter.UInt32BitsToSingle(yaw));
        if(position.X<0||position.X>=720||position.Y<0||position.Y>=720)throw new InvalidDataException("Junction actor pose is not normalized.");
        // Original common MapObject4/Actor1 constructor (same common base as S1),
        // no fabricated script properties/name. Trackside writer4bd058 owns the
        // suffix: version2, primary window, coordinate0/u32 forward, two bytes.
        var prefix=new byte[44];NativeBytes.U32(prefix,0,4);NativeBytes.U32(prefix,4,0xff000000);prefix[9]=1;position.Bytes().CopyTo(prefix,10);NativeBytes.U32(prefix,26,yaw);prefix[38]=layer;NativeBytes.U32(prefix,39,1);
        // Base constructor4ba08c: inner0, outer20, both policy words0. Junction
        // initialized classification includes primary-window0x4000. Controller
        // specific version100 data is a different stream and is NOT appended.
        return new SurveyorJunctionWire25(id,Key.Content,Key.PackedUser,prefix,true,0,0x41a00000,handle,distanceBits,forward,0,0).Encode();
    }
    internal void ValidateCreated(byte[] actualRecord)
    {
        RequireActive();var row=SurveyorJunctionWire25.Read(actualRecord);
        if(new SurveyorNativeKuid(row.Content,row.PackedUser)!=Key)throw new InvalidDataException("Created junction resource differs from its region provider.");
        if(row.MapObjectPrefix.Length!=44)throw new InvalidDataException("Created junction no longer has its actual constructor prefix.");
        var prefix=row.MapObjectPrefix;var position=SurveyorNativeCoordinate.Read(prefix,10);uint yaw=NativeBytes.U32(prefix,26);byte layer=prefix[38];
        if(!actualRecord.AsSpan().SequenceEqual(Construct(row.Id,position,yaw,layer,row.Handle,row.Forward,row.DistanceBits)))throw new InvalidDataException("Junction payload changed outside its actual factory constructor.");
    }
}
#endif
