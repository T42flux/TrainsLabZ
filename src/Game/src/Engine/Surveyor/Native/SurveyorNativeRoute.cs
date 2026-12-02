using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TrainzLab.Engine.Surveyor.Native;

public sealed record SurveyorNativeAdmission(SurveyorNativeKuid Key,string Kind,string SourceConfigSha256);

/// <summary>Admission from ACTUAL original config.chump identity/kind, not
/// inferred mesh names or created GUIDs. This catalog is not the native assetdb.</summary>
public sealed class SurveyorNativeCatalog
{
    private readonly Dictionary<SurveyorNativeKuid,SurveyorNativeAdmission> _assets=new();
    public IReadOnlyList<SurveyorNativeAdmission> Entries=>_assets.Values.ToArray();
    public SurveyorNativeAdmission Admit(byte[] originalConfig)
    {
        var config=new SurveyorNativeConfig(originalConfig);var row=new SurveyorNativeAdmission(config.ReadKuid("kuid"),config.ReadText("kind"),NativeBytes.Hash(originalConfig));
        if(_assets.TryGetValue(row.Key,out var existing)&&existing.SourceConfigSha256!=row.SourceConfigSha256)throw new InvalidDataException("Conflicting source catalog identity: "+row.Key);
        _assets[row.Key]=row;return row;
    }
    public bool Contains(SurveyorNativeKuid key)=>_assets.ContainsKey(key);
    public void Require(SurveyorNativeKuid key,string kind)
    {if(!_assets.TryGetValue(key,out var row)||row.Kind!=kind)throw new InvalidDataException("Missing/wrong-kind ORIGINAL source catalog admission: "+key);}
}

