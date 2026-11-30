using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrainzLab.Platform.Android.Integration;

/// <summary>Verified single-pass APK copy and app-private immutable-epoch cache.
/// Warm metadata trust requires a VALID receipt and the SAME trusted OS boot.
/// After reboot/unknown boot/legacy epoch, hash existing bytes before accepting.
/// This is not protection against malicious same-UID/root code restoring metadata
/// or silent same-metadata bit rot. See staged durability/threat-model receipt.
/// No saves, original media, old/failed epochs or user stores are deleted.</summary>
public static partial class VerifiedContentDeployment
{
    public sealed record ContentFile(string Path,long Bytes,string Sha256);
    public sealed record ContentIndex(int Version,string AssetRoot,string BridgeRoot,ContentFile[] Files);
    public sealed record Deployment(string Root,string AssetRoot,string BridgeRoot,string IndexSha256)
    { public Metrics? Io {get;init;} }
    public sealed class Metrics
    {
        public long IndexBytesRead {get;internal set;}
        public long SourceBytesRead {get;internal set;}
        public long ExistingBytesRead {get;internal set;}
        public int SourceFilesOpened {get;internal set;}
        public int ExistingFilesOpened {get;internal set;}
        public int BufferedFileFlushes {get;internal set;}
        public int DurableReceiptFlushes {get;internal set;}
        public int MetadataFilesChecked {get;internal set;}
        public int UniqueBlobsCopied {get;internal set;}
        public int HardlinkedAliases {get;internal set;}
        public long LocalAliasBytesRead {get;internal set;}
        public string Policy {get;internal set;}="";
        public double ElapsedSeconds {get;internal set;}
    }
    public sealed record Progress(string Phase,int CompletedFiles,int TotalFiles,long ProcessedBytes,
        long TotalBytes,double ElapsedSeconds,string? RelativePath);
    public sealed record Options(string? TrustedBootIdentity=null,Action<Progress>? Report=null,
        Func<string,string,long,bool>? CreateVerifiedHardLink=null,Func<string,string,bool>? SameFile=null);
    private sealed record Stamp(string Path,long Bytes,long LastWriteUtcTicks);
    private sealed record Receipt(int Version,string IndexSha256,string? BootIdentity,Stamp[] Files);
    private sealed record Envelope(string PayloadSha256,Receipt Payload);
    [JsonSourceGenerationOptions(GenerationMode=JsonSourceGenerationMode.Metadata)]
    [JsonSerializable(typeof(ContentIndex))]
    [JsonSerializable(typeof(Envelope))]
    private sealed partial class DeploymentJson : JsonSerializerContext;

