using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>A generated route launch has a route identity and native default
/// factory identity. It never claims an installed profile KUID or profile bytes.</summary>
public sealed record NativeRouteQuickDriveIdentity115(string MapId,string RouteKuid,
    string RouteSha256,string NativeDefaultsSha256)
{
    public const string NativeDefaultsCodeSha256="0005c11212d778acfb6f0814f4090261bc4f766191a1e741dd95dad74f464661";
    public string Hash=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
        new{MapId,RouteKuid,RouteSha256,NativeDefaultsSha256}))).ToLowerInvariant();
    public string RuntimeId=>"route-quickdrive:"+MapId+":"+Hash;
    public void Validate(SceneAssets assets)
    {
        if(assets.MapId!=MapId||assets.AuthoredRoute?.Sha256!=RouteSha256||
            NativeDefaultsSha256!=NativeDefaultsCodeSha256||string.IsNullOrWhiteSpace(RouteKuid))
            throw new InvalidDataException("Route QuickDrive source/default-service identity differs.");
        using var manifest=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"maps",MapId,"manifest.json")));
        var route=manifest.RootElement.GetProperty("sourceRoute");
        string kuid=route.ValueKind==JsonValueKind.String?route.GetString()!:route.GetProperty("kuid").GetString()!;
        if(kuid!=RouteKuid)throw new InvalidDataException("Route QuickDrive KUID differs from the installed route.");
    }
    public static NativeRouteQuickDriveIdentity115 Create(SceneAssets assets)
    {
        if(assets.AuthoredSession is not null)throw new InvalidDataException("An authored profile cannot become a route-only launch.");
        using var manifest=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"maps",assets.MapId,"manifest.json")));
        var route=manifest.RootElement.GetProperty("sourceRoute");
        string kuid=route.ValueKind==JsonValueKind.String?route.GetString()!:route.GetProperty("kuid").GetString()!;
        var value=new NativeRouteQuickDriveIdentity115(assets.MapId,kuid,
            assets.AuthoredRoute?.Sha256??throw new InvalidDataException("Route QuickDrive requires original route bytes."),NativeDefaultsCodeSha256);
        value.Validate(assets);return value;
    }
}

/// <summary>Original WorldState default factory43292c creates five real rule
/// assets in this order. Only the immutable class programs are reused. No
/// authored profile, authored properties, crew or fleet supplies this definition.</summary>
public static class NativeRouteQuickDriveDefaults115
{
    private sealed record Service(string ClassName,string Kuid,string LibrarySha256);
    private static readonly Service[] Services=
    [
        new("DriverSetupRule","-16:2025","2947547d3d6bce7eabb30b79a896ff4e8336e0ec5adfabf6c9683ffd40ba93e3"),
        new("DriverCommandRule","-3:10057","2d421fbbea07f3e08c53b82ce5f157ca5eb9c73798617009f2606d05ef4886e4"),
        new("CleanUpDerailedTrains","60850:89003","603b62fd996e4d37f5c4cc9f3119f284495858fd145c02fabd258d201834e183"),
        new("QuickDrive","401543:1184","c33a2d78d2071f55a97cb2fe519b9f293ed3d1758da38095c451da3649ec0e43"),
        new("ConsistDataHandler","401543:1180","8f62ec54d30b0fe3c2863f8b8a6d121ce327ea3187c4e814d220629d976d0d1e"),
    ];
    internal static bool OwnsService115(string className) => Services.Any(service => service.ClassName == className);