/// <summary>Lossless original route+profile bundle editor. All files, including
/// unknown profile.dat/rules/bookmarks/extension payloads, remain source bytes.
/// Only positively decoded members are editable. Export is a fresh directory
/// with ORIGINAL file formats and IDs, not a new editor-document format.</summary>
public sealed class SurveyorNativeRoute
{
    private readonly Dictionary<string,byte[]> _original;
    private readonly Dictionary<string,byte[]> _files;
    public SurveyorNativeConfig RouteConfig {get;}
    public SurveyorNativeConfig SessionConfig {get;}
    public SurveyorNativeLayers RouteLayers {get;}
    public SurveyorNativeLayers SessionLayers {get;}
    public SurveyorNativeRecords RouteObjects {get;}
    public SurveyorNativeRecords SessionObjects {get;}
    public SurveyorNativeGround Ground {get;}
    public SurveyorNativeTrack Track {get;}
    public SurveyorNativeTrack SessionTrack {get;}
    public SurveyorNativeRecords Trains {get;}
    public SurveyorNativeKuid RouteId=>RouteConfig.ReadKuid("kuid");
    public SurveyorNativeKuid SessionId=>SessionConfig.ReadKuid("kuid");
    private static string Clean(string name)
    {
        if(string.IsNullOrWhiteSpace(name)||name.Contains('\\')||name.StartsWith('/')||name.Contains(':')||name.Split('/').Any(p=>p is "" or "." or ".."))throw new ArgumentException("Unsafe original bundle relative path.");
        return name;
    }
    internal bool RouteOnly98 { get; }
    public SurveyorNativeRoute(IReadOnlyDictionary<string,byte[]> files,SurveyorNativeCatalog catalog)
        : this(files, catalog, false) { }
    internal SurveyorNativeRoute(IReadOnlyDictionary<string,byte[]> files,SurveyorNativeCatalog catalog,bool routeOnly98)
    {
        _original=files.ToDictionary(p=>Clean(p.Key),p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);
        _files=_original.ToDictionary(p=>p.Key,p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);
        byte[] FileAt(string name)=>_files.TryGetValue(name,out var data)?data:throw new InvalidDataException("Missing original bundle file: "+name);
        RouteConfig=new(FileAt("route/config.chump"));SessionConfig=new(FileAt("session/config.chump"));
        if(RouteConfig.ReadText("kind")!="map"||SessionConfig.ReadText("kind")!="profile"||SessionConfig.ReadKuid("map-kuid")!=RouteId)throw new InvalidDataException("Original map/profile identity/admission mismatch.");
        // Source catalog admission is explicit/read-only during import/edit.
        // Editing a username must not masquerade as a second source asset or
        // replace the catalog's original config fingerprint.
        catalog.Require(RouteId,"map");catalog.Require(SessionId,"profile");
        RouteLayers=new(FileAt("route/mapfile.lyr"),1);SessionLayers=new(FileAt("session/profile.lyr"),2);
        RouteObjects=new(FileAt("route/mapfile.obs"),0,9);SessionObjects=new(FileAt("session/profile.obs"),0,9);
        if(RouteObjects.EndOffset!=FileAt("route/mapfile.obs").Length||SessionObjects.EndOffset!=FileAt("session/profile.obs").Length)throw new InvalidDataException("Original OBS trailing bytes require an explicit format contract.");
        Ground=new(FileAt("route/mapfile.gnd"));Track=new(FileAt("route/mapfile.trk"));SessionTrack=new(FileAt("session/profile.trk"));Trains=new(FileAt("route/mapfile.trc"));
        if (SessionTrack.IsPartitioned ||
            (Track.IsPartitioned && RouteId != new SurveyorNativeKuid(100184, 852338)))
            throw new InvalidDataException("Partitioned Highland track belongs to its original route bank.");
        bool firstSave98 = !routeOnly98 && RouteId == SurveyorNorthbayRouteOnly98.NativeMap &&
            SessionId == NorthbayFirstSaveEditor98.NativeProfile && RouteLayers.Version is 1 or 2 &&
            SessionLayers.Version == 4 && !Trains.IsHighlandEmptyTrc98;
        if (firstSave98) NorthbayFirstSaveEditor98.RequireDat(FileAt("session/profile.dat"));
        if (!firstSave98 && (RouteLayers.Version == 4 || SessionLayers.Version == 4 || Trains.IsHighlandEmptyTrc98) &&
            (RouteId != new SurveyorNativeKuid(100184, 852338) || SessionId != new SurveyorNativeKuid(100185, 852338) ||
             RouteLayers.Version != 4 || SessionLayers.Version != 4 || !Trains.IsHighlandEmptyTrc98 || !Track.IsPartitioned))
            throw new InvalidDataException("Native Highland layers and empty route trains belong to the exact paired profile.");
        if(Trains.EndOffset!=FileAt("route/mapfile.trc").Length)throw new InvalidDataException("Original TRC trailing bytes require an explicit format contract.");
        RouteOnly98 = routeOnly98;
        if (routeOnly98)
        {
            if (SessionId != new SurveyorNativeKuid(RouteId.Content, 970000) ||
                _files.ContainsKey("session/profile.dat") || SessionObjects.Records.Count != 0 || SessionTrack.RawLinks.Count != 0)
                throw new InvalidDataException("Map-only source requires its own empty working profile and no profile DAT.");
            _=FileAt("session/profile.rlr");
        }
        else _=FileAt("session/profile.dat"); // Retain opaque rule/type/ID bytes.
    }
    public IReadOnlyList<SurveyorNativeKuid> MissingResources(SurveyorNativeCatalog catalog)
    {
        var resources=RouteObjects.Records.Concat(SessionObjects.Records).Select(r=>r.Asset)
            .Concat(Track.RawLinks.Select(r=>r.Asset)).Concat(SessionTrack.RawLinks.Select(r=>r.Asset))
            .Concat(Ground.Sections.SelectMany(s=>Ground.PaletteAt(s.X,s.Y)).Where(k=>k.HasValue).Select(k=>k!.Value));
        // TrainControls' sentinel key is not a traincar asset. Its opaque
        // per-vehicle resources are NOT guessed by scanning matching byte strings.
        return resources.Where(k=>!catalog.Contains(k)).Distinct().ToArray();
    }
    public byte[] OriginalFile(string relative)=>(byte[])_original[Clean(relative)].Clone();
    public IReadOnlyDictionary<string,byte[]> EncodeFiles()
    {
        var result=_files.ToDictionary(p=>p.Key,p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);
        result["route/config.chump"]=RouteConfig.Encode();result["session/config.chump"]=SessionConfig.Encode();
        result["route/mapfile.lyr"]=RouteLayers.Encode();result["session/profile.lyr"]=SessionLayers.Encode();
        result["route/mapfile.obs"]=RouteObjects.Encode();result["session/profile.obs"]=SessionObjects.Encode();
        result["route/mapfile.gnd"]=Ground.Encode();result["route/mapfile.trk"]=Track.Encode();result["session/profile.trk"]=SessionTrack.Encode();result["route/mapfile.trc"]=Trains.Encode();
        return result;
    }
    public static SurveyorNativeRoute ImportDirectory(string source,SurveyorNativeCatalog catalog)
        => ImportDirectory(source, catalog, false);
    internal static SurveyorNativeRoute ImportDirectory(string source,SurveyorNativeCatalog catalog,bool routeOnly98)
    {
        string root=Path.GetFullPath(source);var files=new Dictionary<string,byte[]>(StringComparer.Ordinal);long total=0;
        void Read(string directory)
        {
            if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Original bundle import does not traverse directory links.");
            foreach(string path in Directory.EnumerateFileSystemEntries(directory))
            {
                var attributes=File.GetAttributes(path);if((attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Original bundle contains a linked entry.");
                if((attributes&FileAttributes.Directory)!=0){Read(path);continue;}
                long n=new FileInfo(path).Length;total+=n;if(n>128*1024*1024||total>512*1024*1024||files.Count>=4096)throw new InvalidDataException("Original bundle exceeds bounded import limits.");
                files.Add(Clean(Path.GetRelativePath(root,path).Replace('\\','/')),File.ReadAllBytes(path));
            }
        }
        Read(root);return new(files,catalog,routeOnly98);
    }
    public void ExportNew(string destination)
    {
        string full=Path.GetFullPath(destination),parent=Path.GetDirectoryName(full)!;
        if(Directory.Exists(full)||File.Exists(full))throw new IOException("Preserve existing output: "+full);
        if(!Directory.Exists(parent))throw new DirectoryNotFoundException(parent);
        string stage=Path.Combine(parent,".surveyor-native-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        // On failure keep the exact task-created stage as failure evidence;
        // never delete an input or recursively clean an unverified directory.
        foreach(var (relative,bytes) in EncodeFiles())
        {
            string path=Path.Combine(stage,Clean(relative).Replace('/',Path.DirectorySeparatorChar));Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);file.Write(bytes);file.Flush(true);
        }
        global::TrainzLab.Engine.Surveyor.SaveIntegration.SurveyorSaveArtifactFileSystem.MoveNewDirectory98(stage, full);
    }
}
