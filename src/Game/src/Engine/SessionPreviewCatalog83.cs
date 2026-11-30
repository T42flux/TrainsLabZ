using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>UI-only original thumbnail0 identities; authored gameplay/save identities stay intact.</summary>
public sealed class SessionPreviewCatalog83
{
    private readonly Dictionary<string,string> _images=new(StringComparer.Ordinal);
    public int Count=>_images.Count;
    public IEnumerable<string> Images=>_images.Values;
    public string Resolve(string? sessionKuid,string routeThumbnail)
        =>sessionKuid is not null&&_images.TryGetValue(sessionKuid,out string? image)?image:routeThumbnail;

    public static SessionPreviewCatalog83 LoadOptional(string uiDirectory)
    {
        var result=new SessionPreviewCatalog83();
        string path=Path.Combine(uiDirectory,"session_previews83.json");
        if(!File.Exists(path))return result; // Historical packages retain route preview fallback.
        using var document=JsonDocument.Parse(File.ReadAllBytes(path));
        var root=document.RootElement;
        if(root.GetProperty("schema").GetString()!="original-session-previews83/1")
            throw new InvalidDataException("Unknown session preview catalogue.");
        foreach(var row in root.GetProperty("sessions").EnumerateArray())
        {
            string kuid=row.GetProperty("kuid").GetString()!,image=row.GetProperty("thumbnail").GetString()!;
            if(string.IsNullOrWhiteSpace(kuid)||string.IsNullOrWhiteSpace(image)||image!=Path.GetFileName(image)||
                !image.EndsWith(".png",StringComparison.Ordinal)||row.GetProperty("width").GetInt32()!=256||
                row.GetProperty("height").GetInt32()!=256||!result._images.TryAdd(kuid,image))
                throw new InvalidDataException("Invalid or duplicate original session preview identity.");
            using var file=File.OpenRead(Path.Combine(uiDirectory,image));
            if(!Convert.ToHexString(SHA256.HashData(file)).Equals(row.GetProperty("pngSha256").GetString(),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Original session preview differs from its source: "+kuid);
        }
        return result;
    }
}
