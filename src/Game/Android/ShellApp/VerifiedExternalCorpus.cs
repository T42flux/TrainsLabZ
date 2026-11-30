using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Platform;

namespace TrainzLab.Platform.Android.Integration;

/// <summary>Read-only verification of a separately provisioned APP-SCOPED corpus.
/// The signed APK contains the pinned index, not a fabricated or copied huge
/// world. The existing actual file-based game consumes only the verified epoch.
/// This does not provision a device or claim that any corpus is already present.</summary>
public static class VerifiedExternalCorpus
{
    private static string Relative(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        string[] parts=value.Replace('\\','/').Split('/');
        if(parts.Any(p=>p.Length==0||p is "." or ".."||p.Contains(':')||p.Contains('\0')))
            throw new InvalidDataException("Unsafe external corpus path: "+value);
        return string.Join('/',parts);
    }
    private static void Digest(string digest)
    {
        if(digest is null||digest.Length!=64||digest.Any(c=>!char.IsAsciiHexDigit(c)))
            throw new InvalidDataException("External corpus requires a pinned SHA256 identity.");
    }
    public static string EpochRoot(string appExternalFilesRoot,string indexSha256)
    {
        Digest(indexSha256);
        return Path.Combine(appExternalFilesRoot,"verified-content",indexSha256.ToLowerInvariant());
    }
    private static void NoLink(string path)
    {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("External corpus contains a link: "+path);
    }
    public static VerifiedContentDeployment.Deployment Verify(IContentStorage packagedIndex,string corpusRoot,
        string indexPath,string expectedIndexSha256,long maximumTotalBytes,CancellationToken cancellation)
    {
        Digest(expectedIndexSha256);
        if(maximumTotalBytes<=0)throw new ArgumentOutOfRangeException(nameof(maximumTotalBytes));
        using var input=packagedIndex.OpenRead(Relative(indexPath));
        using var memory=new MemoryStream();
        byte[] buffer=new byte[65536];int count;
        while((count=input.Read(buffer))>0)
        {
            cancellation.ThrowIfCancellationRequested();
            if(memory.Length+count>16*1024*1024)throw new InvalidDataException("Packaged corpus index exceeds 16MiB.");
            memory.Write(buffer,0,count);
        }
        byte[] bytes=memory.ToArray();
        string identity=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if(!identity.Equals(expectedIndexSha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Packaged corpus index differs from the build-pinned index.");
        var index=JsonSerializer.Deserialize<VerifiedContentDeployment.ContentIndex>(bytes)
            ??throw new InvalidDataException("Missing external corpus index.");
        if(index.Version!=1||index.Files is null||index.Files.Length==0)throw new InvalidDataException("Unsupported/empty corpus index.");
        string assets=Relative(index.AssetRoot),bridge=Relative(index.BridgeRoot);
        long total=0;var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in index.Files)
        {
            string relative=Relative(row.Path);Digest(row.Sha256);
            if(!names.Add(relative)||row.Bytes<0||row.Bytes>maximumTotalBytes-total)
                throw new InvalidDataException("Duplicate/case-aliased or over-budget corpus entry: "+relative);
            total+=row.Bytes;
        }
        if(!names.Contains(assets+"/manifest.json")||!names.Contains(bridge+"/signal_configs.json")||
            !names.Contains("ui/browser_catalog.json"))throw new InvalidDataException("Corpus omits actual assets, UI or C# bridge closure.");
        if(!Directory.Exists(corpusRoot))throw new DirectoryNotFoundException("Provision the verified app-scoped corpus at "+corpusRoot);
        NoLink(corpusRoot);
        foreach(var row in index.Files)
        {
            cancellation.ThrowIfCancellationRequested();
            string file=corpusRoot;
            foreach(string segment in Relative(row.Path).Split('/')){file=Path.Combine(file,segment);NoLink(file);}
            using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(stream.Length!=row.Bytes)throw new InvalidDataException("External corpus length changed: "+row.Path);
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            while((count=stream.Read(buffer))>0){cancellation.ThrowIfCancellationRequested();hash.AppendData(buffer,0,count);}
            if(!Convert.ToHexString(hash.GetHashAndReset()).Equals(row.Sha256,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("External corpus bytes changed: "+row.Path);
            if(stream.Length!=row.Bytes)throw new InvalidDataException("External corpus changed during verification: "+row.Path);
        }
        return new(corpusRoot,Path.Combine(corpusRoot,assets),Path.Combine(corpusRoot,bridge),identity);
    }
}
