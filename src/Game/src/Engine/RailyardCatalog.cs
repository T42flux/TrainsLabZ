using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public enum RailyardSort { Name, Favorite, Origin, Company }
public sealed record RailyardEntry(string Kuid,string Name,string Origin,string Company,
    string Description,QuickDriveVehicleTemplate Template)
{
    internal string? InitialCargoText98 { get; init; }
    internal string InformationText98 => InitialCargoText98 is not { } initial ? Description :
        string.IsNullOrWhiteSpace(Description) ? initial : Description + "\n\n" + initial;
}

/// <summary>Original installed rolling stock and shed, without route placements.
/// Mesh/attachment validation is shared with normal QuickDrive.</summary>
public sealed class RailyardCatalog
{
    public required VisualCatalog Visuals { get; init; }
    public required IReadOnlyList<RailyardEntry> Entries { get; init; }
    public required IReadOnlyList<int> ShedMeshIds { get; init; }
    public required IReadOnlySet<string> SourceFavorites { get; init; }
    public VehicleAnimationCatalogue? Animations { get; init; }
    public string AssetsDir {get;private set;}="";
    internal IReadOnlyList<PreparedLocalVehicle98> PreparedVehicles98 { get; init; } = Array.Empty<PreparedLocalVehicle98>();
    public NativeRailyardVehicleControls78 VehicleControls {get;private set;}=null!;
    public static RailyardCatalog Load(string assetsDir) => Load(assetsDir, null);

    internal static RailyardCatalog Load(string assetsDir, string? state)
    {
        var visuals=AssetLoader.LoadVisualCatalog(assetsDir);
        TrainPhysicsCatalog.Load(assetsDir);
        string dir=Path.Combine(assetsDir,"catalog");
        var models=QuickDriveVehicleTemplates.LoadPreview(visuals,Path.Combine(dir,"quickdrive_vehicle_templates.json"));
        using var metadata=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"railyard_vehicle_metadata.json")));
        if(metadata.RootElement.GetProperty("schema").GetString()!="trainzlab-original-railyard-vehicle-metadata/1")
            throw new InvalidDataException("Unsupported Railyard metadata.");
        var entries=new Dictionary<string,RailyardEntry>(StringComparer.Ordinal);
        foreach(var row in metadata.RootElement.GetProperty("vehicles").EnumerateArray())
        {
            string key=row.GetProperty("kuid").GetString()!;
            if(!models.TryGetValue(key,out var model))throw new InvalidDataException("Railyard model missing: "+key);
            var value=row.GetProperty("metadata");
            string Text(string field)=>value.TryGetProperty(field,out var text)&&text.ValueKind==JsonValueKind.String?text.GetString()??"":"";
            string name=Text("name");if(string.IsNullOrWhiteSpace(name))name=Text("username");
            if(string.IsNullOrWhiteSpace(name))name=model.Name;
            if(!entries.TryAdd(key,new(key,name.Trim(),SourceOrigin93(value),Text("company"),Text("description"),model)))
                throw new InvalidDataException("Duplicate Railyard metadata: "+key);
        }
        if(entries.Count!=models.Count)throw new InvalidDataException("Railyard metadata/model coverage differs.");
        using var shed=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"railyard_environment.json")));
        if(shed.RootElement.GetProperty("schema").GetString()!="trainzlab-original-railyard-environment/1"||
            shed.RootElement.GetProperty("kuid").GetString()!="-1:717")throw new InvalidDataException("Wrong original Railyard shed.");
        using(var stream=File.OpenRead(Path.Combine(dir,"meshes.bin")))
            if(Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant()!=shed.RootElement.GetProperty("catalogMeshSha256").GetString())
                throw new InvalidDataException("Railyard shed catalogue hash mismatch.");
        var ids=new List<int>();
        foreach(var part in shed.RootElement.GetProperty("parts").EnumerateArray())
        {
            int id=part.GetProperty("meshId").GetInt32();
            if(id<0||id>=visuals.Meshes.Count||visuals.Meshes[id].Name!=part.GetProperty("mesh").GetString())
                throw new InvalidDataException("Railyard shed mesh identity changed.");
            ids.Add(id);
        }
        if(ids.Count==0||ids.Distinct().Count()!=ids.Count)throw new InvalidDataException("Invalid shed part coverage.");
        using var favorites=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"railyard_default_favorites.json")));
        var defaults=favorites.RootElement.GetProperty("favorites").EnumerateArray().Select(v=>v.GetString()!).ToHashSet(StringComparer.Ordinal);
        defaults.IntersectWith(entries.Keys);
        var prepared = AssetLoader.LoadPreparedVehicles98(state, assetsDir, visuals.Meshes, visuals.Materials, visuals.PreparedTextures98);
        var installedEntries = entries.Values.ToArray();
        foreach (var vehicle in prepared)
            entries.Add(vehicle.Template.Kuid, new(vehicle.Template.Kuid, vehicle.Template.Name, vehicle.Origin,
                vehicle.Company, vehicle.Description, vehicle.Template) { InitialCargoText98 = vehicle.InitialCargoText98 });
        var result=new RailyardCatalog(){Visuals=visuals,Entries=entries.Values.OrderBy(v=>v.Name,StringComparer.OrdinalIgnoreCase).ToArray(),ShedMeshIds=ids,SourceFavorites=defaults,
            PreparedVehicles98=prepared,
            Animations=VehicleAnimationCatalogue.IncludePrepared98(VehicleAnimationCatalogue.LoadOptional(assetsDir), prepared),AssetsDir=assetsDir};
        result.VehicleControls=NativeRailyardVehicleControls78.Load(assetsDir,installedEntries,result.Animations??
            throw new InvalidDataException("Original Railyard model resources are required for vehicle controls."));
        foreach (var vehicle in prepared) result.VehicleControls.AddPreparedVehicle98(vehicle);
        return result;
    }
    // Imported compatible source configs can use their native category tag
    // instead of the port metadata's origin alias. Never invent a company or
    // description; retain the original strings and asset KUID.
    internal static string SourceOrigin93(JsonElement metadata)
    {
        static string Text(JsonElement value,string key)=>value.TryGetProperty(key,out var field)&&field.ValueKind==JsonValueKind.String?field.GetString()??"":"";
        string origin=Text(metadata,"origin");
        return string.IsNullOrWhiteSpace(origin)?Text(metadata,"category-region-0"):origin;
    }
    public IEnumerable<RailyardEntry> Sort(RailyardPreferences prefs)
    {
        IEnumerable<RailyardEntry> source=Entries;
        if(prefs.FavoritesOnly)source=source.Where(e=>prefs.Favorites.Contains(e.Kuid));
        IOrderedEnumerable<RailyardEntry> result=prefs.Sort switch
        {
            RailyardSort.Favorite=>prefs.Descending?source.OrderBy(e=>prefs.Favorites.Contains(e.Kuid)):source.OrderByDescending(e=>prefs.Favorites.Contains(e.Kuid)),
            RailyardSort.Origin=>prefs.Descending?source.OrderByDescending(e=>e.Origin,StringComparer.OrdinalIgnoreCase):source.OrderBy(e=>e.Origin,StringComparer.OrdinalIgnoreCase),
            RailyardSort.Company=>prefs.Descending?source.OrderByDescending(e=>e.Company,StringComparer.OrdinalIgnoreCase):source.OrderBy(e=>e.Company,StringComparer.OrdinalIgnoreCase),
            _=>prefs.Descending?source.OrderByDescending(e=>e.Name,StringComparer.OrdinalIgnoreCase):source.OrderBy(e=>e.Name,StringComparer.OrdinalIgnoreCase),
        };
        return result.ThenBy(e=>e.Name,StringComparer.OrdinalIgnoreCase).ThenBy(e=>e.Kuid,StringComparer.Ordinal);
    }
}