    private const string ReceiptName=".verified-content-receipt-v1.json";
    private static string Relative(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var parts=value.Replace('\\','/').Split('/');
        if(parts.Any(p=>p.Length==0||p is "." or ".."||p.Contains(':')||p.Contains('\0'))||
            parts[0].Equals(ReceiptName,StringComparison.OrdinalIgnoreCase)||parts[0].StartsWith(ReceiptName+".",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unsafe/reserved content path: "+value);
        return string.Join('/',parts);
    }
    private static void Digest(string value)
    {if(value is null||value.Length!=64||value.Any(c=>!char.IsAsciiHexDigit(c)))throw new InvalidDataException("Expected SHA256 content identity.");}
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static void NoLink(string path)
    {if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Content epoch contains a link: "+path);}
    private static string CheckedFile(string root,string relative,HashSet<string> checkedDirectories)
    {
        string current=root;string[] segments=Relative(relative).Split('/');
        for(int i=0;i<segments.Length;i++)
        {
            current=Path.Combine(current,segments[i]);
            if(i==segments.Length-1||checkedDirectories.Add(current))NoLink(current);
        }
        return current;
    }
    public static Deployment Deploy(IContentStorage source,string appPrivateContentRoot,string indexPath,
        string expectedIndexSha256,long maximumTotalBytes,CancellationToken cancellation)
        =>Deploy(source,appPrivateContentRoot,indexPath,expectedIndexSha256,maximumTotalBytes,cancellation,new());

    public static Deployment Deploy(IContentStorage source,string appPrivateContentRoot,string indexPath,
        string expectedIndexSha256,long maximumTotalBytes,CancellationToken cancellation,Options options)
    {
        Digest(expectedIndexSha256);if(maximumTotalBytes<1)throw new ArgumentOutOfRangeException(nameof(maximumTotalBytes));
        var timer=Stopwatch.StartNew();var io=new Metrics();double lastReport=-1;string? lastPhase=null;
        int completed=0;long processed=0,total=0;ContentIndex? index=null;
        void Report(string phase,string? path=null,bool force=false)
        {
            if(force||phase!=lastPhase||timer.Elapsed.TotalSeconds-lastReport>=.1)
            {lastPhase=phase;lastReport=timer.Elapsed.TotalSeconds;options.Report?.Invoke(new(phase,completed,index?.Files.Length??0,processed,total,lastReport,path));}
        }
        cancellation.ThrowIfCancellationRequested();Report("Read pinned index");
        byte[] buffer=new byte[65536],bytes;
        using(var input=source.OpenRead(Relative(indexPath)))using(var output=new MemoryStream())
        {
            int n;while((n=input.Read(buffer))>0)
            {cancellation.ThrowIfCancellationRequested();if(output.Length+n>16*1024*1024)throw new InvalidDataException("Index exceeds16MiB.");output.Write(buffer,0,n);io.IndexBytesRead+=n;}
            bytes=output.ToArray();
        }
        string identity=Hash(bytes);if(!identity.Equals(expectedIndexSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Build-pinned index SHA mismatch.");
        index=JsonSerializer.Deserialize(bytes,DeploymentJson.Default.ContentIndex)??throw new InvalidDataException("Empty content index.");
        if(index.Version!=1||index.Files is null||index.Files.Length==0)throw new InvalidDataException("Unsupported/empty content index.");
        string assets=Relative(index.AssetRoot),bridge=Relative(index.BridgeRoot);var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in index.Files)
        {
            if(row is null||!names.Add(Relative(row.Path)))throw new InvalidDataException("Duplicate/case-aliased content path.");
            Digest(row.Sha256);if(row.Bytes<0||row.Bytes>maximumTotalBytes-total)throw new InvalidDataException("Content exceeds approved bytes.");total+=row.Bytes;
        }
        if(!names.Contains(assets+"/manifest.json")||!names.Contains(bridge+"/signal_configs.json"))throw new InvalidDataException("Missing actual assets/bridge metadata.");
        Directory.CreateDirectory(appPrivateContentRoot);NoLink(appPrivateContentRoot);
        string destination=Path.Combine(appPrivateContentRoot,identity);
        var directories=new HashSet<string>(StringComparer.Ordinal);var stamps=new List<Stamp>(index.Files.Length);
        bool existing=Directory.Exists(destination);string working=existing?destination:destination+".pending-"+Guid.NewGuid().ToString("N");
        if(!existing)Directory.CreateDirectory(working);NoLink(working);
        Receipt? previous=existing?ReadReceipt(working,identity,index):null;
        bool warm=previous is not null&&!string.IsNullOrWhiteSpace(options.TrustedBootIdentity)&&previous.BootIdentity==options.TrustedBootIdentity;
        bool changed=false;io.Policy=!existing?"single-pass verified first copy":warm?"same-boot receipt plus all-file metadata":"full verification: legacy/new-or-unknown boot";
        var canonicalByHash=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var hashedThisRun=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var compact=source as ICompactContentSource;
        if(compact is not null)
        {
            var advertised=compact.Entries.ToDictionary(r=>r.Path,StringComparer.Ordinal);
            if(advertised.Count!=index.Files.Length||index.Files.Any(r=>!advertised.TryGetValue(r.Path,out var entry)||entry.Bytes!=r.Bytes||entry.Sha256!=r.Sha256))
                throw new InvalidDataException("Compact provider differs from build-pinned logical index.");
        }
        Report(existing?(warm?"Validate cached metadata":"Verify existing content"):"Copy and verify");
        foreach(var row in index.Files)
        {
            cancellation.ThrowIfCancellationRequested();string file;
            if(!existing)
            {
                file=Path.Combine(working,Relative(row.Path));Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                // Fresh GUID epoch below app-private root. Never opens/replaces
                // an existing file or repairs an old epoch behind the user's back.
                bool alias=canonicalByHash.TryGetValue(row.Sha256,out string? canonical);
                if(alias&&options.CreateVerifiedHardLink is not null&&options.CreateVerifiedHardLink(canonical!,file,row.Bytes))
                {
                    if(options.SameFile is null||!options.SameFile(canonical!,file))throw new IOException("Alias materializer did not prove real same-file identity.");
                    NoLink(file);if(new FileInfo(file).Length!=row.Bytes)throw new InvalidDataException("Hardlinked alias length differs.");
                    io.HardlinkedAliases++;processed+=row.Bytes;
                }
                else
                {
                using var input=alias?new FileStream(canonical!,FileMode.Open,FileAccess.Read,FileShare.Read):compact?.OpenBlob(row.Sha256)??source.OpenRead(row.Path);
                if(!alias)io.SourceFilesOpened++;
                using var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);long count=0;int n;
                while((n=input.Read(buffer))>0)
                {
                    cancellation.ThrowIfCancellationRequested();count+=n;if(alias)io.LocalAliasBytesRead+=n;else io.SourceBytesRead+=n;
                    if(count>row.Bytes)throw new InvalidDataException("Source stream longer than pinned file: "+row.Path);
                    hash.AppendData(buffer,0,n);output.Write(buffer,0,n);processed+=n;Report("Copy and verify",row.Path);
                }
                if(count!=row.Bytes||!Convert.ToHexString(hash.GetHashAndReset()).Equals(row.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Source length/hash mismatch: "+row.Path);
                output.Flush();io.BufferedFileFlushes++; // No per-file fsync; see SAME-BOOT-only durability policy.
                }
                if(!alias){canonicalByHash.Add(row.Sha256,file);io.UniqueBlobsCopied++;}
                // An epoch's shared backing files are immutable. Do not let a
                // normal game write to one alias mutate every hardlinked alias.
                var attributes=File.GetAttributes(file);
                if((attributes&FileAttributes.ReadOnly)==0)File.SetAttributes(file,attributes|FileAttributes.ReadOnly);
            }
            else
            {
                file=CheckedFile(working,row.Path,directories);var info=new FileInfo(file);io.MetadataFilesChecked++;
                if(info.Length!=row.Bytes)throw new InvalidDataException("Installed file length changed: "+row.Path);
                var old=warm?previous!.Files[completed]:null;
                bool needsHash=!warm||old!.LastWriteUtcTicks!=info.LastWriteTimeUtc.Ticks;
                if(needsHash&&hashedThisRun.TryGetValue(row.Sha256,out string? verified)&&options.SameFile is not null&&options.SameFile(verified,file))
                {needsHash=false;processed+=row.Bytes;}
                if(needsHash)
                {
                    using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);io.ExistingFilesOpened++;
                    using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);int n;
                    while((n=stream.Read(buffer))>0){cancellation.ThrowIfCancellationRequested();hash.AppendData(buffer,0,n);processed+=n;io.ExistingBytesRead+=n;Report("Verify existing content",row.Path);}
                    if(!Convert.ToHexString(hash.GetHashAndReset()).Equals(row.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Installed content hash changed: "+row.Path);
                    info.Refresh();if(info.Length!=row.Bytes)throw new InvalidDataException("Installed file changed during verification: "+row.Path);
                    changed=true;
                    hashedThisRun[row.Sha256]=file;
                }
                var attributes=File.GetAttributes(file);
                if((attributes&FileAttributes.ReadOnly)==0)File.SetAttributes(file,attributes|FileAttributes.ReadOnly);
            }
            var stamp=new FileInfo(file);if(stamp.Length!=row.Bytes)throw new InvalidDataException("Copied/verified file length changed: "+row.Path);
            stamps.Add(new(row.Path,row.Bytes,stamp.LastWriteTimeUtc.Ticks));completed++;
            Report(existing?(warm?"Validate cached metadata":"Verify existing content"):"Copy and verify",row.Path);
        }
        cancellation.ThrowIfCancellationRequested();
        if(!existing||!warm||changed)
        {
            Report("Commit verified receipt",force:true);
            WriteReceipt(working,new(1,identity,options.TrustedBootIdentity,stamps.ToArray()),io);
        }
        cancellation.ThrowIfCancellationRequested();
        if(!existing){Report("Publish private epoch",force:true);Directory.Move(working,destination);}
        io.ElapsedSeconds=timer.Elapsed.TotalSeconds;Report("Content ready",force:true);
        return new(destination,Path.Combine(destination,assets),Path.Combine(destination,bridge),identity){Io=io};
    }
    private static Receipt? ReadReceipt(string root,string identity,ContentIndex index)
    {
        string path=Path.Combine(root,ReceiptName);if(!File.Exists(path))return null;NoLink(path);
        if(new FileInfo(path).Length>16*1024*1024)throw new InvalidDataException("Oversized completion receipt.");
        Envelope envelope;
        try{envelope=JsonSerializer.Deserialize(File.ReadAllBytes(path),DeploymentJson.Default.Envelope)??throw new InvalidDataException("Empty receipt.");}
        catch(JsonException error){throw new InvalidDataException("Corrupt completion receipt.",error);}
        var receipt=envelope.Payload;
        if(receipt is null||receipt.Version!=1||receipt.IndexSha256!=identity||receipt.Files is null||receipt.Files.Length!=index.Files.Length||
            Hash(JsonSerializer.SerializeToUtf8Bytes(receipt,DeploymentJson.Default.Receipt))!=envelope.PayloadSha256)throw new InvalidDataException("Completion receipt identity/checksum mismatch.");
        for(int i=0;i<receipt.Files.Length;i++)
            if(receipt.Files[i] is null||receipt.Files[i].Path!=index.Files[i].Path||receipt.Files[i].Bytes!=index.Files[i].Bytes)throw new InvalidDataException("Completion receipt file identities differ.");
        return receipt;
    }
    private static void WriteReceipt(string root,Receipt receipt,Metrics io)
    {
        string target=Path.Combine(root,ReceiptName),pending=target+".pending-"+Guid.NewGuid().ToString("N");
        var envelope=new Envelope(Hash(JsonSerializer.SerializeToUtf8Bytes(receipt,DeploymentJson.Default.Receipt)),receipt);
        using(var stream=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {JsonSerializer.Serialize(stream,envelope,DeploymentJson.Default.Envelope);stream.Flush(true);io.DurableReceiptFlushes++;}
        // Same-directory atomic replacement. A failed/cancelled attempt is never
        // treated as a completed epoch; pending files/epochs are kept as evidence.
        File.Move(pending,target,true);
    }
}
