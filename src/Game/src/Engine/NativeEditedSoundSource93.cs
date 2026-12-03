using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed record NativeEditedSoundOwner93(NativeDomainKey93 NativeKey,string Key,string Kuid,Vector3 Position,IReadOnlyList<int> PlacementIndices,bool Hidden);

/// <summary>Cold logical sound-source proof. Uses only the authenticated original
/// catalogue bytes and complete current native projection; creates no audio or
/// playback owner. Runtime adoption and save validation share this exact recipe.</summary>
public sealed class NativeEditedSoundSource93
{
    public string OriginalCatalogueHash {get;}
    public string CatalogueHash {get;}
    public IReadOnlyDictionary<string,NativeEditedSoundOwner93> Owners {get;}
    public IReadOnlyDictionary<string,string> Aliases {get;}
    public NativeEditedSoundSource93(NativeRemainingScenePlan93 plan,string mapId,byte[] originalCatalogue,
        TrainzLab.Assets.SceneAssets? sceneAssets = null)
    {
        if(plan.Source.Fingerprint!=plan.Scenery.SourceFingerprint)throw new InvalidDataException("Sound metadata and native source generations differ.");
        OriginalCatalogueHash=Hash(originalCatalogue);
        using var document=JsonDocument.Parse(originalCatalogue);var root=document.RootElement;
        if(root.GetProperty("schema").GetString()!="original-placed-sound-scripts/1")throw new InvalidDataException("Unknown original sound catalogue schema.");
        var assets=root.GetProperty("assets");var native=new Dictionary<NativeDomainKey93,NativeEditedSoundOwner93>();var owners=new Dictionary<string,NativeEditedSoundOwner93>(StringComparer.Ordinal);
        void Add(NativeDomainKey93 key,string ownerKey,NativeObsProjected93 projected,string kuid, float[]? attachment = null)
        {
            var position = projected.RenderPosition;
            if (attachment is not null)
            {
                var local = new Vector3(attachment[0], attachment[1], attachment[2]);
                var yaw = Matrix4.CreateRotationY(MathHelper.DegreesToRadians(projected.RenderYawDegrees));
                position += Vector3.TransformVector(local, yaw);
            }
            var owner=new NativeEditedSoundOwner93(key,ownerKey,kuid,position,Array.AsReadOnly(projected.PlacementIndices.ToArray()),projected.Hidden);
            if(!native.TryAdd(key,owner)||!owners.TryAdd(ownerKey,owner))throw new InvalidDataException("Duplicate current logical native sound receiver.");
        }
        foreach(var row in root.GetProperty("placements").GetProperty(mapId).EnumerateArray())
        {
            string kuid=row.GetProperty("kuid").GetString()!;var asset=assets.GetProperty(kuid);
            if(asset.GetProperty("kind").GetString()=="mocrossing")continue; // Existing physical crossing owns all its playback.
            string member=row.TryGetProperty("bank",out var bank)&&bank.GetString()=="session"?"session/profile.obs":"route/mapfile.obs";
            int recordId=row.GetProperty("recordId").GetInt32();var key=new NativeDomainKey93(member,checked((uint)recordId));
            if(!plan.Scenery.Actors.TryGetValue(key,out var actor))continue; // Proven retirement: no logical owner remains.
            if(kuid!=NativeDomainBytes93.Kuid(actor.Actor.Resource))throw new InvalidDataException("Original sound placement changed its native resource owner.");
            Add(key,"placed:"+recordId,actor,kuid);
        }
#if TRAINZLAB_SURVEYOR_90S1
        JsonElement? installedBrick = null;
#endif
        foreach(var pair in plan.Scenery.Actors)
        {
            if(native.ContainsKey(pair.Key))continue;string kuid=NativeDomainBytes93.Kuid(pair.Value.Actor.Resource);
            float[]? attachment = null;
            if (!assets.TryGetProperty(kuid, out var asset))
            {
#if TRAINZLAB_SURVEYOR_90S1
                // Claude, 2 Dec 2026: an imported Classic scenery SoundScript (LocalScenerySounds98).
                if (sceneAssets is not null && sceneAssets.LocalAddons98.Sounds98.TryGetValue(kuid, out var local98))
                {
                    asset = local98.Definition;
                    attachment = local98.AttachmentPosition;
                }
                else
                {
                    if (sceneAssets is null || kuid != InstalledBrickSound98.Kuid ||
                        !pair.Value.PlacementIndices.Any(plan.Scenery.InstalledSceneryParts98.ContainsKey))
                        continue;
                    installedBrick ??= InstalledBrickSound98.Read(sceneAssets);
                    if (installedBrick is not { } definition) continue;
                    asset = definition;
                }
#else
                continue;
#endif
            }
            if (asset.GetProperty("kind").GetString() == "mocrossing") continue;
            Add(pair.Key,"native-source:"+pair.Key,pair.Value,kuid,attachment);
        }
        var aliases=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var pair in plan.Scenery.ActorAliases)if(native.TryGetValue(pair.Value,out var owner))aliases.Add(pair.Key,owner.Key);
        // Keep this one recipe shared with ACTUAL runtime adoption. Original
        // policy/sample hash is provenance; effective source identity is separate.
        byte[] context=JsonSerializer.SerializeToUtf8Bytes(new{schema="native-edited-sound-source/1",originalCatalogue=OriginalCatalogueHash,native=plan.Source.Fingerprint,metadata=plan.Scenery.DocumentHashes.OrderBy(p=>p.Key,StringComparer.Ordinal).ToArray(),owners=native.OrderBy(p=>p.Key.ToString(),StringComparer.Ordinal).Select(p=>new{key=p.Key,owner=p.Value.Key,kuid=p.Value.Kuid})});
        CatalogueHash=Hash(context);Owners=new ReadOnlyDictionary<string,NativeEditedSoundOwner93>(owners);Aliases=new ReadOnlyDictionary<string,string>(aliases);
    }
    public void RequireOwner(SceneryOwnerContinuation saved)
    {
        if(!Owners.TryGetValue(saved.Key,out var owner)||owner.Kuid!=saved.Kuid||!saved.Position.SequenceEqual(new[]{owner.Position.X,owner.Position.Y,owner.Position.Z}))throw new InvalidDataException("Saved scenery sound receiver is absent, retired or differs from its current native resource/position.");
    }
    public void RequireEvents(IReadOnlyDictionary<string,string> events)
    {
        foreach(var pair in events)
            if(!Owners.ContainsKey(pair.Value)||(pair.Key!=pair.Value&&(!Aliases.TryGetValue(pair.Key,out var owner)||owner!=pair.Value)))throw new InvalidDataException("Saved scenery sound event alias is not its actual current logical receiver.");
    }
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
