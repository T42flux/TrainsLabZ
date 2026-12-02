using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Source64 terrain from original GND vertices and original texture
/// header averages. The two captured Outback bakes match24,576 ARM-produced
/// RGB bytes. Other route bakes use the same reviewed source arithmetic;
/// complete viewport rendering and other Map elements remain separate.</summary>
public sealed class NativeMapTerrainSource
{
    public const int Pixels=64,BoardMetres=720;
    public const float UvInset=1f/256f;
    public sealed record Board(int H,int V,string RgbSha256,byte[] Rgb);
    public IReadOnlyList<Board> Boards {get;private init;}=[];
    public string ManifestSha256 {get;private init;}="";
    public string SourceGndSha256 {get;private init;}="";

    private const string BritishEditorGround98 = "ae1ced1b3f48be1cd7a70cadba0bac9894290046881e37636f8f042e3f7dee59";

    public static NativeMapTerrainSource Load(string mapDirectory) => Load(mapDirectory, null);

    internal static NativeMapTerrainSource Load(string mapDirectory, string? originalGround)
    {
        string mapId=Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory));
        (string manifestPin,string gndPin,int boardCount)=mapId switch
        {
            "new-route"=>("2be1631424f78f0306d7d5db91805c0d6b6f8fa2dacbc0050f8d9030a7b52b76","523f3bf03abee4f48300dda61a53397f93f0bf047df21d2f9e0a523eec79668f",1), // build97-fix1 blank template: one Grid board
            "rosworth-vale-sp2"=>("ddc047de50c67c18b64ad9a93189aebb133840666611080d9fcc710b9c2343e4","192566c96c1fb53ec27596d0048655cf377ace077b917fffff9245bdbb62a457",139),
            "british-midlands" when originalGround == BritishEditorGround98 => ("fa834d5336382e0150089d85b9cadb054430b4632731eb97dd65a572e1258ff4", BritishEditorGround98, 17),
            "british-midlands"=>("b1c4700ade87cf5cc0469bb61adedb3fa4a171152508c99ade97d767f8fbffab","ea1e36541e11e302dc9b19558c4ec3cfcd12bd1f7a593b3aa760fb87fd1f48ef",17),
            "outback-australia"=>("b2e94f58b1f5edb38c94a303dc7603661d226bb4d193ec91fe8a8947bfb4d6c5","1684d7c40245f4c03ce5564b5fcddbd2456528381f183ccd0c214ede10d04091",3),
            "usa-city-and-country"=>("b48b58eef891e070a5573981e64036a9d4ac5a4957c2b73e00f182fcbbe9831e","89f373ef13261119a3ce4c74324031123f7c52c293b01d3893225eab405a0939",12),
            "black-forest"=>("c9cb6eb1cae011b7fe30b82b916a1c31c5e89ac83a39fe4fbf9340f86ba282a4","ac723a7301cb5fa17f80aaf4bdf19a54e66a3d86d8df00574524278f79a91d6d",9),
            "northbay-county-ts10"=>("40d36ad56c90dad63f46cbee2e7460b6bec8a739003f9db9f004bae5c2afe456","557dcfd4e957fd5f9bffeb43f5762f5dda9457df9fbce670ba1826d4bfc0029a",30),
            "highland-valley-industries-trs22"=>("9549b032e0e7b05c91a03535158786cad84e05b8269d0f60df9697d51f26b87f","ccf77a0c2bcb3ee9182ee6501d0b4e2cdc3b099321288d4bd3f1a513e427ed34",4),
            "highland-valley-industries-legacy"=>("d11bb4c2856e2565561cb543cafd4f203a0662bb2127b8f46b174b4c113f2e6f","a8d5ab843e0ed5c62f9781334625b93b7be18fcad3cf6c260a78db72ddd7db71",18),
            _=>throw new NotSupportedException("Original Map terrain source has not been reviewed: "+mapId)
        };
        if (ImportedGroundIdentity98(mapId) is not null &&
            originalGround is not null && originalGround != gndPin)
            throw new InvalidDataException("Imported Map terrain cannot borrow another original ground identity: " + mapId);
        return LoadPinned(mapDirectory,mapId,manifestPin,gndPin,boardCount);
    }
#if TRAINZLAB_SURVEYOR_90S1
    public static NativeMapTerrainSource LoadReviewedBuiltinBritishEditor(string mapDirectory)
    {
        string mapId=Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory));
        if(mapId!="british-midlands")throw new InvalidDataException("Reviewed builtin editor Map context is not British Midlands.");
        // Exact independently produced builtin447264:100003 pair. This named
        // editor entry does NOT replace the normal Driver/local-clone pair.
        return Load(mapDirectory, BritishEditorGround98);
    }
