using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine;

/// <summary>Existing ORIGINAL admitted mesh-only route actors: translation/yaw only.
/// Uses the actual source-ID/mesh-occurrence join and actual Scene batch consumer.
/// No new/deleted actors, resources, script/track/terrain/layer/opaque edits.</summary>
public sealed class UserSceneryPoseConversion93
{
    private readonly byte[] originalObs,editedObs,mapping,routeLayers,sessionLayers;
    private readonly Dictionary<SurveyorNativeKuid,UserStaticSceneryResource93> resources;
    private readonly string assemblyPath,assemblyHash;
    private readonly uint[] moved;
    public UserScenerySoundPosePlan93? SoundPlan {get;}
    public string SceneAssetsRoot {get;}
    public string MapId {get;}
    public string OriginalObsSha256 {get;}
    public string EditedObsSha256 {get;}
    public IReadOnlyList<uint> ActorIds=>Array.AsReadOnly(moved);
    private UserSceneryPoseConversion93(string root,string map,byte[] before,byte[] after,byte[] mapBytes,
        byte[] layers,byte[] overrides,Dictionary<SurveyorNativeKuid,UserStaticSceneryResource93> resourceOwners,string assembly,uint[] ids,UserScenerySoundPosePlan93? soundPlan)
    {
        SceneAssetsRoot=Path.GetFullPath(root);MapId=map;originalObs=(byte[])before.Clone();editedObs=(byte[])after.Clone();mapping=(byte[])mapBytes.Clone();
        routeLayers=(byte[])layers.Clone();sessionLayers=(byte[])overrides.Clone();resources=resourceOwners;moved=ids;
        assemblyPath=assembly;assemblyHash=Hash(File.ReadAllBytes(assembly));
        SoundPlan=soundPlan;
        OriginalObsSha256=Hash(before);EditedObsSha256=Hash(after);
    }
    internal static UserSceneryPoseConversion93 Prepare(string assetsRoot,string sceneRoot,string map,
        JsonElement descriptor,IReadOnlyDictionary<string,string> pins,IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> edited,UserWaterConversion93? water=null,UserTerrainHeightConsumer93? height=null)
    {
        if(original.Count!=edited.Count||original.Any(p=>!edited.ContainsKey(p.Key)))throw new NotSupportedException("Scenery pose conversion cannot create/delete native members.");
        water?.RequireCurrentNative(edited);height?.Proof.RequireNative(edited);
        foreach(var file in original)
            if(file.Key!="route/mapfile.obs"&&!file.Value.AsSpan().SequenceEqual(edited[file.Key])&&!(file.Key=="route/mapfile.gnd"&&(water is not null||height is not null)))
                throw new NotSupportedException("Unconverted native domain: "+file.Key);
        string Pinned(string relative)
        {
            if(relative.Contains(':')||relative.Contains('\\')||relative.Contains(".tzarc",StringComparison.OrdinalIgnoreCase)||relative.Split('/').Any(p=>p is "" or "." or ".."))throw new InvalidDataException("Unsafe original scenery input.");
            string path=Path.GetFullPath(Path.Combine(assetsRoot,relative));UserSessionRegistry93.NoLinks(path);
            if(!pins.TryGetValue(path,out var expected)||Hash(File.ReadAllBytes(path))!=expected)throw new InvalidDataException("Scenery input is not an exact pinned original: "+relative);return path;
        }
        string sceneObs=Pinned(descriptor.GetProperty("sceneObs").GetString()!);
        if(!File.ReadAllBytes(sceneObs).AsSpan().SequenceEqual(original["route/mapfile.obs"]))throw new NotSupportedException("This scene uses a different native OBS cohort; no placement remapping is inferred.");
        string mapPath=Pinned(descriptor.GetProperty("mapping").GetString()!),assembly=Pinned(descriptor.GetProperty("assembly").GetString()!);
        string resourceRoot=descriptor.GetProperty("resources").GetString()!;
        using var assemblyDocument=JsonDocument.Parse(File.ReadAllBytes(assembly));
        var resourceOwners=new Dictionary<SurveyorNativeKuid,UserStaticSceneryResource93>();
        UserScenerySoundPosePlan93? soundPlan=null;
        var soundResources=new Dictionary<SurveyorNativeKuid,UserScenerySoundResource93>();
        UserScenerySoundResource93 AdmitSound(SurveyorNativeKuid key,string configHash)
        {
            soundPlan??=new UserScenerySoundPosePlan93(sceneRoot,map);
            var proof=soundPlan.AdmitResource(key,configHash);soundResources[key]=proof;return proof;
        }
        // An asset with a source script/trackside owner is NOT visual-only.
        using var scripts=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(sceneRoot,"maps",map,TracksideObjectSource.FileName)));
        var old=new SurveyorNativeRecords(original["route/mapfile.obs"],0,9);var next=new SurveyorNativeRecords(edited["route/mapfile.obs"],0,9);
        byte[] mapBytes=File.ReadAllBytes(mapPath);var bindings=new SurveyorSceneBindings(old.Encode(),mapBytes,Hash(old.Encode()),Hash(mapBytes));
        using var actualMapping=JsonDocument.Parse(mapBytes);
        if(old.EndOffset!=original["route/mapfile.obs"].Length||next.EndOffset!=edited["route/mapfile.obs"].Length||
            !old.Records.SequenceEqual(next.Records))throw new NotSupportedException("Actor population/order/IDs/resource/tag/extents changed; only existing pose slots are supported.");
        var restore=new SurveyorNativeRecords(next.Encode(),0,9);var ids=new List<uint>();
        foreach(var row in old.Records)
        {
            if(original["route/mapfile.obs"].AsSpan(row.PayloadOffset,row.PayloadLength).SequenceEqual(edited["route/mapfile.obs"].AsSpan(row.PayloadOffset,row.PayloadLength)))continue;
            // BOTH are positively decoded by the existing ReadActor codec:
            // JBOm MapObject4 and the41-byte sbom scenery-base1 payload. Existing
            // occurrence transforms are consumed; no constructor/class is invented.
            if(row.Tag is not(0x6d4f424a or 0x6d6f6273))throw new NotSupportedException("Unconverted actor class "+row.Id+" / "+row.Asset+"; no decoded existing scenery pose contract.");
            if(!resourceOwners.ContainsKey(row.Asset))
            {
                string resourceKey=unchecked((int)row.Asset.PackedUser)+":"+row.Asset.Content;
                if(scripts.RootElement.GetProperty("objects").EnumerateArray().Any(o=>o.TryGetProperty("asset",out var asset)&&asset.TryGetProperty("kuid",out var k)&&k.GetString()==resourceKey))
                    throw new NotSupportedException("Resource has a current script/trackside owner: "+resourceKey);
                if(!assemblyDocument.RootElement.GetProperty("assets").TryGetProperty(resourceKey,out var asset))throw new InvalidDataException("No exact source assembly for resource "+resourceKey);
                resourceOwners.Add(row.Asset,UserStaticSceneryResource93.Read(row.Asset,asset,resourceRoot,Pinned,AdmitSound));
            }
            var a=old.ReadActor(row.Id);var b=next.ReadActor(row.Id);
            if(a.Layer!=b.Layer||a.Rotation1Bits!=b.Rotation1Bits||a.Rotation2Bits!=b.Rotation2Bits||
                !a.TypeSpecificBytes.AsSpan().SequenceEqual(b.TypeSpecificBytes)||a.Position.SectorX!=b.Position.SectorX||a.Position.SectorY!=b.Position.SectorY||
                b.Position.X<0||b.Position.X>=720||b.Position.Y<0||b.Position.Y>=720||
                !float.IsFinite(b.Position.X)||!float.IsFinite(b.Position.Y)||!float.IsFinite(b.Position.Z)||!float.IsFinite(BitConverter.UInt32BitsToSingle(b.YawBits)))
                throw new NotSupportedException("Actor "+row.Id+" changed layer/pitch-roll/name/opaque data or needs unsupported sector normalization.");
            if(a.YawBits!=b.YawBits&&(a.Rotation1Bits!=0||a.Rotation2Bits!=0))throw new NotSupportedException("Nonzero pitch/roll yaw order has no admitted consumer.");
            if(!bindings.Actors.Any(x=>x.Key==new SurveyorActorKey(false,row.Id)))throw new InvalidDataException("Moved actor has no actual source placement join.");
            if(soundResources.TryGetValue(row.Asset,out var sound))
                soundPlan!.Add(sound,row,a,b,bindings.Actor(new SurveyorActorKey(false,row.Id)).PlacementIndices,
                    actualMapping.RootElement.GetProperty("records").EnumerateArray().Single(r=>r.GetProperty("recordId").GetUInt32()==row.Id));
            restore.SetActorPose(row.Id,a.Position,a.YawBits,a.Layer);ids.Add(row.Id);
        }
        if(ids.Count==0||!restore.Encode().AsSpan().SequenceEqual(old.Encode()))throw new InvalidDataException("Edited OBS contains unconverted bytes beyond admitted existing poses.");
        bindings.ValidateCompatiblePoseObjects(next);
        soundPlan?.Seal();
        return new(sceneRoot,map,old.Encode(),next.Encode(),mapBytes,original["route/mapfile.lyr"],original["session/profile.lyr"],resourceOwners,assembly,ids.ToArray(),soundPlan);
    }
    public UserScenerySceneBinding93 BindActualSceneAssets(SceneAssets assets)
    {
        if(assets.MapId!=MapId||Path.GetFullPath(assets.AssetsDir)!=SceneAssetsRoot)throw new InvalidDataException("Converted scenery belongs to another actual source scene.");
        return BindActualSource(assets.Meshes,assets.Placements);
    }
    public UserScenerySceneBinding93 BindActualSource(IReadOnlyList<MeshData> meshes,IReadOnlyList<SceneryPlacementData> placements)
    {
        if(Hash(File.ReadAllBytes(assemblyPath))!=assemblyHash)throw new InvalidDataException("Original scene assembly changed after conversion admission.");
        var admitted=resources.ToDictionary(p=>p.Key,p=>p.Value.RequireGeometry(meshes));
        var source=new SurveyorSceneSource(new SurveyorNativeRecords(editedObs,0,9),mapping,OriginalObsSha256,Hash(mapping),
            new SurveyorNativeLayers(routeLayers,1),new SurveyorNativeLayers(sessionLayers,2),explicitActorIds:moved,originalGeometryObs:originalObs);
        foreach(var actor in source.Bindings.Actors.Where(a=>moved.Contains(a.Key.Id)))
            if(!admitted.TryGetValue(actor.Actor.Asset,out var allowed)||actor.PlacementIndices.Any(p=>p<0||p>=placements.Count||!allowed.Contains(placements[p].MeshId)||placements[p].SourceAttached))
                throw new InvalidDataException("Actual scene placement/resource occurrence differs for actor "+actor.Key.Id);
        return new(source,source.CreateSceneConsumer());
    }
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}