    private static Dictionary<string,JsonElement> Properties(string name)
    {
        object values=name switch
        {
            "QuickDrive"=>new Dictionary<string,object>{["isPrePlannedSession"]=0,["dspatinit"]=0,
                ["startup-timehour"]=10,["startup-timemins"]=0,["startup-timerate"]=1,
                ["showonscreenhelp"]=1,["defaultodcc"]=1,["defaultderailmentrealism"]=1,
                ["defaultdriverunits"]=2,["lockcontrolmode"]=0,["lockderailmentrealism"]=0},
            "CleanUpDerailedTrains"=>new Dictionary<string,object>{["CleanUpDerailedTrainsRule.delay"]=60},
            "ConsistDataHandler"=>new Dictionary<string,object>{["xpos"]=50,["ypos"]=100,["xsize"]=240,["ysize"]=200},
            _=>new Dictionary<string,object>(),
        };
        return JsonSerializer.SerializeToElement(values).EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.Clone(),StringComparer.Ordinal);
    }

    public static CompiledSessionEntry83 Definition(CompiledSessionCatalog83 source,NativeRouteQuickDriveIdentity115 identity)
    {
        var rules=Services.Select((service,index)=>
        {
            var programs=source.Programs.Where(p=>p.ScriptClass==service.ClassName&&p.LibrarySha256==service.LibrarySha256).ToArray();
            if(programs.Length!=1||programs[0].ContentSha256.Length!=64)
                throw new InvalidDataException("Original native default class program is absent or ambiguous: "+service.ClassName);
            var program=programs[0];
            return new CompiledSessionRuleDescriptor83{RuleIndex=index,NativeManagerIndex=index,ScriptClass=service.ClassName,
                ResolvedScriptAsset=service.Kuid,LibrarySha256=service.LibrarySha256,LibraryScript=program.LibraryScript,
                ProgramKey=program.ProgramKey,ProgramSha256=program.ContentSha256,IsRoot=true,
                Properties=Properties(service.ClassName),MethodCount=program.Methods.Count,InstructionCount=program.InstructionCount};
        }).ToList();
        string content=Hash(new{identity,rules});
        return new CompiledSessionEntry83{SessionId=identity.RuntimeId,Kuid="",Name="Quick Drive",Route=identity.MapId,
            RouteKuid=identity.RouteKuid,SourceSha256=identity.NativeDefaultsSha256,DataSha256=identity.Hash,
            DataPath="",RuleCount=5,CompiledRules=5,Roots=[0,1,2,3,4],Classes=Services.Select(s=>s.ClassName).ToList(),
            ProgramRefs=rules.Select(r=>r.ProgramKey!).ToList(),Rules=rules,ContentSha256=content};
    }

    /// <summary>A detached runtime catalogue extends immutable installed class
    /// programs with this one generated definition. The original catalogue file
    /// and its twelve installed-profile identities remain unchanged. The derived
    /// hash pins route/default/program identity in all existing typed save owners.</summary>
    public static CompiledSessionCatalog83 Attach(CompiledSessionCatalog83 source,NativeRouteQuickDriveIdentity115 identity)
    {
        source.ValidateOrThrow();var entry=Definition(source,identity);
        if(source.SessionMap.ContainsKey(entry.SessionId))throw new InvalidDataException("Route defaults are already attached.");
        var coverage=JsonSerializer.SerializeToNode(source.Coverage,CompiledSessionCatalog83.JsonOptions)!.AsObject();
        coverage["sessionCount"]=source.Sessions.Count+1;
        coverage["ruleCount"]=source.Coverage.RuleCount+5;
        coverage["declaredRuleCount"]=source.Coverage.DeclaredRuleCount+5;
        coverage["compiledRules"]=source.Coverage.CompiledRules+5;
        coverage["sessionsFullyCompiled"]=source.Coverage.SessionsFullyCompiled+1;
        coverage["contentSha256"]=Hash(new{source=source.Coverage.ContentSha256,generated=entry.ContentSha256});
        var derived=new CompiledSessionCatalog83{Schema=source.Schema,Source=source.Source,
            Coverage=coverage.Deserialize<CompiledSessionCoverage83>(CompiledSessionCatalog83.JsonOptions)!,
            Programs=source.Programs,BlockedPrograms=source.BlockedPrograms,Sessions=source.Sessions.Concat([entry]).ToList(),
            ContentSha256=Hash(new{source=source.ContentSha256,generated=entry.ContentSha256,identity})};
        derived.ValidateOrThrow();return derived;
    }
    private static string Hash(object value)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value))).ToLowerInvariant();
}
