using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class NativeJunctionSoundContinuation93
{
    // Same actual source pins and effective identity document as the runtime
    // added-junction SoundScript owner. The raw catalogue remains raw provenance.
    internal static string CatalogueHash(SceneAssets assets,byte[] original)
    {
        string raw=Convert.ToHexString(SHA256.HashData(original)).ToLowerInvariant();
        if(assets.NativeCompletion93 is not{}c||c.Junctions.Current.Count==0)return raw;
        NativeCompletionBindings93.Require(assets);
        const string config="e943692f8785ee3839e13bc8ec3ba77b1c4931a3a7667a3f62834bf200670055";
        const string sample="6bdc42dc0e1f2421da3e0a7e7f60f169c92d8b638b58e9b8f6dfcdd6e76ebc4b";
        using var source=JsonDocument.Parse(original);var asset=source.RootElement.GetProperty("assets").GetProperty("-1:100553");
        if(asset.GetProperty("configSource").GetProperty("sha256").GetString()!=config||asset.GetProperty("files").GetProperty("points.wav").GetProperty("source").GetProperty("sha256").GetString()!=sample||asset.GetProperty("missingSamples").GetArrayLength()!=0)
            throw new InvalidDataException("Added-junction continuation has no matching original configuration/recording.");
        byte[] effective=JsonSerializer.SerializeToUtf8Bytes(new{schema="native-junction-sound-effective/1",originalCatalogueSha256=raw,configSha256=config,sampleSha256=sample,members=c.Snapshot.CurrentHashes.OrderBy(p=>p.Key,StringComparer.Ordinal).ToArray(),projection=c.Junctions.EffectiveHashes.OrderBy(p=>p.Key,StringComparer.Ordinal).ToArray()});
        return Convert.ToHexString(SHA256.HashData(effective)).ToLowerInvariant();
    }
    internal static void RequirePosition(SceneAssets assets,SceneryOwnerContinuation owner)
    {
        if(!owner.Key.StartsWith("native-junction:",StringComparison.Ordinal))return;
        var c=NativeCompletionBindings93.Require(assets);
        var rows=c.Junctions.Current.Where(r=>"native-junction:"+(r.Actor.Session?"session:":"route:")+r.Actor.Id==owner.Key).ToArray();
        if(rows.Length!=1)throw new InvalidDataException("Saved native junction sound receiver is absent or ambiguous.");
        var a=rows[0].Actor;string kuid=$"{unchecked((int)a.Asset.PackedUser)}:{a.Asset.Content}";var p=a.Position;
        Vector3 expected=new((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
        if(owner.Kuid!=kuid||!owner.Position.SequenceEqual(new[]{expected.X,expected.Y,expected.Z}))throw new InvalidDataException("Saved native junction voice position/resource differs from its exact current receiver.");
    }
}
