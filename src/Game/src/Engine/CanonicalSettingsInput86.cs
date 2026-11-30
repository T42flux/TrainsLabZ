using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Read-only authority for a canonical settings transaction. Bad JSON,
/// access/IO errors and a file appearing after absence never become defaults.</summary>
internal sealed class CanonicalSettingsInput86
{
    internal string Path {get;}
    internal string FileSha256 {get;}
    internal bool WasAbsent {get;}
    internal ShellSettings Owner {get;}
    private readonly string ownerPacket;
    private static string Hash(byte[] raw)=>Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
    private CanonicalSettingsInput86(string path,string hash,bool absent,ShellSettings owner)
    {Path=path;FileSha256=hash;WasAbsent=absent;Owner=owner;ownerPacket=JsonSerializer.Serialize(owner);}
    internal static CanonicalSettingsInput86 Read(string? stateDir,ShellSettings actualCanonicalOnProvedAbsence)
    {
        string path=System.IO.Path.GetFullPath(ShellSettings.PathFor(stateDir));byte[] raw;
        try{raw=File.ReadAllBytes(path);}
        catch(FileNotFoundException){return Absent(path,actualCanonicalOnProvedAbsence);}
        catch(DirectoryNotFoundException){return Absent(path,actualCanonicalOnProvedAbsence);}
        // Match the canonical file reader's BOM-aware text decoding while the
        // authority receipt still hashes the exact original bytes.
        using var memory=new MemoryStream(raw,false);
        using var reader=new StreamReader(memory,new UTF8Encoding(false,true),detectEncodingFromByteOrderMarks:true);
        string json=reader.ReadToEnd();
        using var document=JsonDocument.Parse(json);var root=document.RootElement;
        if(root.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Canonical settings requires its actual object packet.");
        var owner=JsonSerializer.Deserialize<ShellSettings>(json)??throw new InvalidDataException("Canonical settings object is absent.");
        if(owner.Schema!="record70-w1-shell-settings/1")throw new InvalidDataException("Unknown canonical settings schema; do not replace it with defaults.");
        // Exact existing canonical loader's older-units migration, without its
        // catch/default branch. Settings136 converters/extension data remain the
        // actual source owner; only valid persisted bytes construct this owner.
        if(!root.TryGetProperty(nameof(ShellSettings.UnitMode),out var units)||units.ValueKind!=JsonValueKind.String)
            owner.UnitMode=owner.MetricUnits?ShellSettings.UnitsMetric:ShellSettings.UnitsImperial;
        owner.Normalise();return new(path,Hash(raw),false,owner);
    }
    private static CanonicalSettingsInput86 Absent(string path,ShellSettings actual)
    {
        ArgumentNullException.ThrowIfNull(actual);ValidateAbsence(path);
        // This is the real already-installed canonical owner on a proved fresh
        // absence boundary. Never construct a replacement/default here.
        return new(path,Hash(Encoding.UTF8.GetBytes("canonical-settings-absence86/1:"+path)),true,actual);
    }
    private static void ValidateAbsence(string path)
    {
        try{_=File.GetAttributes(path);}
        catch(FileNotFoundException){return;}
        catch(DirectoryNotFoundException){return;}
        throw new InvalidDataException("Canonical settings appeared after authoritative absence; reprepare.");
    }
    internal void Validate()
    {
        if(WasAbsent)ValidateAbsence(Path);
        else if(Hash(File.ReadAllBytes(Path))!=FileSha256)throw new InvalidDataException("Canonical settings file changed; reprepare, never overwrite it.");
        if(JsonSerializer.Serialize(Owner)!=ownerPacket)throw new InvalidDataException("Prepared canonical settings owner changed before publication.");
    }
}