/// <summary>Actual Scene constructor input + one owning-thread publication. The
/// host cannot start with a prepared but unconsumed conversion.</summary>
public sealed class UserScenerySceneBinding93
{
    private readonly SurveyorSceneSource source;
    public SurveyorSceneryScene Consumer {get;}
    public Func<byte,byte> OriginalLayerFlags=>source.EffectiveLayerFlags;
    public bool Consumed {get;private set;}
    internal UserScenerySceneBinding93(SurveyorSceneSource source,SurveyorSceneryScene consumer){this.source=source;Consumer=consumer;}
    public void RequireSceneConsumer(SurveyorSceneryScene? actual)
    {if(!ReferenceEquals(actual,Consumer))throw new InvalidOperationException("Edited-native scenery was not passed to the actual Scene constructor; base-geometry fallback refused.");}
    public void ConsumeAfterOwnerAdoption(SurveyorSceneryScene? actual)
    {
        RequireSceneConsumer(actual);if(Consumed)throw new InvalidOperationException("Scenery conversion already consumed.");
        _=source.CreateController(Consumer); // existing constructor stages/commits actual saved source poses
        Consumed=true;
    }
    public void RequireConsumed(){if(!Consumed)throw new InvalidOperationException("Edited scenery has not reached the actual scene batch owner.");}
}