#endif
    private static NativeMapTerrainSource LoadPinned(string mapDirectory,string mapId,string manifestPin,string gndPin,int boardCount)
    {
        byte[] manifest=File.ReadAllBytes(Path.Combine(mapDirectory,"native_map_terrain.json"));
        if(Hash(manifest)!=manifestPin)throw new InvalidDataException("Original Map terrain manifest fingerprint mismatch: "+mapId);
        using var document=JsonDocument.Parse(manifest);
        var root=document.RootElement;
        using var coverage=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(mapDirectory,"import_coverage.json")));
        if(root.GetProperty("schema").GetString()!="original-map-terrain/1"||
            root.GetProperty("mapId").GetString()!=mapId||root.GetProperty("sourceGndSha256").GetString()!=gndPin||
            coverage.RootElement.GetProperty("sourceHashes").GetProperty("mapfile.gnd").GetString()!=gndPin||
            root.GetProperty("width").GetInt32()!=Pixels||root.GetProperty("height").GetInt32()!=Pixels||
            root.GetProperty("format").GetString()!="RGB8"||root.GetProperty("boardMetres").GetInt32()!=BoardMetres||
            root.GetProperty("textureFilter").GetString()!="linear"||root.GetProperty("textureWrap").GetString()!="repeat")
            throw new InvalidDataException("Original Map terrain source contract mismatch: "+mapId);
        if (ImportedGroundIdentity98(mapId) is { } imported)
            VerifyImportedGround98(mapDirectory, mapId, root, imported.Route, imported.Version);
        var boards=new List<Board>();var identities=new HashSet<(int,int)>();
        foreach(var row in root.GetProperty("boards").EnumerateArray())
        {
            int h=row.GetProperty("h").GetInt32(),v=row.GetProperty("v").GetInt32();
            string file=$"native_map_terrain/board_{h}_{v}.rgb";
            if(row.GetProperty("file").GetString()!=file||!identities.Add((h,v)))
                throw new InvalidDataException("Original Map terrain board identity mismatch.");
            byte[] rgb=File.ReadAllBytes(Path.Combine(mapDirectory,file));
            string hash=Hash(rgb);
            if(rgb.Length!=Pixels*Pixels*3||hash!=row.GetProperty("rgbSha256").GetString())
                throw new InvalidDataException("Original Map terrain RGB fingerprint mismatch: "+file);
            boards.Add(new(h,v,hash,rgb));
        }
        if(boards.Count!=boardCount)throw new InvalidDataException("Original Map terrain board count mismatch: "+mapId);
        return new(){Boards=boards,ManifestSha256=manifestPin,SourceGndSha256=gndPin};
    }
    private static (string Route, int Version)? ImportedGroundIdentity98(string mapId) => mapId switch
    {
        "northbay-county-ts10" => ("44700:829045:1", 13),
        "highland-valley-industries-trs22" => ("852338:100184:0", 28),
        "highland-valley-industries-legacy" => ("946830:100004:0", 14),
        _ => null
    };

    private static void VerifyImportedGround98(string directory, string mapId, JsonElement source, string route, int version)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        string? bank = source.GetProperty("sourceGroundBankSha256").GetString();
        var authority = manifest.RootElement;
        if (source.GetProperty("routeKuid").GetString() != route || source.GetProperty("sourceGndVersion").GetInt32() != version ||
            authority.GetProperty("id").GetString() != mapId || authority.GetProperty("sourceRoute").GetProperty("kuid").GetString() != route ||
            authority.GetProperty("externalGroundCatalogue98").GetProperty("manifestSha256").GetString() != bank ||
            UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, "external-ground-catalogue", "manifest.json"), 1024 * 1024) != bank)
            throw new InvalidDataException("Imported Map terrain and its exact route palette differ: " + mapId);
        foreach (var member in source.GetProperty("sourceHashes").EnumerateObject())
        {
            if (Path.GetFileName(member.Name) != member.Name || Path.GetExtension(member.Name) != ".gnd" ||
                UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, "native-source", "route", member.Name), 8 * 1024 * 1024) != member.Value.GetString())
                throw new InvalidDataException("Imported Map terrain Classic ground member changed: " + member.Name);
        }
    }

    /// <summary>build97-fix1: a blank route's own boards (minimap tiles of its GND).</summary>
    internal static NativeMapTerrainSource FromBoards97f1(IReadOnlyList<Board> boards,string gndSha256)=>new(){Boards=boards,ManifestSha256="",SourceGndSha256=gndSha256};
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
