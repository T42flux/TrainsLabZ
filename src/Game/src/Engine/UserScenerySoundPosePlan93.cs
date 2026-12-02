using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

public sealed class UserScenerySoundResource93
{
    public SurveyorNativeKuid Key {get;}
    public string CatalogueSha256 {get;}
    public string ConfigSha256 {get;}
    internal JsonElement Asset {get;}
    internal UserScenerySoundResource93(SurveyorNativeKuid key,string catalogueHash,string configHash,JsonElement asset)
    {Key=key;CatalogueSha256=catalogueHash;ConfigSha256=configHash;Asset=asset.Clone();}
    internal void RequireConfig(SurveyorNativeKuid key,string configHash)
    {if(key!=Key||configHash!=ConfigSha256)throw new InvalidDataException("Sound resource proof differs from the actual original config/KUID.");}
}

public sealed record UserScenerySoundMove93(uint RecordId,string OwnerKey,string Kuid,int RecordOffset,string Tag,
    Vector3 OriginalPosition,Vector3 Position,IReadOnlyList<int> PlacementIndices,IReadOnlyList<int> CataloguePlacementIndices,
    JsonElement ActualSourceRow,UserScenerySoundResource93 Resource);
public sealed record UserScenerySoundVoice93(string Tag,string Owner,string Group,string Sample,bool Positional);
public sealed record UserScenerySoundVoiceUpdate93(string Tag,Vector3 Position);

