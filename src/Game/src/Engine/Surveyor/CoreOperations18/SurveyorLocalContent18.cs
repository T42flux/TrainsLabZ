#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SaveIntegration;
using TrainzLab.Platform;

namespace TrainzLab.Engine.Surveyor.CoreOperations18;

/// <summary>Real loose-original UserData registration. The durable authority is
/// the original configs/files themselves, re-indexed through NativeCatalog, not
/// an invented original assetdb binary or a JSON "published" acknowledgement.
/// Identity allocation remains the actual user's definition owner: SaveAs accepts
/// its explicitly allocated keys and never substitutes GUID/maxID+1 identities.</summary>
public sealed class SurveyorLocalContent18
{
    public sealed record Entry(SurveyorNativeKuid Route,SurveyorNativeKuid Session,string Name,string Directory,string Fingerprint);
    public sealed record Registration(Entry Entry,SurveyorNativeRoute Readback);
    private readonly string _root;
    private readonly int _actualUser;
    private readonly Dictionary<SurveyorNativeKuid,Entry> _profiles=new();
    private readonly Dictionary<SurveyorNativeKuid,Entry> _routes=new();
    private readonly object _gate=new();
    public SurveyorLocalContent18(string actualUserContentRoot,int actualOriginalUserId)
    {
        if(actualOriginalUserId!=-2&&(actualOriginalUserId<=0||actualOriginalUserId>=0x1fffffe))throw new ArgumentException("Actual original user-definition identity required (including original offline user -2).");
        _actualUser=actualOriginalUserId;_root=Path.GetFullPath(actualUserContentRoot);
        NoLinks(_root);Directory.CreateDirectory(_root);NoLinks(_root);Refresh();
    }
    private static void NoLinks(string path)
    {
        for(var item=new DirectoryInfo(Path.GetFullPath(path));item is not null;item=item.Parent)
            if(item.Exists&&(item.Attributes&FileAttributes.ReparsePoint)!=0&&!AppLinkPolicy95.OsManaged(item))throw new IOException("Local original content cannot traverse linked directories.");
    }
    private static string Hash(IReadOnlyDictionary<string,byte[]> files)=>SurveyorSaveBytes.BundleHash(files);
    private static SurveyorNativeRoute Read(string directory)
    {
        NoLinks(directory);var catalog=new SurveyorNativeCatalog();
        catalog.Admit(File.ReadAllBytes(Path.Combine(directory,"route","config.chump")));
        catalog.Admit(File.ReadAllBytes(Path.Combine(directory,"session","config.chump")));
        return SurveyorNativeRoute.ImportDirectory(directory,catalog);
    }
    public void Refresh()
    {
        lock(_gate)
        {
            var routes=new Dictionary<SurveyorNativeKuid,Entry>();var profiles=new Dictionary<SurveyorNativeKuid,Entry>();
            foreach(string directory in Directory.EnumerateDirectories(_root))
            {
                if(Path.GetFileName(directory).StartsWith(".",StringComparison.Ordinal))continue;
                if(!File.Exists(Path.Combine(directory,"route","config.chump"))||!File.Exists(Path.Combine(directory,"session","config.chump")))continue;
                var native=Read(directory);var entry=new Entry(native.RouteId,native.SessionId,native.SessionConfig.ReadText("username"),directory,Hash(native.EncodeFiles()));
                if(!profiles.TryAdd(entry.Session,entry))throw new InvalidDataException("Conflicting local original profile identities; do not choose one by filename/order.");
                if(routes.TryGetValue(entry.Route,out var prior))
                {
                    var old=Read(prior.Directory).EncodeFiles().Where(p=>p.Key.StartsWith("route/",StringComparison.Ordinal)).ToDictionary(p=>p.Key,p=>p.Value);
                    var next=native.EncodeFiles().Where(p=>p.Key.StartsWith("route/",StringComparison.Ordinal)).ToDictionary(p=>p.Key,p=>p.Value);
                    if(Hash(old)!=Hash(next))throw new InvalidDataException("Two local profiles refer to conflicting bytes for the same route identity.");
                }
                else routes.Add(entry.Route,entry);
            }
            if(routes.Keys.Intersect(profiles.Keys).Any())throw new InvalidDataException("A local content identity is used as both map and profile.");
            _routes.Clear();_profiles.Clear();foreach(var row in routes)_routes.Add(row.Key,row.Value);foreach(var row in profiles)_profiles.Add(row.Key,row.Value);
        }
    }
    public IReadOnlyList<Entry> Entries {get{lock(_gate)return _profiles.Values.OrderBy(e=>e.Name,StringComparer.Ordinal).ToArray();}}
    public Registration ResolveSession(SurveyorNativeKuid actualKey)
    {
        lock(_gate)
        {
            if(!_profiles.TryGetValue(actualKey,out var entry))throw new KeyNotFoundException("Local original profile is not registered: "+actualKey);
            var native=Read(entry.Directory);if(native.RouteId!=entry.Route||native.SessionId!=entry.Session||Hash(native.EncodeFiles())!=entry.Fingerprint)throw new InvalidDataException("Registered local content changed outside its owner; refresh/admit the actual new generation.");
            return new(entry,native);
        }
    }
    private void Identity(SurveyorNativeKuid key)
    {if(key.User!=_actualUser||key.Content==0||key.Content==uint.MaxValue)throw new ArgumentException("Use a real allocated key from the current original user definition, not a builtin/placeholder identity.");}
    private static byte[] Config(byte[] original,IReadOnlyDictionary<string,SurveyorNativeKuid> keys,string? username)
    {
        byte[] result=(byte[])original.Clone();var found=new HashSet<string>(StringComparer.Ordinal);int p=16;
        _=new SurveyorNativeConfig(result);
        while(p<result.Length)
        {
            int size=NativeBytes.Size(NativeBytes.U32(result,p));int end=checked(p+4+size);byte nameLength=result[p+4];
            string name=new UTF8Encoding(false,true).GetString(result,p+5,nameLength-1);int kind=p+5+nameLength,value=kind+1;
            if(keys.TryGetValue(name,out var key))
            {
                if(!found.Add(name)||result[kind]!=13||end-value!=8)throw new NotSupportedException("Original content identity/parent field is not a unique KUID type13: "+name);
                NativeBytes.U32(result,value,key.PackedUser);NativeBytes.U32(result,value+4,key.Content);
            }
            p=end;
        }
        if(found.Count!=keys.Count)throw new InvalidDataException("Original identity/parent field is missing; do not invent a config field.");
        var config=new SurveyorNativeConfig(result);if(username is not null)config.SetText("username",username);return config.Encode();
    }
    public Registration SaveAs23(SurveyorNativeRoute actualPublishedSource,SurveyorNativeKuid allocatedRouteKey,SurveyorNativeKuid allocatedSessionKey,string routeName,string sessionName,SurveyorNativeCatalog actualCatalog,TrainzLab.Engine.Surveyor.Backend22.SurveyorBoardSave22 actualConstruction)
    {
        var actualRegistry=new TrainzLab.Engine.Surveyor.Backend19.SurveyorLocalSaveAs19(_root,_actualUser);
        var result=actualRegistry.SaveAs(actualPublishedSource,new(_actualUser,allocatedRouteKey,allocatedSessionKey),actualCatalog,routeName,sessionName,actualConstruction);
        Refresh();var registered=ResolveSession(allocatedSessionKey);
        if(registered.Entry.Directory!=result.Entry.Directory||registered.Readback.RouteId!=allocatedRouteKey)throw new IOException("Legacy entry did not resolve the actual atomically registered native+construction handoff.");
        return registered;
    }
    public Registration SaveAs(SurveyorNativeRoute actualPublishedSource,SurveyorNativeKuid allocatedRouteKey,
        SurveyorNativeKuid allocatedSessionKey,string routeName,string sessionName)
    {
        Identity(allocatedRouteKey);Identity(allocatedSessionKey);
        if(allocatedRouteKey==allocatedSessionKey)throw new ArgumentException("Route and profile require distinct actual content identities.");
        if(allocatedRouteKey==actualPublishedSource.RouteId||allocatedRouteKey==actualPublishedSource.SessionId||allocatedSessionKey==actualPublishedSource.RouteId||allocatedSessionKey==actualPublishedSource.SessionId)throw new ArgumentException("SaveAs requires genuinely new original content keys, not relabelling the loaded assets.");
        lock(_gate)
        {
            Refresh();if(_routes.ContainsKey(allocatedRouteKey)||_profiles.ContainsKey(allocatedSessionKey)||_routes.ContainsKey(allocatedSessionKey)||_profiles.ContainsKey(allocatedRouteKey))throw new InvalidOperationException("Allocated original content key is already registered.");
            var files=actualPublishedSource.EncodeFiles().ToDictionary(p=>p.Key,p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);
            files["route/config.chump"]=Config(files["route/config.chump"],new Dictionary<string,SurveyorNativeKuid>{{"kuid",allocatedRouteKey}},routeName);
            files["session/config.chump"]=Config(files["session/config.chump"],new Dictionary<string,SurveyorNativeKuid>{{"kuid",allocatedSessionKey},{"map-kuid",allocatedRouteKey}},sessionName);
            // Original profile/rule/track/OBS/GND/unknown payloads stay byte-exact.
            // No scan-and-replace of coincident integers inside opaque data.
            var catalog=new SurveyorNativeCatalog();catalog.Admit(files["route/config.chump"]);catalog.Admit(files["session/config.chump"]);
            var proposed=new SurveyorNativeRoute(files,catalog);
            string name=$"kuid2_{allocatedSessionKey.User}_{allocatedSessionKey.Content}_{allocatedSessionKey.Version}";
            string destination=Path.Combine(_root,name),stage=Path.Combine(_root,".pending-"+name);
            if(Directory.Exists(destination)||File.Exists(destination)||Directory.Exists(stage)||File.Exists(stage))throw new IOException("Preserve existing/pending local content generation.");
            // Exclusive filesystem reservation, NOT an identity generator.
            string reservation=Path.Combine(_root,".reserve-"+name);
            string routeReservation=Path.Combine(_root,$".reserve-route-{allocatedRouteKey.User}_{allocatedRouteKey.Content}_{allocatedRouteKey.Version}");
            using var routeReserved=new FileStream(routeReservation,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None);
            using var reserved=new FileStream(reservation,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None);
            var storage=new SurveyorSaveArtifactFileSystem();storage.CreateNewDirectory(stage);
            foreach(var pair in files.OrderBy(p=>p.Key,StringComparer.Ordinal))storage.WriteNewAndFlush(Path.Combine(stage,pair.Key.Replace('/',Path.DirectorySeparatorChar)),pair.Value);
            var staged=Read(stage);if(Hash(staged.EncodeFiles())!=Hash(files)||staged.RouteId!=allocatedRouteKey||staged.SessionId!=allocatedSessionKey)throw new IOException("Local original SaveAs readback/parent identity mismatch.");
            storage.PublishNewDirectory(stage,destination);
            var readback=Read(destination);if(Hash(readback.EncodeFiles())!=Hash(files))throw new IOException("Published local original SaveAs changed bytes.");
            Refresh();var registered=ResolveSession(allocatedSessionKey);
            if(registered.Entry.Route!=allocatedRouteKey||registered.Entry.Directory!=destination||registered.Entry.Fingerprint!=Hash(files))throw new IOException("Real local original content lookup did not resolve the committed SaveAs.");
            return registered;
        }
    }
}
#endif
