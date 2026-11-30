using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Assets;

/// <summary>Portable source extraction, not native initialized state. Raw profile
/// evidence and mesh/config hashes survive packaging; original archives are not
/// runtime dependencies. The exact JSON payload has an integrity fingerprint.</summary>
public sealed class NativeVehicleInitialInputSidecar
{
    public string Sha256 { get; }
    public string MapId { get; }
    public string SessionSha256 { get; }
    public string ProfileSha256 { get; }
    public string ContactCatalogSha256 { get; }
    public JsonElement Trains { get; }
    public JsonElement Vehicles { get; }
    public IReadOnlyDictionary<string,JsonElement> Meshes { get; }

    private NativeVehicleInitialInputSidecar(byte[] bytes)
    {
        using var document=JsonDocument.Parse(bytes);var root=document.RootElement;
        if(root.GetProperty("schema").GetString()!="native-vehicle-initial-inputs/1")
            throw new InvalidDataException("Unknown source vehicle sidecar version.");
        var payload=root.GetProperty("payload");
        if(Hash(Encoding.UTF8.GetBytes(payload.GetRawText()))!=Fingerprint(root,"payloadSha256")||
            payload.GetProperty("evidenceKind").GetString()!="source-extraction")
            throw new InvalidDataException("Corrupt or incorrectly classified source vehicle sidecar.");
        Sha256=Hash(bytes);MapId=payload.GetProperty("mapId").GetString()??throw new InvalidDataException("Missing map identity.");
        SessionSha256=Fingerprint(payload,"sessionSha256");ProfileSha256=Fingerprint(payload,"profileSha256");
        ContactCatalogSha256=Fingerprint(payload,"contactCatalogSha256");
        Trains=payload.GetProperty("trains").Clone();Vehicles=payload.GetProperty("vehicles").Clone();
        Meshes=payload.GetProperty("meshes").EnumerateObject().ToFrozenDictionary(p=>p.Name,p=>p.Value.Clone(),StringComparer.Ordinal);
        foreach(var mesh in Meshes.Values)
        {
            _=Fingerprint(mesh,"sha256");_=Fingerprint(mesh,"configSha256");
            foreach(var attachment in mesh.GetProperty("attachmentBits").EnumerateObject())
                if(attachment.Value.GetArrayLength()!=3||attachment.Value.EnumerateArray().Any(v=>
                    !float.IsFinite(BitConverter.UInt32BitsToSingle(v.GetUInt32()))))
                    throw new InvalidDataException("Invalid raw mesh attachment evidence.");
        }
    }

    public static NativeVehicleInitialInputSidecar Load(string path)=>new(File.ReadAllBytes(path));
    public static NativeVehicleInitialInputSidecar? LoadOptional(string directory)
    {
        string path=Path.Combine(directory,"native_vehicle_inputs.json");
        return File.Exists(path)?Load(path):null;
    }

    /// <summary>Validate against actual loaded session/mesh identities before
    /// contact publication. A sidecar from a different route or session must
    /// never change even a shared mesh's contact fields.</summary>
    public void ValidateScene(SceneAssets assets)
    {
        if(MapId!=assets.MapId || assets.AuthoredRoute is null ||
            Trains.GetArrayLength()!=assets.Consists.Count ||
            Vehicles.GetArrayLength()!=assets.Consists.Sum(c=>c.Vehicles.Count))
            throw new InvalidDataException("Source vehicle sidecar belongs to another scene/population.");
        var seen=new HashSet<(int,int)>();
        foreach(var row in Vehicles.EnumerateArray())
        {
            int ci=row.GetProperty("consist").GetInt32(),vi=row.GetProperty("vehicle").GetInt32();
            if(ci<0||ci>=assets.Consists.Count||vi<0||vi>=assets.Consists[ci].Vehicles.Count||!seen.Add((ci,vi)))
                throw new InvalidDataException("Duplicate, missing or foreign source vehicle sidecar ordinal.");
            var vehicle=assets.Consists[ci].Vehicles[vi];var seed=vehicle.AuthoredSeed;
            if(seed is null||seed.SessionSha256!=SessionSha256||seed.ProfileSha256!=ProfileSha256||
                row.GetProperty("name").GetString()!=vehicle.Name)
                throw new InvalidDataException("Source vehicle sidecar differs from the loaded authored session.");
            var source=row.GetProperty("source");
            if(source.GetArrayLength()!=13 || source[0].GetInt32()!=seed.RecordOffset ||
                // Vehicle-record version 11 is the British v4-session variant: its 16-byte coordinate and
                // direction word were verified identical to versions 9/10 on all 38 session records.
                source[2].GetUInt32() is not (9 or 10 or 11) || source[3].GetUInt32()>1 ||
                source[4].GetUInt32()!=seed.Handle || source[5].GetUInt32()!=seed.DistanceBits ||
                source[6].GetUInt32()!=(seed.Forward?1u:0u) || source[7].GetUInt32()!=seed.ResolvedHandle ||
                source[8].GetUInt32()!=seed.ResolvedDistanceBits || source[9].GetUInt32()!=(seed.ResolvedForward?1u:0u) ||
                source[10].GetUInt32()!=(seed.Legacy?1u:0u) || source[11].GetUInt32()>255 || source[12].GetUInt32()>255)
                throw new InvalidDataException("Source vehicle sidecar coordinate/provenance mismatch.");
            var raw=row.GetProperty("profileEvidence");
            uint Word(string name)
            {
                var bytes=Convert.FromHexString(raw.GetProperty(name).GetString()!);
                if(bytes.Length!=4)throw new InvalidDataException("Invalid source profile evidence width.");
                return System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            }
            byte[] coordinate=Convert.FromHexString(raw.GetProperty("coordinate").GetString()!);
            byte[] hoses=Convert.FromHexString(raw.GetProperty("hoses").GetString()!);
            if(Word("version")!=source[2].GetUInt32() || Word("direction")!=source[3].GetUInt32() ||
                coordinate.Length!=16 || hoses.Length!=2 ||
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(coordinate)!=0 ||
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(coordinate.AsSpan(4))!=seed.Handle ||
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(coordinate.AsSpan(8))!=seed.DistanceBits ||
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(coordinate.AsSpan(12))!=(seed.Forward?1u:0u) ||
                hoses[0]!=source[11].GetUInt32() || hoses[1]!=source[12].GetUInt32())
                throw new InvalidDataException("Source profile evidence disagrees with sidecar inputs.");
            if(!vehicle.Parts.Where(p=>!p.IsBogey).Any(p=>Meshes.ContainsKey(assets.Meshes[p.MeshId].Name)))
                throw new InvalidDataException("Source vehicle sidecar has no matching loaded body mesh.");
        }
        int trainIndex=0;
        foreach(var row in Trains.EnumerateArray())
        {
            byte[] header=Convert.FromHexString(row.GetProperty("headerHex").GetString()!);
            if(header.Length!=28 || System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(header)!=0x74724374 ||
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(24))!=row.GetProperty("count").GetInt32() ||
                row.GetProperty("count").GetInt32()!=assets.Consists[trainIndex++].Vehicles.Count)
                throw new InvalidDataException("Source vehicle sidecar train counts differ from the loaded session.");
        }
    }
    public static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Fingerprint(JsonElement row,string property)
    {
        string? value=row.GetProperty(property).GetString();
        if(value is null||value.Length!=64||value.Any(c=>!Uri.IsHexDigit(c))||value!=value.ToLowerInvariant())
            throw new InvalidDataException("Invalid source sidecar fingerprint.");
        return value;
    }
}