/// <summary>Fresh source-bound actor→real placed sound-owner plan. No voices,
/// fake native KUIDs or original catalogue edits are created by preparation.</summary>
public sealed partial class UserScenerySoundPosePlan93
{
    private readonly string cataloguePath;
    private readonly Dictionary<SurveyorNativeKuid,UserScenerySoundResource93> resources=new();
    private readonly Dictionary<string,UserScenerySoundMove93> moves=new(StringComparer.Ordinal);
    private readonly JsonElement catalogue;
    public string AssetsRoot {get;}
    public string MapId {get;}
    public string CatalogueSha256 {get;}
    public IReadOnlyList<UserScenerySoundMove93> Moves=>moves.Values.ToArray();
    public bool RequiresConsumer=>moves.Count!=0;
    private object? consumedOwner;
    private bool sealedPlan;
    public UserScenerySoundPosePlan93(string actualAssetsRoot,string map)
    {
        AssetsRoot=Path.TrimEndingDirectorySeparator(Path.GetFullPath(actualAssetsRoot));MapId=map;
        cataloguePath=Path.Combine(AssetsRoot,"sounds","scenery",NativeRouteContent111.SceneryFile(map));
        UserSessionRegistry93.NoLinks(cataloguePath);
        if(new FileInfo(cataloguePath).Length>16*1024*1024)throw new InvalidDataException("Bounded actual placed-sound catalogue exceeded.");
        byte[] bytes=File.ReadAllBytes(cataloguePath);CatalogueSha256=Hash(bytes);using var doc=JsonDocument.Parse(bytes);
        if(doc.RootElement.GetProperty("schema").GetString()!="original-placed-sound-scripts/1")throw new InvalidDataException("Unknown actual sound owner source catalogue.");catalogue=doc.RootElement.Clone();
    }
    public UserScenerySoundResource93 AdmitResource(SurveyorNativeKuid key,string configSha256)
    {
        if(sealedPlan)throw new InvalidOperationException("Paired source plan is already sealed.");
        if(resources.TryGetValue(key,out var existing)){existing.RequireConfig(key,configSha256);return existing;}
        string kuid=unchecked((int)key.PackedUser)+":"+key.Content;
        if(!catalogue.GetProperty("assets").TryGetProperty(kuid,out var asset)||asset.GetProperty("kind").GetString()!="scenery"||
            asset.GetProperty("configSource").GetProperty("sha256").GetString()!=configSha256)
            throw new InvalidDataException("Actual SoundScript owner has no exact original config identity for "+kuid);
        return AdmitResourceGroups93(key, configSha256, asset);
    }
    private UserScenerySoundResource93 AdmitResourceGroups93(SurveyorNativeKuid key, string configSha256, JsonElement asset)
    {
        foreach(var group in asset.GetProperty("groups").EnumerateObject())
        {
            var p=group.Value.GetProperty("parameters");
            string[] supported={"trigger","repeat-delay","value-range","volume","distance","ambient","nostartdelay","priority","attachment","trigger-delay","sound"};
            if(p.EnumerateObject().Any(field=>!supported.Contains(field.Name,StringComparer.Ordinal)))
                throw new NotSupportedException("Sound group has an unconsumed directional/other parameter; pose-only admission is refused.");
            if(p.TryGetProperty("attachment",out var attachment)&&attachment.GetString() is{Length:>0})
                throw new NotSupportedException("Sound attachment needs its actual animated mesh/bone frame; actor-origin relocation alone is refused.");
            if(group.Value.GetProperty("samples").EnumerateArray().Any(s=>s.ValueKind!=JsonValueKind.String))throw new InvalidDataException("Invalid original sound sample list.");
        }
        var proof=new UserScenerySoundResource93(key,CatalogueSha256,configSha256,asset);resources.Add(key,proof);return proof;
    }
    public void Add(UserScenerySoundResource93 resource,SurveyorNativeRecord record,SurveyorNativeActor before,
        SurveyorNativeActor after,IReadOnlyList<int> actualSourcePlacements,JsonElement actualSourceRow)
    {
        if(sealedPlan||!resources.TryGetValue(resource.Key,out var same)||!ReferenceEquals(same,resource))throw new InvalidOperationException("Unowned or sealed paired sound resource.");
        if(before.Id!=record.Id||after.Id!=record.Id||before.Tag!=record.Tag||after.Tag!=record.Tag||before.Asset!=record.Asset||after.Asset!=record.Asset||record.Asset!=resource.Key)
            throw new InvalidDataException("Sound actor record/tag/resource identity changed.");
        var rows=catalogue.GetProperty("placements").GetProperty(MapId).EnumerateArray().Where(r=>r.GetProperty("recordId").GetUInt32()==record.Id).ToArray();
        string kuid=unchecked((int)record.Asset.PackedUser)+":"+record.Asset.Content,tag=System.Text.Encoding.ASCII.GetString(BitConverter.GetBytes(record.Tag));
        if(rows.Length!=1)throw new InvalidDataException("No unique actual placed sound owner for source record "+record.Id);
        var row=rows[0];var p=row.GetProperty("position");Vector3 original=new(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle());
        var indices=row.GetProperty("placementIndices").EnumerateArray().Select(i=>i.GetInt32()).ToArray();
        if(row.GetProperty("recordOffset").GetInt32()!=record.Offset+4||row.GetProperty("tag").GetString()!=tag||row.GetProperty("kuid").GetString()!=kuid||
            original!=World(before.Position)||actualSourceRow.GetProperty("recordId").GetUInt32()!=record.Id||
            actualSourceRow.GetProperty("recordOffset").GetInt32()!=record.Offset+4||actualSourceRow.GetProperty("tag").GetString()!=tag||actualSourceRow.GetProperty("kuid").GetString()!=kuid||
            !actualSourceRow.GetProperty("placementIndices").EnumerateArray().Select(i=>i.GetInt32()).SequenceEqual(actualSourcePlacements))
            throw new InvalidDataException("Actual sound catalogue and original native/source-placement provenance disagree.");
        // Yaw has no effect on an attachment-free point emitter. Gain/distance
        // and spatial/nonspatial group modes remain their existing owner rules.
        Vector3 position=World(after.Position);if(!Finite(position))throw new InvalidDataException("Nonfinite moved source sound position.");
        string owner="placed:"+record.Id;
        if(!moves.TryAdd(owner,new(record.Id,owner,kuid,record.Offset+4,tag,original,position,Array.AsReadOnly(actualSourcePlacements.ToArray()),Array.AsReadOnly(indices),actualSourceRow.Clone(),resource)))throw new InvalidDataException("Duplicate paired sound actor.");
    }
    public void Seal(){if(sealedPlan)throw new InvalidOperationException("Paired sound plan already sealed.");RequireSourceUnchanged();sealedPlan=true;}
    public void RequireSourceUnchanged()
    {UserSessionRegistry93.NoLinks(cataloguePath);if(Hash(File.ReadAllBytes(cataloguePath))!=CatalogueSha256)throw new InvalidDataException("Actual SoundScript catalogue changed after paired source preparation.");}
    public IReadOnlyList<UserScenerySoundVoiceUpdate93> VoiceUpdates(IEnumerable<UserScenerySoundVoice93> actualLiveVoices)
    {
        if(!sealedPlan)throw new InvalidOperationException("No sealed source plan for live sound positions.");
        var result=new List<UserScenerySoundVoiceUpdate93>();var tags=new HashSet<string>(StringComparer.Ordinal);
        foreach(var voice in actualLiveVoices)
        {
            if(!moves.TryGetValue(voice.Owner,out var move))continue;
            if(!tags.Add(voice.Tag)||!voice.Tag.StartsWith("scenery-owner:"+voice.Owner+":"+voice.Group+":",StringComparison.Ordinal)||
                !move.Resource.Asset.GetProperty("groups").TryGetProperty(voice.Group,out var group)||
                !group.GetProperty("samples").EnumerateArray().Any(s=>s.GetString()==voice.Sample))
                throw new InvalidDataException("Live sound voice tag/group/clip does not match its actual placed owner.");
            var parameters=group.GetProperty("parameters");float ambient=0;
            if(parameters.TryGetProperty("ambient",out var a))ambient=a.ValueKind==JsonValueKind.Array?a[0].GetSingle():a.GetSingle();
            if(voice.Positional!=(ambient==0))throw new InvalidDataException("Live voice lost its original spatial mode.");
            if(voice.Positional)result.Add(new(voice.Tag,move.Position));
        }
        return result.AsReadOnly();
    }
    public UserScenerySoundMove93 RequireOwner(string key,string kuid,JsonElement actualRow,Vector3 actualPosition,IReadOnlyList<NativeSoundScriptOwner.Group> actualGroups)
    {
        if(!sealedPlan||!moves.TryGetValue(key,out var move)||move.Kuid!=kuid)throw new InvalidDataException("Sound instance is not owned by this sealed native move plan.");
        bool recordMatches = MatchesHighlandOwnerRow98(actualRow, move) ||
            actualRow.TryGetProperty("recordOffset", out var offset) && offset.GetInt32() == move.RecordOffset &&
            actualRow.TryGetProperty("tag", out var tag) && tag.GetString() == move.Tag;
        if(actualRow.GetProperty("recordId").GetUInt32()!=move.RecordId||!recordMatches||actualRow.GetProperty("kuid").GetString()!=kuid||
            !(actualRow.GetProperty("placementIndices").EnumerateArray().Select(i=>i.GetInt32()).SequenceEqual(move.PlacementIndices)||
                actualRow.GetProperty("placementIndices").EnumerateArray().Select(i=>i.GetInt32()).SequenceEqual(move.CataloguePlacementIndices))||
            actualPosition!=move.OriginalPosition&&actualPosition!=move.Position)
            throw new InvalidDataException("Live placed sound owner differs from the native source move.");
        var definitions=move.Resource.Asset.GetProperty("groups").EnumerateObject().ToArray();
        if(definitions.Length!=actualGroups.Count)throw new InvalidDataException("Live sound group population differs.");
        foreach(var group in actualGroups)
        {
            var rows=definitions.Where(r=>r.Name==group.Name).ToArray();if(rows.Length!=1||group.Attachment.Length!=0||
                !rows[0].Value.GetProperty("samples").EnumerateArray().Select(v=>v.GetString()).SequenceEqual(group.Samples))
                throw new InvalidDataException("Actual sound group/attachment/clip identity differs.");
            var expected=ScenerySoundSystem.ReadUserPoseGroup93(rows[0].Name,rows[0].Value);
            if(group with{Samples=expected.Samples}!=expected)
                throw new InvalidDataException("Live sound trigger/range/gain/repeat/spatial/priority policy differs from its actual original group.");
        }
        return move;
    }
    internal void ConfirmActualOwner93(ScenerySoundSystem owner)
    {if(!sealedPlan)throw new InvalidOperationException("Sound plan is unsealed.");consumedOwner=owner;}
    public void RequireConsumed(ScenerySoundSystem? actualOwner)
    {if(RequiresConsumer&&(!sealedPlan||actualOwner is null||!actualOwner.UserPoseOwnerAlive93||!ReferenceEquals(consumedOwner,actualOwner)))throw new InvalidOperationException("Moved scenery has no matching actual sound consumer; user rule activation refused.");}
    internal void RequireActualConsumer93()=>RequireConsumed(consumedOwner as ScenerySoundSystem);
    public Vector3 ExpectedContinuationPosition(string key,string kuid,Vector3 original)
    {
        if(!sealedPlan)throw new InvalidOperationException("Unsealed sound overlay cannot validate a save.");
        if(!moves.TryGetValue(key,out var move))return original;
        if(move.Kuid!=kuid||move.OriginalPosition!=original)throw new InvalidDataException("Saved sound overlay source identity differs.");return move.Position;
    }
    public void RequireContinuationContext(TrainzLab.Assets.SceneAssets assets,string actualCatalogueHash)
    {
        if(!sealedPlan||assets.MapId!=MapId||!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(assets.AssetsDir)),AssetsRoot,StringComparison.OrdinalIgnoreCase)||actualCatalogueHash!=CatalogueSha256)
            throw new InvalidDataException("Sound continuation proof belongs to another actual source world/catalogue.");
    }
    private static Vector3 World(SurveyorNativeCoordinate p)=>new((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
    private static bool Finite(Vector3 p)=>float.IsFinite(p.X)&&float.IsFinite(p.Y)&&float.IsFinite(p.Z);
    private static string Hash(byte[] data)=>Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
}
