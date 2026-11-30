using global::Android.Content;
using global::Android.Content.Res;
using AndroidUri = global::Android.Net.Uri;

namespace TrainzLab.Platform.Android;

/// <summary>Read-only APK assets. Large extracted game content can instead use
/// FileContentStorage on an explicitly selected app-private content directory.</summary>
public sealed class AndroidAssetStorage : IContentStorage
{
    private readonly AssetManager _assets;
    private readonly string _prefix;
    public AndroidAssetStorage(AssetManager assets, string prefix = "")
    { _assets = assets; _prefix = prefix.Length == 0 ? "" : Normalize(prefix) + "/"; }
    public Stream OpenRead(string relativePath) => _assets.Open(_prefix + Normalize(relativePath), Access.Streaming);
    public bool Exists(string relativePath)
    {
        try { using var input = OpenRead(relativePath); return true; }
        catch (Java.IO.FileNotFoundException) { return false; }
        catch (FileNotFoundException) { return false; }
    }
    internal static string Normalize(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string[] parts = path.Replace('\\', '/').Split('/');
        if (parts.Any(p => p.Length == 0 || p is "." or ".." || p.Contains(':') || p.Contains('\0')))
            throw new ArgumentException("Content path must contain ordinary relative segments.", nameof(path));
        return string.Join('/', parts);
    }
}

/// <summary>Documents explicitly selected by the user through Android's Storage
/// Access Framework. URI grants remain the Activity's responsibility.</summary>
public sealed class AndroidDocumentStorage : IContentStorage
{
    private readonly ContentResolver _resolver;
    private readonly IReadOnlyDictionary<string, AndroidUri> _documents;
    public AndroidDocumentStorage(ContentResolver resolver, IReadOnlyDictionary<string, AndroidUri> documents)
    {
        _resolver = resolver;
        _documents = documents.ToDictionary(p => AndroidAssetStorage.Normalize(p.Key), p => p.Value,
            StringComparer.Ordinal);
    }
    public Stream OpenRead(string relativePath)
    {
        if (!_documents.TryGetValue(AndroidAssetStorage.Normalize(relativePath), out var uri))
            throw new FileNotFoundException("No granted document is mapped to this content identity.", relativePath);
        return _resolver.OpenInputStream(uri) ?? throw new FileNotFoundException("Document provider returned no stream.");
    }
    public bool Exists(string relativePath)
    {
        try { using var input = OpenRead(relativePath); return true; }
        catch (Java.IO.FileNotFoundException) { return false; }
        catch (FileNotFoundException) { return false; }
    }
}

public static class AndroidUserStorage
{
    /// <summary>No broad-storage permission and no hardcoded device path. Settings,
    /// save schema and content identity serialization remain owned by shared C#.</summary>
    public static IUserStorage Create(Context context, string directory = "TrainzLab")
    {
        string relative = AndroidAssetStorage.Normalize(directory);
        string root = context.FilesDir?.AbsolutePath ?? throw new IOException("Android app-private storage is unavailable.");
        return new FileUserStorage(Path.Combine(root, relative));
    }
}