public sealed class RailyardPreferences
{
    public int Version { get; set; }=1;
    public HashSet<string> Favorites { get; set; }=new(StringComparer.Ordinal);
    public RailyardSort Sort { get; set; }
    public bool Descending { get; set; }
    public bool FavoritesOnly { get; set; }
    public string? SelectedKuid { get; set; }
    public static string PathFor(string? stateDir)=>Path.Combine(PlayerDataLayout98.Settings(stateDir), "railyard.json");
    internal static RailyardPreferences FromCatalog98(RailyardCatalog catalog)
        =>new(){Favorites=new(catalog.SourceFavorites,StringComparer.Ordinal)};
    public static RailyardPreferences Load(string? stateDir,RailyardCatalog catalog)
    {
        string path=PathFor(stateDir);
        byte[] data;
        try { data=File.ReadAllBytes(path); }
        catch(Exception error) when(error is FileNotFoundException or DirectoryNotFoundException)
        {return FromCatalog98(catalog);}
        var prefs=JsonSerializer.Deserialize<RailyardPreferences>(data)??throw new InvalidDataException("Empty Railyard preferences.");
        if(prefs.Version!=1||!Enum.IsDefined(prefs.Sort)||prefs.Favorites is null)throw new InvalidDataException("Unsupported Railyard preferences.");
        prefs.Favorites=new(prefs.Favorites,StringComparer.Ordinal);
        return prefs;
    }
    public void Save(string? stateDir)
    {
        string path=PathFor(stateDir);Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ShellSettings.ReplaceSettingsDocument98(path,
            JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));
    }
}
