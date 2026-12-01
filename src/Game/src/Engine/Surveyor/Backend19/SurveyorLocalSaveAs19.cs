#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend22;

namespace TrainzLab.Engine.Surveyor.Backend19;

/// <summary>Original loose bundles with one cross-process publication lock for
/// BOTH identity roles. Durable registration is the atomically renamed directory;
/// its index is rebuilt from original configs, never an assetdb acknowledgement.
/// Keys must already exist in the normal application's identity context.</summary>
public sealed class SurveyorLocalSaveAs19
{
    public sealed record IdentityContext(int User,SurveyorNativeKuid Route,SurveyorNativeKuid Profile);
    public sealed record Entry(SurveyorNativeKuid Route,SurveyorNativeKuid Profile,string Name,string Directory,string Sha256);
    public sealed record Registration(Entry Entry,SurveyorNativeRoute Readback);
    private readonly string _root;
    private readonly string? _legacyRoot;
    private readonly object _gate=new();
    private readonly int _user;
    internal int SearchFilterAuthor98 => _user;
    private Dictionary<SurveyorNativeKuid,Entry> _profiles=new();
    public SurveyorLocalSaveAs19(string localBundleRoot, int actualUser) : this(localBundleRoot, actualUser, null) { }

    public SurveyorLocalSaveAs19(string localBundleRoot, int actualUser, string? legacyBundleRoot)
    {
        if(actualUser!=-2&&(actualUser<=0||actualUser>=0x1fffffe))throw new ArgumentException("An actual original user identity is required.");
        _root=Path.GetFullPath(localBundleRoot);_user=actualUser;
        _legacyRoot = legacyBundleRoot is null ? null : Path.GetFullPath(legacyBundleRoot);
        NoLinks(_root);Directory.CreateDirectory(_root);NoLinks(_root);
        Refresh();
    }
    private static void NoLinks(string path)
    {
        for(var directory=new DirectoryInfo(Path.GetFullPath(path));directory is not null;directory=directory.Parent)
            if(directory.Exists&&(directory.Attributes&FileAttributes.ReparsePoint)!=0&&!AppLinkPolicy95.OsManaged(directory))throw new IOException("Local content paths must not traverse links.");
        if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Local content file must not be linked.");
    }
    private FileStream Lock()
    {
        NoLinks(_root);string path=Path.Combine(_root,".surveyor-publication.lock");NoLinks(path);
        // OpenOrCreate allows recovery after a process dies. A stale filename is
        // not a permanent reservation. FileShare.None serializes every key role.
        return new(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    }
    private static string Hash(IReadOnlyDictionary<string,byte[]> files)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> length=stackalloc byte[8];
        foreach(var item in files.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            byte[] name=Encoding.UTF8.GetBytes(item.Key);
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(length,name.Length);hash.AppendData(length);hash.AppendData(name);
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(length,item.Value.LongLength);hash.AppendData(length);hash.AppendData(item.Value);
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
    private static SurveyorNativeRoute Read(string directory)
    {
        NoLinks(directory);string route=Path.Combine(directory,"route","config.chump"),profile=Path.Combine(directory,"session","config.chump");
        NoLinks(Path.GetDirectoryName(route)!);NoLinks(Path.GetDirectoryName(profile)!);NoLinks(route);NoLinks(profile);
        var catalog=new SurveyorNativeCatalog();catalog.Admit(File.ReadAllBytes(route));catalog.Admit(File.ReadAllBytes(profile));
        var bundle=SurveyorNativeRoute.ImportDirectory(directory,catalog);SurveyorBoardConstruction22.ValidateHandoff(bundle.EncodeFiles());return bundle;
    }
    private IEnumerable<string> BundleDirectories()
    {
        if (_legacyRoot is null)
        {
            foreach (string directory in Directory.EnumerateDirectories(_root)) yield return directory;
            yield break;
        }
        if (Directory.Exists(_legacyRoot))
        {
            NoLinks(_legacyRoot);
            foreach (string directory in Directory.EnumerateDirectories(_legacyRoot)) yield return directory;
        }
        foreach (string bucket in Directory.EnumerateDirectories(_root, "hash-??"))
        {
            NoLinks(bucket);
            foreach (string directory in Directory.EnumerateDirectories(bucket)) yield return directory;
        }
    }

    private Dictionary<SurveyorNativeKuid,Entry> ReadIndex()
    {
        var profiles=new Dictionary<SurveyorNativeKuid,Entry>();var routes=new Dictionary<SurveyorNativeKuid,string>();
        foreach(string directory in BundleDirectories().OrderBy(p=>p,StringComparer.Ordinal))
        {
            if(Path.GetFileName(directory).StartsWith(".",StringComparison.Ordinal))continue;
            NoLinks(directory);
            if(!File.Exists(Path.Combine(directory,"route","config.chump"))||!File.Exists(Path.Combine(directory,"session","config.chump")))continue;
            var bundle=Read(directory);var files=bundle.EncodeFiles();
            string routeHash=Hash(files.Where(p=>p.Key.StartsWith("route/",StringComparison.Ordinal)).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal));
            if(routes.TryGetValue(bundle.RouteId,out string? previous)&&previous!=routeHash)throw new InvalidDataException("Conflicting local route identity.");
            routes[bundle.RouteId]=routeHash;
            var entry=new Entry(bundle.RouteId,bundle.SessionId,bundle.SessionConfig.ReadText("username"),directory,Hash(files));
            if(profiles.TryGetValue(bundle.SessionId,out var duplicate))
            {
                if(duplicate.Route!=entry.Route||duplicate.Sha256!=entry.Sha256)
                    throw new InvalidDataException("Conflicting local profile identity.");
                // The content and original KUIDs are identical. Prefer the current-layout copy.
                if(IsCurrentBundle05(directory)&&!IsCurrentBundle05(duplicate.Directory))
                    profiles[bundle.SessionId]=entry;
                continue;
            }
            profiles.Add(bundle.SessionId,entry);
        }
        if(routes.Keys.Intersect(profiles.Keys).Any())throw new InvalidDataException("A local identity is used for both map and profile.");
        return profiles;
    }
    private bool IsCurrentBundle05(string directory)
    {
        if(_legacyRoot is null)return true;
        string? parent=Path.GetDirectoryName(directory);
        return parent is not null&&string.Equals(Path.GetDirectoryName(parent),_root,StringComparison.OrdinalIgnoreCase);
    }

    public void Refresh(){lock(_gate){using var held=Lock();_profiles=ReadIndex();}}
    public IReadOnlyList<Entry> Entries{get{lock(_gate)return _profiles.Values.OrderBy(p=>p.Name,StringComparer.Ordinal).ToArray();}}
    public Registration Resolve(SurveyorNativeKuid profile)
    {
        lock(_gate)
        {
            using var held=Lock();var index=ReadIndex();
            if(!index.TryGetValue(profile,out var entry))throw new KeyNotFoundException("Local profile is not registered.");
            var bundle=Read(entry.Directory);if(Hash(bundle.EncodeFiles())!=entry.Sha256)throw new IOException("Local profile changed during readback.");
            _profiles=index;return new(entry,bundle);
        }
    }
    private void RequireIdentity(IdentityContext context,SurveyorNativeRoute source,SurveyorNativeCatalog actualCatalog)
    {
        if(context.User!=_user)throw new ArgumentException("SaveAs identity context belongs to another original user.");
        foreach(var key in new[]{context.Route,context.Profile})
        {
            if(key.User!=_user||key.Content==0||key.Content==uint.MaxValue)throw new ArgumentException("SaveAs needs valid already-allocated original keys.");
            if(key==source.RouteId||key==source.SessionId||actualCatalog.Contains(key))throw new InvalidOperationException("SaveAs cannot reuse an existing source/catalog identity.");
        }
        if(context.Route==context.Profile)throw new ArgumentException("Map and profile require distinct allocated keys.");
    }
    private static byte[] Rewrite(byte[] original,string name,IReadOnlyDictionary<string,SurveyorNativeKuid> replacements)
    {
        var config=new SurveyorNativeConfig(original);byte[] result=config.Encode();
        foreach(var item in replacements)
        {
            _=config.ReadKuid(item.Key);int offset=16,count=0;
            while(offset<result.Length)
            {
                int size=checked((int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(result.AsSpan(offset,4)));
                int length=result[offset+4],value=offset+6+length;
                if(Encoding.UTF8.GetString(result,offset+5,length-1)==item.Key)
                {
                    if(++count!=1)throw new InvalidDataException("Duplicate original identity field.");
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(value,4),item.Value.PackedUser);
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(value+4,4),item.Value.Content);
                }
                offset=checked(offset+4+size);
            }
            if(count!=1)throw new InvalidDataException("Missing original identity field.");
        }
        var rewritten=new SurveyorNativeConfig(result);rewritten.SetText("username",name);return rewritten.Encode();
    }
    public Registration SaveAs(SurveyorNativeRoute publishedSource,IdentityContext context,SurveyorNativeCatalog actualCatalog,string routeName,string profileName,SurveyorBoardSave22? construction22=null)
    {
        ArgumentNullException.ThrowIfNull(context);ArgumentNullException.ThrowIfNull(actualCatalog);
        RequireIdentity(context,publishedSource,actualCatalog);
        lock(_gate)
        {
            using var held=Lock();var index=ReadIndex();var occupied=index.Values.SelectMany(e=>new[]{e.Route,e.Profile}).ToHashSet();
            if(occupied.Contains(context.Route)||occupied.Contains(context.Profile))throw new InvalidOperationException("Allocated key is already registered in either identity role.");
            var source22=publishedSource.EncodeFiles();construction22?.VerifyCurrent(source22);
            byte[]? dependency22=construction22?.Encode();if(dependency22 is null)source22.TryGetValue(SurveyorBoardConstruction22.RelativeFile,out dependency22);
            if(dependency22 is null)throw new InvalidDataException("SaveAs requires actual construction dependency authority, not absent donor provenance.");
            var files=SurveyorBoardConstruction22.NativeFiles(source22);
            files["route/config.chump"]=Rewrite(files["route/config.chump"],routeName,new Dictionary<string,SurveyorNativeKuid>{{"kuid",context.Route}});
            files["session/config.chump"]=Rewrite(files["session/config.chump"],profileName,new Dictionary<string,SurveyorNativeKuid>{{"kuid",context.Profile},{"map-kuid",context.Route}});
            files.Add(SurveyorBoardConstruction22.RelativeFile,SurveyorBoardConstruction22.RebindSaveAs(dependency22,SurveyorBoardConstruction22.NativeFiles(source22),files));
            var catalog=new SurveyorNativeCatalog();catalog.Admit(files["route/config.chump"]);catalog.Admit(files["session/config.chump"]);
            _=new SurveyorNativeRoute(files,catalog);
            string number(uint v)=>v.ToString(CultureInfo.InvariantCulture);
            string name="kuid2_"+_user.ToString(CultureInfo.InvariantCulture)+"_"+number(context.Profile.Content)+"_"+number(context.Profile.Version);
            string parent = _root;
            if (_legacyRoot is not null)
            {
                // ANG1 0x71B784 folds the user/content XOR to one byte. The revision is independent.
                uint value = unchecked((uint)context.Profile.User) ^ context.Profile.Content;
                byte bucket = (byte)((value ^ (value >> 8) ^ (value >> 16) ^ (value >> 24)) & 0xff);
                parent = Path.Combine(_root, $"hash-{bucket:X2}");
                name = context.Profile.Version == 0
                    ? FormattableString.Invariant($"kuid {_user} {context.Profile.Content}")
                    : FormattableString.Invariant($"kuid2 {_user} {context.Profile.Content} {context.Profile.Version}");
                NoLinks(parent);
                Directory.CreateDirectory(parent);
            }
            string destination=Path.Combine(parent,name),stage=Path.Combine(parent,".pending-"+name);
            if(Directory.Exists(destination)||File.Exists(destination)||Directory.Exists(stage)||File.Exists(stage))throw new IOException("Preserve an existing or failed publication generation.");
            Directory.CreateDirectory(stage);
            // Failure keeps this exact stage. No recursive deletion or overwrite.
            foreach(var file in files.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {
                string path=Path.Combine(stage,file.Key.Replace('/',Path.DirectorySeparatorChar));Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);stream.Write(file.Value);stream.Flush(true);
            }
            string expected=Hash(files);var staged=Read(stage);
            if(Hash(staged.EncodeFiles())!=expected||staged.RouteId!=context.Route||staged.SessionId!=context.Profile)throw new IOException("Staged original SaveAs readback mismatch.");
            construction22?.VerifyCurrent(source22);
            global::TrainzLab.Engine.Surveyor.SaveIntegration.SurveyorSaveArtifactFileSystem.MoveNewDirectory98(stage, destination);
            var committed=Read(destination);var next=ReadIndex();
            if(!next.TryGetValue(context.Profile,out var registration)||registration.Route!=context.Route||registration.Sha256!=expected||Hash(committed.EncodeFiles())!=expected)throw new IOException("Committed original bundle did not re-index exactly.");
            construction22?.VerifyCurrent(source22);_profiles=next;return new(registration,committed);
        }
    }
}
#endif
