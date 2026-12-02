using System.Globalization;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Which backend owns signal bodies. Default OFF keeps the reference
/// backend in charge; the compiled path is only entered through an explicit
/// runtime mode and never silently.</summary>
public enum CompiledSignalMode83 { Off, Verify, Own }

/// <summary>One compiled decision for one signal, with the exact source label it
/// reproduces and an explicit unsupported reason when the ported branch set does
/// not cover the signal's actual search result.</summary>
public readonly record struct CompiledSignalDecision83(bool Supported,int State,string? Reason,string? Unsupported)
{
    public static CompiledSignalDecision83 UnsupportedBy(string reason)=>new(false,-1,null,reason);
    public static CompiledSignalDecision83 Of(int state,string reason)=>new(true,state,reason,null);

    /// <summary>The reference's PerformLogic threw on this frame (its junction peer had
    /// no canonical source target): the signal keeps its previous aspect. The compiled
    /// body returns exactly that outcome instead of inventing a decision.</summary>
    public static CompiledSignalDecision83 PreviousByReferenceError(int state,string? reason)
        =>new(true,state,reason,null){ReferenceKeepPrevious=true};

    /// <summary>The reference's PerformLogic threw on this frame (its junction peer had
    /// no canonical source target): the signal keeps its previous aspect.</summary>
    public bool ReferenceKeepPrevious {get;init;}
}

/// <summary>Typed effects one ported body produced (owner 6). Applied only in own
/// mode after the whole batch preflights; verify mode compares decisions only.</summary>
internal sealed class CompiledSignalEffects83
{
    public string? HintKey;
    public string? HintKind;
    public string? JunctionKey;
    public int HintWrites;
    public int JunctionWrites;
}

/// <summary>Counters for the compiled signal path. These are the only evidence
/// that a body really ran; every refusal is attributed by reason.</summary>
public sealed class CompiledSignalCounters83
{
    public long Frames;
    public long Bodies;
    public long BodiesUnsupported;
    public long QueriesBegin;
    public long QueriesNext;
    public long VerifySkipped;
    public long ApproachCalls;
    public long ApproachObjects;
    public long ApproachFound;
    public long ApproachVehicles;
    public long ApproachExhausted;
    public long ApproachSignalLimit;
    public long ApproachDistanceLimit;
    public long CascadeCalls;
    public long CascadeJunction;
    public long CascadeApproaching;
    public long CascadeIdle;
    public long MatchesStateOnly;
    public long TrainsSeen;
    public long VehiclesSeen;
    public long WalkVehicles;
    public long BindCount;
    public long LastDecided;
    public long MinDecided=long.MaxValue;
    public long ReferenceVmErrors;
    public readonly List<string> VmErrorSamples=new();
    public readonly Dictionary<string,long> JunctionTargetFailures=new(StringComparer.Ordinal);
    public long ReferenceErrorReplicas;
    public int HostSerial;
    public int PublishHostSerial;
    public int FinalStatesCount;
    public int FinalStatesDecided;
    public long StaleSidecarSignalFrames;
    public long AllocBytesSignalBatch;
    public int GcGen0SignalBatch;
    public int GcGen1SignalBatch;
    public int GcGen2SignalBatch;
    public double GcPauseMsSignalBatch;
    public double GcPauseMsSignalBatchMax;
    public long AllocBytesSignalBatchMax;
    public long AllocBytesOwnThreadBatch;
    public long AllocBytesOwnThreadBatchMax;
    public long AllocBytesDecidePass;
    public long AllocBytesCommitPass;
    public long AllocBytesDecideCalls;
    public long AllocBytesApproachCalls;
    public long DecideCallCount;
    public long ApproachCallCount;
    public readonly List<string> SidecarTrace=new();
    public readonly Dictionary<int,string> WalkClass=new();
    public readonly Dictionary<int,string> ApproachFacing=new();
    public long LampLitMatches;
    public long LampLitMismatches;
    public long LampColourMatches;
    public long LampColourMismatches;
    public long LampColourUnknown;
    public long NativeLampEnabledMatches;
    public long NativeLampEnabledMismatches;
    public long SearchDirMismatch;
    public readonly Dictionary<string,long> MismatchFamilies=new(StringComparer.Ordinal);
    public readonly Dictionary<string,long> MismatchBySignal=new(StringComparer.Ordinal);
    public readonly Dictionary<string,long> Branches=new(StringComparer.Ordinal);
    /// <summary>Wall-clock of the typed Begin/Next owners for the compiled bodies.</summary>
    public double BeginMs;
    public double NextMs;
    public long QueriesFacing;
    public long Observations;
    public long DirtyWrites;
    public long EffectsApplied;
    public long Compared;
    public long ReferenceUndecided;
    public long Matches;
    public long Mismatches;
    // Own-mode scheduler/publication counters.
    public long OwnRefreshes;
    public long OwnEligibleClean;
    public long OwnEligibleDirty;
    public long OwnDirtyClears;
    public long OwnPendingApplied;
    public long OwnJitterDraws;
    public long OwnSurvivingDirtyWrites;
    public long OwnPublications;
    public long OwnRefusals;
    /// <summary>Wall-clock the compiled bodies themselves cost, summed over frames.</summary>
    public double BodyMs;
    /// <summary>The reference backend's own reported signal-batch time for the same
    /// frames (GslHost.LastNativeSignalBatchMs), summed.</summary>
    public double ReferenceMs;
    /// <summary>Refresh bodies the reference actually performed over those frames.</summary>
    public long ReferenceRefreshes;
    public readonly Dictionary<string,long> Fallbacks=new(StringComparer.Ordinal);
    public readonly List<string> MismatchDetails=new();

    public void Branch(string reason){Branches.TryGetValue(reason,out long n);Branches[reason]=n+1;}

    private readonly Dictionary<string,string?[]> finishBranchNames83=new(StringComparer.Ordinal);
    /// <summary>Branch counter for the Finish reason/state pair without allocating a new
    /// key string for every body every frame (the pair set is small and fixed).</summary>
    public void BranchFinish(string reason,int state)
    {
        if(!finishBranchNames83.TryGetValue(reason,out string?[]? names))
        {
            names=new string?[17];finishBranchNames83[reason]=names;
        }
        int slot=state+1;
        if(slot<0||slot>=names.Length)
        {
            Branch("finish:"+reason+(state==-1?"":":"+state.ToString()));
            return;
        }
        names[slot]??="finish:"+reason+(state==-1?"":":"+state.ToString());
        Branch(names[slot]!);
    }

    public void Fallback(string reason)
    {
        BodiesUnsupported++;
        Fallbacks.TryGetValue(reason,out long n);
        Fallbacks[reason]=n+1;
    }

    public Dictionary<string,object?> ToJson()=>new()
    {
        ["frames"]=Frames,["bodies"]=Bodies,["bodiesUnsupported"]=BodiesUnsupported,
        ["queriesBegin"]=QueriesBegin,["queriesNext"]=QueriesNext,["queriesFacing"]=QueriesFacing,
        ["verifySkipped"]=VerifySkipped,["beginMs"]=Math.Round(BeginMs,3),["nextMs"]=Math.Round(NextMs,3),
        ["approachCalls"]=ApproachCalls,["approachObjects"]=ApproachObjects,["approachFound"]=ApproachFound,
        ["approachVehicles"]=ApproachVehicles,["approachExhausted"]=ApproachExhausted,
        ["approachSignalLimit"]=ApproachSignalLimit,["approachDistanceLimit"]=ApproachDistanceLimit,
        ["cascadeCalls"]=CascadeCalls,["cascadeJunction"]=CascadeJunction,
        ["cascadeApproaching"]=CascadeApproaching,["cascadeIdle"]=CascadeIdle,
        ["matchesStateOnly"]=MatchesStateOnly,
        ["trainsSeen"]=TrainsSeen,["vehiclesSeen"]=VehiclesSeen,["walkVehicles"]=WalkVehicles,
        ["bindCount"]=BindCount,["lastDecided"]=LastDecided,
        ["referenceVmErrors"]=ReferenceVmErrors,["vmErrorSamples"]=VmErrorSamples,
        ["junctionTargetFailures"]=JunctionTargetFailures,
        ["referenceErrorReplicas"]=ReferenceErrorReplicas,
        ["hostSerial"]=HostSerial,["publishHostSerial"]=PublishHostSerial,
        ["staleSidecarSignalFrames"]=StaleSidecarSignalFrames,
        ["allocBytesSignalBatch"]=AllocBytesSignalBatch,
        ["gcGen0SignalBatch"]=GcGen0SignalBatch,["gcGen1SignalBatch"]=GcGen1SignalBatch,
        ["gcGen2SignalBatch"]=GcGen2SignalBatch,
        ["gcPauseMsSignalBatch"]=Math.Round(GcPauseMsSignalBatch,3),
        ["gcPauseMsSignalBatchMax"]=Math.Round(GcPauseMsSignalBatchMax,3),
        ["allocBytesSignalBatchMax"]=AllocBytesSignalBatchMax,
        ["allocBytesOwnThreadBatch"]=AllocBytesOwnThreadBatch,
        ["allocBytesOwnThreadBatchMax"]=AllocBytesOwnThreadBatchMax,
        ["allocBytesDecidePass"]=AllocBytesDecidePass,
        ["allocBytesCommitPass"]=AllocBytesCommitPass,
        ["allocBytesDecideCalls"]=AllocBytesDecideCalls,
        ["allocBytesApproachCalls"]=AllocBytesApproachCalls,
        ["decideCallCount"]=DecideCallCount,
        ["approachCallCount"]=ApproachCallCount,
        ["sessionOpenCount"]=CompiledSignalRuntime83.worldRefForCounters83?.SessionOpenCount83??0,
        ["allocBytesQueryEnvironment"]=CompiledSignalRuntime83.worldRefForCounters83?.AllocBytesQueryEnvironment83??0,
        ["allocBytesSessionIterator"]=CompiledSignalRuntime83.worldRefForCounters83?.AllocBytesSessionIterator83??0,
        ["sidecarTrace"]=SidecarTrace,["walkClass"]=WalkClass,
        ["approachFacing"]=ApproachFacing,
        ["finalStatesCount"]=FinalStatesCount,["finalStatesDecided"]=FinalStatesDecided,
        ["lampLitMatches"]=LampLitMatches,["lampLitMismatches"]=LampLitMismatches,
        ["lampColourMatches"]=LampColourMatches,["lampColourMismatches"]=LampColourMismatches,
        ["lampColourUnknown"]=LampColourUnknown,
        ["nativeLampEnabledMatches"]=NativeLampEnabledMatches,
        ["nativeLampEnabledMismatches"]=NativeLampEnabledMismatches,
        ["minDecided"]=MinDecided==long.MaxValue?0:MinDecided,
        ["searchDirMismatch"]=SearchDirMismatch,["mismatchFamilies"]=MismatchFamilies,
        ["mismatchBySignal"]=MismatchBySignal,["branches"]=Branches,
        ["observations"]=Observations,["dirtyWrites"]=DirtyWrites,["effectsApplied"]=EffectsApplied,
        ["compared"]=Compared,["referenceUndecided"]=ReferenceUndecided,["matches"]=Matches,["mismatches"]=Mismatches,
        ["ownRefreshes"]=OwnRefreshes,["ownEligibleClean"]=OwnEligibleClean,["ownEligibleDirty"]=OwnEligibleDirty,
        ["ownDirtyClears"]=OwnDirtyClears,["ownPendingApplied"]=OwnPendingApplied,["ownJitterDraws"]=OwnJitterDraws,
        ["ownSurvivingDirtyWrites"]=OwnSurvivingDirtyWrites,["ownPublications"]=OwnPublications,
        ["ownRefusals"]=OwnRefusals,
        ["bodyMs"]=Math.Round(BodyMs,3),["referenceMs"]=Math.Round(ReferenceMs,3),
        ["referenceRefreshes"]=ReferenceRefreshes,
        ["fallbacks"]=Fallbacks,["mismatchDetails"]=MismatchDetails,
    };
}

/// <summary>Typed original signal config soup for one asset KUID.
///
/// <para>Two source families are admitted, exactly as the reference host does:
/// scripted signals (<c>vm/engine_bridge/signal_configs.json</c> rawConfig through
/// the same scalar-tag rule as <c>script_assets.to_soup(..., scalar_tags=True)</c>)
/// and the original default MOSignal population (the pinned
/// <c>backend/default-signal-admission83-v2.json</c> originalConfig the reference
/// ScriptAssets catalogue admits at runtime).</para>
///
/// <para>The class exposes only what <c>Signal::Init</c>, <c>CanDisplayStateEx</c> and
/// the lamp publication read. Nothing here interprets an aspect; an unknown KUID
/// stays unconfigured (a counted refusal, never a guessed default).</para>
internal sealed class CompiledSignalConfig83
{
    public required string Kuid { get; init; }
    public required bool Scripted { get; init; }
    public required bool DefaultAdmission { get; init; }
    /// <summary><c>GetNamedTagAsFloat("overlap")</c> before the Init clamp.</summary>
    public required float OverlapTag { get; init; }
    public required bool OverlapTC { get; init; }
    public required bool DoubleBlocking { get; init; }
    public required bool AlwaysControlled { get; init; }
    public required bool OldStyle3Aspect { get; init; }
    /// <summary>Named <c>signals</c> soups with at least one member: exactly the set
    /// <c>CanDisplayStateEx</c> admits for a non-old-style asset.</summary>
    public required IReadOnlySet<string> DisplayableStates { get; init; }
    /// <summary>States the asset's authored lamp rows name (even when the colour
    /// name is unresolved).</summary>
    public required IReadOnlySet<int> LampStates { get; init; }
    /// <summary>Resolved first lamp colour per state.</summary>
    public required IReadOnlyDictionary<int,Vector3> LampColours { get; init; }

    public bool CanDisplay(int state)
        => OldStyle3Aspect
            ? state is 0 or 4 or 8
            : DisplayableStates.Contains(state.ToString(CultureInfo.InvariantCulture));

    /// <summary><c>lamp_colour(config, state)</c>: null when the config names no row
    /// for the state; UNKNOWN_COLOUR [0.95,0.95,0.88] when a row exists but its
    /// colour is unresolved.</summary>
    public Vector3? LampColour(int state)
    {
        if(!LampStates.Contains(state))return null;
        return LampColours.TryGetValue(state,out Vector3 colour)
            ? colour : new Vector3(0.95f,0.95f,0.88f);
    }

    /// <summary>Signal::Init: baseOverlap = config overlap, then the source clamp
    /// "if (baseOverlap &lt; 25) baseOverlap = 25"; overlap starts equal to it.</summary>
    public float BaseOverlap => OverlapTag < 25f ? 25f : OverlapTag;

    /// <summary>Route-loop signals are pinned by the reference host before Init
    /// (`gsl_host.pin_signal_properties`, gsl_host.py:135-156): the asset
    /// session-rules soup supplies <c>overlap=25</c>, <c>always-controlled=1</c>,
    /// <c>overlap-track-circuited=0</c>, <c>double-blocking=0</c> for every shipped
    /// route signal regardless of the asset config. The default-admission population
    /// is not pinned and keeps the original config's absent-tag defaults.</summary>
    /// <summary>A/B: TRAINZLAB_COMPILED_SIGNAL_AC=0 drops the pinned
    /// always-controlled flag (everything else stays pinned).</summary>
    public static bool PinnedAlwaysControlled83
        =>!string.Equals(Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_AC"),
            "0",StringComparison.Ordinal);

    public CompiledSignalConfig83 PinnedRouteStatics()
        =>new()
        {
            Kuid=Kuid,Scripted=Scripted,DefaultAdmission=DefaultAdmission,
            OverlapTag=25f,OverlapTC=false,DoubleBlocking=false,
            AlwaysControlled=PinnedAlwaysControlled83,
            OldStyle3Aspect=OldStyle3Aspect,
            DisplayableStates=DisplayableStates,LampStates=LampStates,LampColours=LampColours,
        };
}

/// <summary>Typed config population for the compiled owners. Built once at host
/// start from the two pinned source documents.</summary>
internal sealed class CompiledSignalConfigSet83
{
    public required IReadOnlyDictionary<string,CompiledSignalConfig83> ByKuid { get; init; }
    public required int ScriptedCount { get; init; }
    public required int DefaultCount { get; init; }
    public IReadOnlySet<string> FreshDefaults98 { get; init; } = new HashSet<string>(StringComparer.Ordinal);
}

/// <summary>Loads the typed signal config soups. Read-only offline data: no VM,
/// no JSON-RPC, no gameplay execution.</summary>
internal static class CompiledSignalConfigLoader83
{
    public static CompiledSignalConfigSet83 Load(string bridgeDir, string mapDir,
        TrainzLab.Assets.SceneAssets? sceneAssets = null)
    {
        var byKuid=new Dictionary<string,CompiledSignalConfig83>(StringComparer.OrdinalIgnoreCase);
        int scripted=0,defaulted=0;
        string map=Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDir));
        string configsPath=map is NativeRouteContent111.BlackForest or NativeRouteContent111.Rosworth?Path.Combine(mapDir,"signal_configs.json"):Path.Combine(bridgeDir,"signal_configs.json");
        var scriptedFiles = new List<string> { configsPath };
        var defaultFiles = new List<string>();
        var freshDefaults = new HashSet<string>(StringComparer.Ordinal);
        string? freshDefaultPath = null;
#if TRAINZLAB_SURVEYOR_90S1
        string trackObjectRoot = Path.GetFullPath(Path.Combine(mapDir, "..", ".."));
        var (catalogue, _) = InstalledTrackObjects98.CatalogueContext(trackObjectRoot);
        string shared = Path.Combine(catalogue, InstalledTrackObjects98.DirectoryName);
        scriptedFiles.Add(Path.Combine(shared, "signal-configs.json"));
        defaultFiles.Add(Path.Combine(shared, "signal-defaults.json"));
        freshDefaultPath = Path.Combine(catalogue, InstalledTrackObjects98.SignalDirectoryName, "signal-defaults.json");
        defaultFiles.Add(freshDefaultPath);
#endif
        foreach (string config in scriptedFiles.Where(File.Exists))
        {
            using var document=JsonDocument.Parse(File.ReadAllBytes(config));
            var root=document.RootElement;
            if(!root.TryGetProperty("assets",out var assets)||assets.ValueKind!=JsonValueKind.Object)
                throw new InvalidDataException("Signal configs document has no asset table.");
            var coronas=new Dictionary<string,Vector3>(StringComparer.OrdinalIgnoreCase);
            if(root.TryGetProperty("corona_colours",out var coronaTable)&&coronaTable.ValueKind==JsonValueKind.Object)
                foreach(var entry in coronaTable.EnumerateObject())
                    if(TryColour(entry.Value,out Vector3 colour))coronas[entry.Name]=colour;
            foreach(var entry in assets.EnumerateObject())
            {
                if(byKuid.ContainsKey(entry.Name)||entry.Value.ValueKind!=JsonValueKind.Object)continue;
                if(!entry.Value.TryGetProperty("rawConfig",out var raw)||raw.ValueKind!=JsonValueKind.Object)
                    continue;
                var lamps=new Dictionary<int,Vector3>();
                var lampStates=new HashSet<int>();
                if(entry.Value.TryGetProperty("signals",out var signals)&&signals.ValueKind==JsonValueKind.Array)
                    foreach(var row in signals.EnumerateArray())
                    {
                        if(row.ValueKind!=JsonValueKind.Object||
                            !row.TryGetProperty("state",out var stateValue)||stateValue.ValueKind!=JsonValueKind.Number)
                            continue;
                        int state=stateValue.GetInt32();
                        if(!row.TryGetProperty("lamps",out var array)||array.ValueKind!=JsonValueKind.Array||array.GetArrayLength()==0)
                            continue;
                        lampStates.Add(state);
                        var first=array[0];
                        if(first.ValueKind!=JsonValueKind.Object)continue;
                        if(!first.TryGetProperty("colour",out var colour))continue;
                        if(TryColour(colour,out Vector3 rgb,coronas))lamps[state]=rgb;
                    }
                byKuid[entry.Name]=Parse(entry.Name,raw,true,false,lampStates,lamps);
                scripted++;
            }
        }
        string manifestPath=Path.GetFullPath(Path.Combine(mapDir,"..","..","backend",
            NativeRouteContent111.SignalFile(Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDir)))));
        defaultFiles.Insert(0, manifestPath);
        foreach (string defaults in defaultFiles.Where(File.Exists))
        {
            using var document=JsonDocument.Parse(File.ReadAllBytes(defaults));
            if(document.RootElement.TryGetProperty("assets",out var assets)&&assets.ValueKind==JsonValueKind.Object)
                foreach(var entry in assets.EnumerateObject())
                {
                    if(entry.Value.ValueKind!=JsonValueKind.Object||
                        !entry.Value.TryGetProperty("originalConfig",out var config)||
                        config.ValueKind!=JsonValueKind.Object)
                        continue;
                    if(byKuid.ContainsKey(entry.Name))continue;
                    if (defaults == freshDefaultPath)
                    {
                        var handler = entry.Value.GetProperty("scriptDefault");
                        var selector = entry.Value.GetProperty("selector");
                        if (config.GetProperty("kind").GetString() != "mosignal" ||
                            config.TryGetProperty("script", out _) || config.TryGetProperty("class", out _) ||
                            entry.Value.GetProperty("nativeSpecType").GetString() != "MOSignalSpec" ||
                            selector.GetProperty("entry").GetString() != "0x367d04" ||
                            selector.GetProperty("virtualOffset").GetString() != "0x18" ||
                            handler.GetProperty("library").GetString() != "signal.gsl" ||
                            handler.GetProperty("className").GetString() != "Signal" ||
                            handler.GetProperty("libId").GetString() != "50538d7025ecad98" ||
                            handler.GetProperty("compiledSha256").GetString() !=
                                "240361e544666d222e7696e5157d0ce457c8349e5ae2115b14e827896090d166")
                            throw new InvalidDataException("Fresh signal handler differs from the original selector: " + entry.Name);
                        freshDefaults.Add(entry.Name);
                    }
                    byKuid[entry.Name]=Parse(entry.Name,config,false,true,
                        new HashSet<int>(),new Dictionary<int,Vector3>());
                    defaulted++;
                }
        }
#if TRAINZLAB_SURVEYOR_90S1
        if (sceneAssets is not null)
            foreach (var (key, entry) in sceneAssets.LocalAddons98.Trackside)
            {
                if (entry.LocalSignal98 is not { } localSignal) continue;
                string kuid = Surveyor.ManagedS1.SurveyorTrackside97.Wire(key);
                if (byKuid.TryAdd(kuid, Parse(kuid, localSignal.Config, false, true,
                    new HashSet<int>(), new Dictionary<int, Vector3>())))
                {
                    freshDefaults.Add(kuid);
                    defaulted++;
                }
            }
#endif
        if(byKuid.Count==0)throw new InvalidDataException("No original signal config soup is admitted.");
        return new CompiledSignalConfigSet83{ByKuid=byKuid,ScriptedCount=scripted,DefaultCount=defaulted,
            FreshDefaults98=freshDefaults};
    }

    private static CompiledSignalConfig83 Parse(string kuid,JsonElement soup,bool scripted,
        bool defaultAdmission,IReadOnlySet<int> lampStates,IReadOnlyDictionary<int,Vector3> lamps)
    {
        string[] displayable=Array.Empty<string>();
        var signalsOfState=0;
        if(TryTag(soup,"signals",out var signals)&&signals.ValueKind==JsonValueKind.Object)
        {
            var states=new List<string>();
            foreach(var state in signals.EnumerateObject())
            {
                signalsOfState++;
                if(!int.TryParse(state.Name,NumberStyles.Integer,CultureInfo.InvariantCulture,out _))
                    continue;
                if(state.Value.ValueKind!=JsonValueKind.Object)continue;
                if(state.Value.EnumerateObject().Any())states.Add(state.Name);
            }
            displayable=states.ToArray();
        }
        return new CompiledSignalConfig83
        {
            Kuid=kuid,
            Scripted=scripted,
            DefaultAdmission=defaultAdmission,
            OverlapTag=TagFloat(soup,"overlap"),
            OverlapTC=TagBool(soup,"overlap-track-circuited"),
            DoubleBlocking=TagBool(soup,"double-blocking"),
            AlwaysControlled=TagBool(soup,"always-controlled"),
            OldStyle3Aspect=signalsOfState==0,
            DisplayableStates=displayable.ToHashSet(StringComparer.Ordinal),
            LampStates=lampStates,
            LampColours=lamps,
        };
    }

    private static bool TryTag(JsonElement soup,string name,out JsonElement value)
    {
        foreach(var tag in soup.EnumerateObject())
            if(string.Equals(tag.Name,name,StringComparison.OrdinalIgnoreCase))
            {
                value=tag.Value;
                return true;
            }
        value=default;
        return false;
    }

    /// <summary><c>to_soup(..., scalar_tags=True)</c>: a one-element array is the
    /// scalar its element represents; longer arrays stay arrays.</summary>
    private static JsonElement Scalar(JsonElement value)
        => value.ValueKind==JsonValueKind.Array&&value.GetArrayLength()==1?value[0]:value;

    private static float TagFloat(JsonElement soup,string name)
    {
        if(!TryTag(soup,name,out var raw))return 0f;
        var value=Scalar(raw);
        return value.ValueKind switch
        {
            JsonValueKind.Number=>value.GetSingle(),
            JsonValueKind.True=>1f,
            JsonValueKind.False=>0f,
            _=>0f,
        };
    }

    private static bool TagBool(JsonElement soup,string name)
    {
        if(!TryTag(soup,name,out var raw))return false;
        var value=Scalar(raw);
        return value.ValueKind switch
        {
            JsonValueKind.True=>true,
            JsonValueKind.False=>false,
            JsonValueKind.Number=>value.GetDouble()!=0d,
            JsonValueKind.String=>value.GetString() is {Length:>0},
            _=>false,
        };
    }

    private static bool TryColour(JsonElement value,out Vector3 colour,
        IReadOnlyDictionary<string,Vector3>? coronas=null)
    {
        colour=default;
        if(value.ValueKind==JsonValueKind.String)
        {
            string? name=value.GetString();
            if(name is not null&&coronas is not null&&coronas.TryGetValue(name,out colour))
                return true;
            return false;
        }
        if(value.ValueKind!=JsonValueKind.Array||value.GetArrayLength()<3)return false;
        colour=new Vector3(value[0].GetSingle(),value[1].GetSingle(),value[2].GetSingle());
        return true;
    }
}

/// <summary>One registered signal's typed runtime state: config soup, per-object
/// class statics (the reference VM stores GSL statics in the object's own members),
/// retained schedule words, dirty word and the published aspect view.</summary>
internal sealed class CompiledSignalSlot83
{
    public required int Index { get; init; }
    public required GslSignalInfo Info { get; init; }
    public CompiledSignalConfig83? Config { get; set; }
    public NativeSignalScheduler83.Schedule Schedule { get; } = new();
    public uint DirtyWord;
    public int CurrentState;
    public bool Decided;
    public string? Reason;
    public bool Lit;
    public Vector3 Colour;
    public bool? NativeLampEnabled;
    /// <summary>Per-object reference data flags. The reference host initialises
    /// is_home/is_distant/is_repeater false for every admitted signal and no
    /// src/ScriptVm path sets them true; the compiled owner keeps the fields so the
    /// decoded branch structure is explicit instead of folded away.</summary>
    public bool IsHome;
    public bool IsRepeater;
    public bool FoundIsDistant;
    /// <summary>The reference host's own search-limit store on the object. No
    /// reference producer sets it; own mode reads the same store, it does not invent
    /// markers.</summary>
    public bool SearchLimit;
    // Effects stores (reference object data: autopilot_hint / autopilot_junction).
    public string? HintKey;
    public string? HintKind;
    public string? JunctionKey;
    /// <summary>build97-fix5: the last decision and everything it read (SignalDecisionMemo97f5).</summary>
    internal object? Memo97f5;
    public bool HasSource => Info.RecordIds.Count>0;
}

/// <summary>Typed read-only cursor over the existing native query owners. The compiled
/// equivalent of GSTrackSearch: Begin/SearchNextObject/GetObject/GetDistance/
/// GetFacingRelativeToSearchDirection/SearchNext, with no JSON and no Python.
/// Every operation is counted and every refusal keeps the owner's own message.</summary>
internal sealed class CompiledSignalQuery83
{
    private readonly TrainSim world;
    private readonly CompiledSignalCounters83 counters;
    private TrainSim.SignalQuerySession83? session;
    private TrainSim.ReferenceWalkSession83? walkSession;
    private int directionSign=1;
    private bool forcedReverse;

    public CompiledSignalQuery83(TrainSim world,CompiledSignalCounters83 counters)
    {
        this.world=world;
        this.counters=counters;
    }

    public string? Unsupported {get;private set;}
    public QueryPeer? Current {get;private set;}

    /// <summary>Open the reference-law walk from the signal's own placed pose.</summary>
    public bool OpenReferenceWalk(int edge,float t,int facing)
    {
        long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            counters.QueriesBegin++;
            directionSign=facing>=0?1:-1;
            session=null;
            walkSession=world.JoinReferenceWalk83(edge,t,facing);
            Current=null;
            Unsupported=walkSession.Error;
            return walkSession.Error is null;
        }
        catch(Exception e)when(e is not OutOfMemoryException)
        {
            Unsupported="walk:"+e.GetType().Name+":"+e.Message;
            return false;
        }
        finally
        {
            counters.BeginMs+=System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        }
    }

    public bool Open(string sourceKey,int sign,int mode)
    {
        long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            counters.QueriesBegin++;
            directionSign=sign;
            forcedReverse=false;
            walkSession=null;
            session=world.JoinSignalQuerySession83(sourceKey,sign,mode);
            Current=null;
            Unsupported=null;
            return true;
        }
        catch(Exception e)when(e is not OutOfMemoryException)
        {
            Unsupported="begin:"+e.GetType().Name+":"+e.Message;
            return false;
        }
        finally
        {
            counters.BeginMs+=System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        }
    }

    /// <summary>Open the runtime transport walk (native iterator + registry origin)
    /// with the source call-site forward boolean.</summary>
    public bool OpenNative(string sourceKey,bool forward,int directionSign)
    {
        long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            counters.QueriesBegin++;
            this.directionSign=directionSign;
            walkSession=null;
            session=world.JoinNativeSignalQuery83(sourceKey,forward,directionSign);
            Current=null;
            Unsupported=null;
            return true;
        }
        catch(Exception e)when(e is not OutOfMemoryException)
        {
            Unsupported="transport:"+e.GetType().Name+":"+e.Message;
            return false;
        }
        finally
        {
            counters.BeginMs+=System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        }
    }

    /// <summary>The transport begin result (origin edge/word/flip/direction).</summary>
    public string? OriginDescription => session?.OriginDescription;

    /// <summary><c>SearchNextObject()</c>: one iterator step of the read-only search.</summary>
    public bool Next()
    {
        if(walkSession is{} walk)
        {
            long walkStamp=System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                counters.QueriesNext++;
                if(!walk.Next()){Current=null;return false;}
                if(walk.Exhausted){Current=null;return false;}
                Current=walk.Found&&walk.Peer is{} walked?QueryPeer.From(walked):null;
                return true;
            }
            finally
            {
                counters.NextMs+=System.Diagnostics.Stopwatch.GetElapsedTime(walkStamp).TotalMilliseconds;
            }
        }
        if(session is null){Unsupported="next:no-cursor";return false;}
        long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            counters.QueriesNext++;
            if(!session.Next())
            {
                Unsupported=session.Error??"next:refused";
                Current=null;
                return false;
            }
            if(session.Exhausted){Current=null;return false;}
            Current=session.Found&&session.Peer is{} peer?QueryPeer.From(peer):null;
            return true;
        }
        finally
        {
            counters.NextMs+=System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        }
    }

    public QueryPeer? Object => Current;
    public float Distance => walkSession?.Distance??session?.Distance??0f;
    /// <summary>The reference host's search direction for this walk: the signal's
    /// own placed facing sign (trackhost.py:439-440). It is independent of the native
    /// direction boolean, exactly as the reference keeps them independent.</summary>
    public int SearchDirection => directionSign;

    /// <summary><c>GetFacingRelativeToSearchDirection()</c>.</summary>
    public bool Facing()
    {
        if(session is null)return false;
        long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            counters.QueriesFacing++;
            if(session.Facing())return true;
            if(session.Error is{} refusal)Unsupported=refusal;
            return false;
        }
        finally
        {
            counters.NextMs+=System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        }
    }

    /// <summary><c>SearchNext()</c> (gstracksearch.gsl entry 2): advance until a
    /// non-null MapObject is returned; null when the search is exhausted.</summary>
    public QueryPeer? SearchNext()
    {
        while(Next())
            if(Current is{} peer)return peer;
        return null;
    }

    /// <summary>True when the last <see cref="Next"/> call reached the native
    /// iterator's null selection (normal end of search, not a refusal).</summary>
    public bool Exhausted => walkSession?.Exhausted??session?.Exhausted??true;
}
/// <summary>Classification-only peer view the compiled body dispatches on; the
/// same kind/gsClass/flags the live query peer carries.</summary>
internal readonly record struct QueryPeer(string Key,string Kind,string? GsClass,ulong Flags)
{
    public bool IsVehicle => Kind=="vehicle";
    public bool IsJunction => Kind=="junction";
    public bool IsSignal => GsClass=="Signal";
    public bool IsTracksideClass => GsClass is "Trackside" or "TrackMark" or "Trigger";
    public bool IsSceneryWithTrack => !IsVehicle&&!IsJunction&&!IsSignal&&!IsTracksideClass;
    public static QueryPeer From(TrainSim.QueryPeer83 peer)
        =>new(peer.key,peer.kind,peer.gsClass,peer.flags);
}

/// <summary>The compiled port of <c>Signal::PerformLogic</c> (signal.gsl entry 20) â†’
/// <c>DetermineUpdatedState</c> (entry 18), including the decoded helper bodies
/// (entries 13/16/17) and the entry-14 displayable-state law.
///
/// <para>Everything the body reads comes from typed read-only owners: the native
/// query cursor, the typed config soup (owner 2), the typed junction direction
/// (owner 3), the search-relative train velocity (owner 4) and the reference host's
/// own search-limit store (owner 5). Every branch that cannot be decided is an
/// explicit counted refusal, never a guessed aspect.</para>
/// </summary>
internal sealed class CompiledSignalBody83
{
    private readonly CompiledSignalCounters83 counters;
    private CompiledSignalQuery83 main=null!;
    // build97-fix5: junction direction reads are recorded for the exact decision reuse.
    private int JunctionDirection97f5(string key)
    {
        int direction=World.PeekSignalJunctionDirectionByKey83(key);
        SignalWalkRecorder97f5.Current?.Junctions.Add((key,direction));
        return direction;
    }

    public CompiledSignalBody83(CompiledSignalCounters83 counters)
    {
        this.counters=counters;
    }

    private TrainSim World {get;set;}=null!;
    private GslHost Host {get;set;}=null!;
    private CompiledSignalSlot83 Slot {get;set;}=null!;
    private Func<int,uint> OwnerKind {get;set;}=null!;
    private Func<string,int?> SignalIndexOf {get;set;}=null!;
    private Func<string,int,float> SearchVelocity {get;set;}=null!;
    private Func<string,int?> SignalFacingOf {get;set;}=null!;
    private Func<string,int?> VehicleTravelOf {get;set;}=null!;
    private CompiledSignalEffects83 Effects {get;set;}=null!;
    private int searchDirectionSign=1;
    private int directionMode;
    private bool walkSawLever,walkSawNode,walkSawSignal,walkSawVehicle;
    private string? walkFirstJunctionKey;
    private bool tracing;
    private int traceStep;
    private int approachTrace;

    public CompiledSignalDecision83 Decide(TrainSim world,GslHost host,CompiledSignalSlot83 slot,
        Func<int,uint> ownerKindOf,Func<string,int?> signalIndexOf,
        Func<string,int,float> velocityOf,Func<string,int?> signalFacingOf,
        Func<string,int?> vehicleTravelOf,out CompiledSignalEffects83 effects)
    {
        long start=GC.GetAllocatedBytesForCurrentThread();
        var decision=DecideCore(world,host,slot,ownerKindOf,signalIndexOf,velocityOf,
            signalFacingOf,vehicleTravelOf,out effects);
        counters.AllocBytesDecideCalls+=GC.GetAllocatedBytesForCurrentThread()-start;
        counters.DecideCallCount++;
        return decision;
    }

    private CompiledSignalDecision83 DecideCore(TrainSim world,GslHost host,CompiledSignalSlot83 slot,
        Func<int,uint> ownerKindOf,Func<string,int?> signalIndexOf,
        Func<string,int,float> searchVelocityOf,Func<string,int?> signalFacingOf,
        Func<string,int?> vehicleTravelOf,out CompiledSignalEffects83 effects)
    {
        effects=new();
        World=world;Host=host;Slot=slot;OwnerKind=ownerKindOf;
        SignalIndexOf=signalIndexOf;SearchVelocity=searchVelocityOf;
        SignalFacingOf=signalFacingOf;VehicleTravelOf=vehicleTravelOf;Effects=effects;
        searchDirectionSign=slot.Info.Facing>=0?1:-1;
        directionMode=CompiledSignalRuntime83.DirectionMode83;
        var config=slot.Config;
        if(config is null)return CompiledSignalDecision83.UnsupportedBy("config:no-source-soup");
        if(!slot.HasSource)return CompiledSignalDecision83.UnsupportedBy("origin:no-source-record");
        main=new CompiledSignalQuery83(world,counters);
        bool walkOpened=CompiledSignalRuntime83.UseReferenceWalk83
            ?main.OpenReferenceWalk(slot.Info.Edge,slot.Info.T,slot.Info.Facing)
            :main.OpenNative(slot.Info.RecordIds[0],true,searchDirectionSign);
        if(!walkOpened)
            return Unsupported(main.Unsupported??"begin:refused");
        if(main.SearchDirection!=searchDirectionSign)counters.SearchDirMismatch++;
        tracing=Host.CompiledSignalTraceEnabled83&&Host.CompiledSignalTraceWanted83(slot.Info.Index);
        approachTrace=0;
        traceStep=0;approachTrace=0;
        if(tracing)
            Host.TraceCompiledSignal83($"sig {slot.Info.Index} kuid={slot.Info.Kuid} "+
                $"origin={slot.Info.RecordIds[0]} dir={main.SearchDirection} "+
                $"cfg={(config.OldStyle3Aspect?"old3":"new")} ac={(AlwaysControlled83(config)?1:0)} "+
                $"db={(config.DoubleBlocking?1:0)} otc={(config.OverlapTC?1:0)} base={config.BaseOverlap:F1} "+
                $"transport={main.OriginDescription}");
        // ---- entry 18 locals, in source order --------------------------------
        QueryPeer? junction=null;                 // local3
        int trainApproaching=-1;                  // local4 (-1/0/1)
        walkSawLever=walkSawNode=walkSawSignal=walkSawVehicle=false;
        walkFirstJunctionKey=null;
        QueryPeer? firstSignal=null;              // local5
        float overlap=config.BaseOverlap;         // static19 (per-object)
        // 0x002E-0x0072: alwaysControlled probes the approaching train once.
        if(AlwaysControlled83(config))
        {
            trainApproaching=FindApproachingTrain(5,16090f) is not null?1:0;
            if(tracing)
                Host.TraceCompiledSignal83($"sig {slot.Info.Index} "+
                    $"frame={Host.NativeSignalBatches} local4={trainApproaching} "+
                    $"ac={(AlwaysControlled83(config)?1:0)} pre");
        }
        while(true)
        {
            // 0x0075: if (!search.SearchNextObject()) goto finalize
            if(!main.Next())
            {
                if(main.Unsupported is{} beginRefusal)return Unsupported(beginRefusal);
                return Finish(-1,"$signal_endofline_lbl",junction,config,effects);
            }
            var current=main.Object;
            if(tracing&&traceStep<200)
            {
                traceStep++;
                if(current is{} traced)
                    Host.TraceCompiledSignal83($"sig {slot.Info.Index} step={traceStep} "+
                        $"{traced.Kind}/{traced.GsClass} key={traced.Key} dist={main.Distance:F2} "+
                        $"facing={(FacingFor(main,traced)?1:0)} state={(traced.IsSignal?((int)OwnerKind(SignalIndexOf(traced.Key)??-1)).ToString():"-")}");
                else
                    Host.TraceCompiledSignal83($"sig {slot.Info.Index} step={traceStep} found=false "+
                        $"dist={main.Distance:F2}");
            }
            if(current is not{} peer)
                continue;                          // 0x0A34: source logs and continues
            if(peer.IsVehicle)
            {
                // 0x008D-0x0111
                if(!slot.IsRepeater)
                {
                    if(config.OverlapTC||(slot.IsHome&&overlap>config.BaseOverlap)||
                        main.Distance>overlap-20f)
                    {
                        counters.Branch("vehicle-busy");
                        effects.HintKey=peer.Key;effects.HintKind="vehicle";
                        return Finish(0,"$signal_nextblockbusy_lbl",junction,config,effects);
                    }
                }
                continue;
            }
            if(CompiledSignalRuntime83.CurrentMode83==CompiledSignalMode83.Verify&&peer.IsJunction&&!World.HasSourceJunctionTarget83(peer.Key))
            {
                counters.JunctionTargetFailures.TryGetValue(peer.Key,out long resolveFailures);
                counters.JunctionTargetFailures[peer.Key]=resolveFailures+1;
            }
            if(CompiledSignalRuntime83.CurrentMode83==CompiledSignalMode83.Verify&&peer.IsJunction&&!World.HasSourceJunctionTarget83(peer.Key))
            {
                // The reference TrackSearch peer resolution throws here
                // ("Query junction has no actual primary."), PerformLogic fails and the
                // signal keeps its previous aspect. Reproduce that outcome exactly.
                counters.ReferenceErrorReplicas++;
                if(tracing)
                    Host.TraceCompiledSignal83($"sig {slot.Info.Index} "+
                        $"frame={Host.NativeSignalBatches} reference-error junction={peer.Key} "+
                        $"state={slot.CurrentState} reason={slot.Reason}");
                return CompiledSignalDecision83.PreviousByReferenceError(
                    slot.CurrentState,slot.Reason);
            }
            if(peer.IsJunction)
            {
                if(peer.Key.StartsWith("junction-lever:",StringComparison.Ordinal))walkSawLever=true;
                else walkSawNode=true;
                walkFirstJunctionKey??=peer.Key;
            }
            string dispatch=CompiledSignalRuntime83.JunctionDispatchMode83;
            bool leverKey=peer.Key.StartsWith("junction-lever:",StringComparison.Ordinal);
            bool junctionBase=dispatch switch
            {
                "class"=>string.Equals(peer.GsClass,"JunctionBase",StringComparison.Ordinal),
                "lever-trackside"=>peer.IsJunction&&!leverKey,
                _=>peer.IsJunction||(peer.Kind=="junction-lever"&&
                    CompiledSignalRuntime83.LeverJunctionMode83==1),
            };
            bool junctionAsTrackside=dispatch switch
            {
                "class"=>string.Equals(peer.GsClass,"Junction",StringComparison.Ordinal),
                "lever-trackside"=>peer.IsJunction&&leverKey,
                _=>false,
            };
            if(junctionBase&&CompiledSignalRuntime83.SkipJunctionIndexes83.Contains(slot.Info.Index))
                junctionBase=false;
            if(junctionBase)
            {
                // 0x0116-0x019E
                if(!slot.IsRepeater)
                {
                    if(junction is null){junction=peer;effects.JunctionKey=peer.Key;}
                    if(trainApproaching==-1)
                    {
                        trainApproaching=FindApproachingTrain(5,16090f) is not null?1:0;
                        if(CompiledSignalRuntime83.Local4ForcedIndexes83.Contains(slot.Info.Index))
                            trainApproaching=1;
                        if(tracing)
                            Host.TraceCompiledSignal83($"sig {slot.Info.Index} "+
                                $"frame={Host.NativeSignalBatches} local4={trainApproaching} "+
                                $"ac={(AlwaysControlled83(config)?1:0)} lazy"+
                                (CompiledSignalRuntime83.Local4ForcedIndexes83.Contains(slot.Info.Index)
                                    ?" forced":""));
                    }
                }
                continue;
            }
            if(peer.IsSignal)
            {
                // 0x01A3-0x0851
                walkSawSignal=true;
                if(!FacingFor(main,peer))
                    continue;                      // 0x01AF: facing false -> continue
                int? actor=SignalIndexOf(peer.Key);
                if(actor is null)return Unsupported("signal:unknown-actor");
                if(slot.IsRepeater)
                {
                    // 0x01BC-0x01F7: source flag false for every admitted population.
                    return Finish((int)OwnerKind(actor.Value),"$signal_repeater_lbl",junction,config,effects);
                }
                if(slot.FoundIsDistant) continue;   // 0x01FC source flag false
                if(firstSignal is null)
                {
                    firstSignal=peer;              // 0x0242
                    if(slot.IsHome) overlap=main.Distance-20f;
                }
                else if(slot.IsHome) overlap=config.BaseOverlap;
                float distanceAtSignal=main.Distance;   // local7
                var overlapCheck=CheckForTrainInOverlap(overlap);
                if(overlapCheck.Unsupported is{} overlapRefusal)return Unsupported(overlapRefusal);
                if(overlapCheck.Vehicle is{} overlapVehicle)
                {
                    counters.Branch("overlap-occupied");
                    effects.HintKey=overlapVehicle.Key;effects.HintKind="vehicle";
                    return Finish(0,"$signal_overlapoccupied_lbl",junction,config,effects);
                }
                var oncoming=CheckForOncomingTrain();
                if(oncoming.Unsupported is{} oncomingRefusal)return Unsupported(oncomingRefusal);
                if(oncoming.Vehicle is{} oncomingVehicle)
                {
                    counters.Branch("oncoming");
                    effects.HintKey=oncomingVehicle.Key;effects.HintKind="vehicle";
                    return Finish(0,"$signal_oncomingtrain_lbl",junction,config,effects);
                }
                int foundState=(int)OwnerKind(actor.Value);
                counters.Branch("signal-branch");
                if(distanceAtSignal<overlap+20f)
                {
                    // 0x0307-0x058F: the next signal is inside the overlap window.
                    // The source names "$signal_tooclose_lbl" before the 13-case switch.
                    switch(foundState)
                    {
                        case 0:
                            if(config.DoubleBlocking)return Finish(1,"$signal_tooclose_lbl",junction,config,effects);
                            return Cascade(2,3,4,"$signal_tooclose_lbl",junction,trainApproaching,config,effects);
                        case 1 or 2 or 3 or 4 or 9 or 10:
                            return Cascade(2,3,4,"$signal_tooclose_lbl",junction,trainApproaching,config,effects);
                        case 5 or 6 or 8:
                            return Cascade(5,6,8,"$signal_tooclose_lbl",junction,trainApproaching,config,effects);
                        case 7 or 11 or 12:
                            return Cascade(11,12,7,"$signal_tooclose_lbl",junction,trainApproaching,config,effects);
                        default:
                            return Finish(0,"$signal_unknownstate_lbl",junction,config,effects);
                    }
                }
                // 0x0591-0x0843: beyond the next signal.
                switch(foundState)
                {
                    case 0:
                        if(config.DoubleBlocking)
                            return Finish(1,"$signal_nsrdoubleblock_lbl",junction,config,effects);
                        goto case 1;
                    case 1:
                        if(slot.IsHome&&FindApproachingTrain(0,40f) is null)
                            return Finish(0,"$signal_apprel_lbl",junction,config,effects);
                        return Cascade(2,3,4,"$signal_nextsignalred_lbl",junction,trainApproaching,config,effects);
                    case 2 or 3 or 4 or 9 or 10:
                        return Cascade(11,12,7,"$signal_nextsignalyellow_lbl",junction,trainApproaching,config,effects);
                    case 5 or 6 or 7 or 8 or 11 or 12:
                        return Cascade(5,6,8,"$signal_lineclear_lbl",junction,trainApproaching,config,effects);
                    default:
                        return Finish(0,"$signal_unknownstate_lbl",junction,config,effects);
                }
            }
            if(junctionAsTrackside)
            {
                // local2 is Trackside (Junction's class parent). GetIsSearchLimit reads
                // the reference host's own store; no pinned producer sets it, so the
                // ordinary outcome is continue.
                if(!slot.SearchLimit)continue;
                return Unsupported("trackside:search-limit-extensions-unported");
            }
            if(peer.IsTracksideClass)
            {
                // 0x0854-0x08C6. GetIsSearchLimit reads the reference host's own
                // object store; no pinned producer sets it. If a real marker appears,
                // the 30501 extension predicate would need that trackside asset's
                // config soup, which is not part of the signal contract: refuse by name
                // instead of inventing the predicate.
                if(!slot.SearchLimit) continue;
                return Unsupported("trackside:search-limit-extensions-unported");
            }
            // 0x08C8-0x0A5A: SceneryWithTrack and its recovered descendants. The
            // reference Trackside::GetTrack returns a Track wrapper with array size 0,
            // so every scenery hit falls through to "continue the loop".
            if(CompiledSignalRuntime83.SceneryContinue83)continue;
            if(!string.Equals(peer.GsClass,"BasePortal",StringComparison.Ordinal))continue;
            // 0x090A-0x0A25: the portal branch walks ahead for a vehicle.
            float limit=main.Distance+300f+20f;
            while(true)
            {
                var next=main.SearchNext();
                if(main.Unsupported is{} portalRefusal)return Unsupported(portalRefusal);
                if(next is not{} hit)break;
                if(hit.IsVehicle&&main.Distance<=limit)
                {
                    effects.HintKey=hit.Key;effects.HintKind="vehicle";
                    return Finish(0,"$signal_nextblockbusy_lbl",junction,config,effects);
                }
            }
            if(junction is{} portalJunction)
            {
                int direction=JunctionDirection97f5(portalJunction.Key);
                if(direction<0)return Unsupported("junction:no-direction");
                if(trainApproaching!=0)
                    return Finish(direction switch{0=>5,2=>6,_=>8},
                        "$signal_lineclearportal_lbl",portalJunction,config,effects);
                return Finish(0,"$signal_trainapproaching_lbl",portalJunction,config,effects);
            }
            if(AlwaysControlled83(config)&&trainApproaching==0)
                return Finish(0,"$signal_idle_lbl",junction,config,effects);
            return Finish(8,"$signal_lineclearportal_lbl",junction,config,effects);
        }
    }

    /// <summary>0x065B/0x0996 junction cascade: with a junction base, the approaching
    /// flag selects the direction state (0/2/default); otherwise the source falls to
    /// idle only when always-controlled and no train approaches, else <paramref name="other"/>.</summary>
    private CompiledSignalDecision83 Cascade(int dir0,int dir2,int other,string reason,
        QueryPeer? junction,int trainApproaching,CompiledSignalConfig83 config,
        CompiledSignalEffects83 effects)
    {
        counters.CascadeCalls++;
        if(junction is not null)
        {
            counters.CascadeJunction++;
            if(trainApproaching!=0)counters.CascadeApproaching++;
            else counters.CascadeIdle++;
        }
        if(tracing)
            Host.TraceCompiledSignal83($"sig {Slot.Info.Index} "+
                $"frame={Host.NativeSignalBatches} cascade "+
                $"junction={(junction is{} tracedJ?tracedJ.Key:"-")} "+
                $"local4={trainApproaching} reason={reason}");
        if(junction is{} j)
        {
            int direction=j.Kind=="junction-lever"
                ?0:JunctionDirection97f5(j.Key);
            if(direction<0)return CompiledSignalDecision83.UnsupportedBy("junction:no-direction");
            if(trainApproaching!=0||CompiledSignalRuntime83.Local4Mode83==1)
            {
                int decided=direction switch{0=>dir0,2=>dir2,_=>other};
                return Finish(decided,reason,junction,config,effects);
            }
            return Finish(0,"$signal_idle_lbl",junction,config,effects);
        }
        if(AlwaysControlled83(config)&&trainApproaching==0)
            return Finish(0,"$signal_idle_lbl",junction,config,effects);
        return Finish(other,reason,junction,config,effects);
    }

    /// <summary>0x0A5F-0x0AD4: unsignalled/end-of-line completion, then entry 14's
    /// displayable-state law and the returned Soup's two tags.</summary>
    private CompiledSignalDecision83 Finish(int state,string reason,QueryPeer? junction,
        CompiledSignalConfig83 config,CompiledSignalEffects83 effects)
    {
        counters.BranchFinish(reason,state);
        if(!counters.WalkClass.ContainsKey(Slot.Info.Index))
        {
            string code=(walkSawLever?"L":"")+(walkSawNode?"N":"")+(walkSawSignal?"S":"")+
                (walkSawVehicle?"V":"");
            counters.WalkClass[Slot.Info.Index]=code+"|"+(walkFirstJunctionKey??"-");
        }
        if(tracing)
            Host.TraceCompiledSignal83($"sig {Slot.Info.Index} "+
                $"frame={Host.NativeSignalBatches} finish state={state} "+
                $"reason={reason} junction={(junction is{} tracedJ2?tracedJ2.Key:"-")}");
        if(state==-1)
        {
            state=0;
            if(junction is{} j)
            {
                effects.HintKey=j.Key;effects.HintKind="junction";
                reason="$signal_unsignalled_lbl";
            }
            else reason="$signal_endofline_lbl";
        }
        int displayable=FindNearestDisplayable(config,state);
        if(displayable<0)return CompiledSignalDecision83.UnsupportedBy("state:no-displayable-alternative");
        return CompiledSignalDecision83.Of(displayable,reason);
    }

    /// <summary>The reference VM facing law (gsl_vm.real_search_facing): an object
    /// faces against the search when object.facing != search.direction. A
    /// Legacy reference-walk metadata keeps the placed-facing sign separately;
    /// the current typed cursor applies the original begin boolean and facing.</summary>
    /// <summary>Current facing for a walked peer. The runtime transport serves the
    /// GSL facing getter from the C# typed facing owner, so the default queries the
    /// same typed implementation; the Python-law delegate is the A/B fallback.</summary>
    private bool FacingFor(CompiledSignalQuery83 query,QueryPeer peer)
        =>CompiledSignalRuntime83.FacingLaw83&&!CompiledSignalRuntime83.UseReferenceWalk83
            ?query.Facing():FacingOf(peer);

    private static readonly bool? ClassAcOverride83=CompiledSignalRuntime83.ParseNullableBool83(
        Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_CLASS_AC"));

    private bool AlwaysControlled83(CompiledSignalConfig83 config)
    {
        if(CompiledSignalRuntime83.ClassStatics83)
        {
            if(ClassAcOverride83 is{} forced)return forced;
            return CompiledSignalRuntime83.ClassAlwaysControlledValue83;
        }
        return config.AlwaysControlled;
    }

    private bool FacingOf(QueryPeer peer)
    {
        int? facing=peer.IsSignal?SignalFacingOf(peer.Key)
            :peer.IsVehicle?VehicleTravelOf(peer.Key)
            :1;   // other placements carry the reference host's default +1
        if(facing is not{} sign)return false;
        return (sign>=0?1:-1)!=searchDirectionSign;
    }

    private CompiledSignalDecision83 Unsupported(string reason)=>CompiledSignalDecision83.UnsupportedBy(reason);

    /// <summary>Entry 13: <c>findApproachingTrain(signal, forward, maxSignals,
    /// maxDistance)</c>. The source call passes false to Trackside.BeginTrackSearch;
    /// original4b981c reverses its coordinate and distance. The default typed
    /// begin below preserves that boolean; the old reference walk is diagnostic.</summary>
    private QueryPeer? FindApproachingTrain(int maxSignals,float maxDistance)
    {
        long start=GC.GetAllocatedBytesForCurrentThread();
        var found=FindApproachingTrainCore(maxSignals,maxDistance);
        counters.AllocBytesApproachCalls+=GC.GetAllocatedBytesForCurrentThread()-start;
        counters.ApproachCallCount++;
        return found;
    }

    private QueryPeer? FindApproachingTrainCore(int maxSignals,float maxDistance)
    {
        counters.ApproachCalls++;
        int traceId=approachTrace++;
        if(tracing&&traceId<2)
            Host.TraceCompiledSignal83($"sig {Slot.Info.Index} approach#{traceId} "+
                $"maxSignals={maxSignals} maxDist={maxDistance} dir={searchDirectionSign}");
        int approachFacing=CompiledSignalRuntime83.ApproachReverse83
            ?-searchDirectionSign:searchDirectionSign;
        bool approachForward=!CompiledSignalRuntime83.ApproachReverse83;
        var search=new CompiledSignalQuery83(World,counters);
        bool opened=CompiledSignalRuntime83.UseReferenceWalk83
            ?search.OpenReferenceWalk(Slot.Info.Edge,Slot.Info.T,approachFacing)
            :search.OpenNative(Slot.Info.RecordIds[0],approachForward,searchDirectionSign);
        if(!opened)return null;
        int count=0;
        while(true)
        {
            if(!search.Next()||search.Unsupported is not null)return null;
            if(search.Distance>maxDistance){counters.ApproachDistanceLimit++;return null;}
            var peer=search.Object;
            if(peer is not{} current)continue;
            counters.ApproachObjects++;
            if(tracing&&traceId<2)
                Host.TraceCompiledSignal83($"sig {Slot.Info.Index} approach#{traceId} "+
                    $"{current.Kind}/{current.GsClass} key={current.Key} dist={search.Distance:F2} "+
                    $"facing={(FacingFor(search,current)?1:0)} "+
                    $"vel={(current.IsVehicle?SearchVelocity(current.Key,searchDirectionSign).ToString("F2",System.Globalization.CultureInfo.InvariantCulture):"-")}");
            if(current.IsSignal)
            {
                if(!FacingFor(search,current))
                {
                    if(NativeSignalApproachPolicy83.StopAtSignal(maxSignals,ref count))
                    {counters.ApproachSignalLimit++;return null;}
                }
                continue;
            }
            if(current.IsVehicle)
            {
                {
                    // build97-fix3: the diagnostic record is built only while it is still being filled (was every call).
                    counters.ApproachFacing.TryGetValue(Slot.Info.Index,out string? seen);
                    if((seen?.Length??0)<300)
                    {
                        string entry=current.Key+":"+
                            (FacingFor(search,current)?1:0).ToString()+":"+
                            SearchVelocity(current.Key,search.SearchDirection).ToString(
                                "F2",System.Globalization.CultureInfo.InvariantCulture)+";";
                        counters.ApproachFacing[Slot.Info.Index]=(seen??"")+entry;
                    }
                }
                counters.ApproachVehicles++;
                float velocity=SearchVelocity(current.Key,search.SearchDirection);
                if(NativeSignalApproachPolicy83.AcceptVehicle(FacingFor(search,current),velocity))
                {counters.ApproachFound++;return current;}
                // The original returns null at the first rejected vehicle;
                // it does not continue to a more favourable train behind it.
                return null;
            }
        }
    }

    /// <summary>Entry 17: <c>CheckForTrainInOverlap(search, overlap)</c>: the first
    /// vehicle before <c>start + overlap + 20</c>; null at the first object beyond
    /// that limit or at the end of the search. Advances the caller's own cursor.</summary>
    private (QueryPeer? Vehicle,string? Unsupported) CheckForTrainInOverlap(float overlap)
    {
        float start=main.Distance;
        while(true)
        {
            var peer=main.SearchNext();
            if(main.Unsupported is{} refusal)return (null,refusal);
            if(peer is not{} current)return (null,null);
            if(!(main.Distance<start+overlap+20f))return (null,null);
            if(current.IsVehicle)return (current,null);
        }
    }

    /// <summary>Entry 16: <c>CheckForOncomingTrain(search)</c>: starts on the current
    /// object, then advances with SearchNext; a Junction ends the walk with null.</summary>
    private (QueryPeer? Vehicle,string? Unsupported) CheckForOncomingTrain()
    {
        QueryPeer? current=main.Object;
        while(true)
        {
            if(current is not{} peer)return (null,null);
            if(peer.IsVehicle)
            {
                float velocity=SearchVelocity(peer.Key,main.SearchDirection);
                if(FacingFor(main,peer)){if(velocity<-0.1f)return (peer,null);}
                else if(velocity>0.1f)return (peer,null);
            }
            else if(peer.IsJunction)return (null,null);
            current=main.SearchNext();
            if(main.Unsupported is{} refusal)return (null,refusal);
        }
    }

    /// <summary>Entry 14 table: for each input state the ordered displayable
    /// candidates the original bytecode tests (extracted offline from
    /// signal.gsl entry 14; see tools/extract-nearest-state.py).</summary>
    private static readonly int[][] NearestDisplayable=new int[][]
    {
        new[]{1,4}, new[]{0,4}, new[]{4,5,8,1,0}, new[]{4,6,8,1,0}, new[]{8,1,0},
        new[]{11,8,7,2,4,1,0}, new[]{12,8,7,3,4,1,0}, new[]{8,4,1,0,5,7,8,2,4,1,0},
        new[]{7,4,1,0}, new[]{10,4,1,8,9,4,1,8,8,4,1,0,5,7,8,2,4,1,0},
        new[]{9,4,1,8,8,4,1,0,5,7,8,2,4,1,0}, new[]{5,7,8,2,4,1,0},
        new[]{6,7,8,3,4,1,0}, new[]{2,4,21,5,8,1,0}, new[]{3,4,22,6,8,1,0},
        new[]{13,2,4,23,21,5,8,1,0}, new[]{14,3,4,24,22,6,8,1,0},
        new[]{11,21,5,7,8,13,2,4,1,0}, new[]{12,22,6,7,8,14,3,4,1,0},
        new[]{17,11,23,21,5,7,8,15,13,2,4,1,0},
        new[]{18,12,24,22,6,7,8,16,14,3,4,1,0},
        new[]{5,17,11,8,7,13,2,4,1,0}, new[]{6,18,12,8,7,14,3,4,1,0},
        new[]{21,5,19,17,11,8,7,15,13,2,4,1,0},
        new[]{22,6,20,18,12,8,7,16,14,3,4,1,0},
    };

    /// <summary>Entry 14: <c>FindNearestDisplayableStateEx(state)</c>. First the
    /// state itself when displayable, then the decoded per-state preference order;
    /// -1 is the source's shared "failed to find sensible alternative" path (kept as
    /// a counted refusal instead of returning an invalid state).</summary>
    internal static int FindNearestDisplayable(CompiledSignalConfig83 config,int state)
    {
        if(config.CanDisplay(state))return state;
        if(state>=0&&state<NearestDisplayable.Length)
        {
            foreach(int candidate in NearestDisplayable[state])
                if(config.CanDisplay(candidate))return candidate;
            return -1;
        }
        return -1;
    }
}

/// <summary>Runs the compiled signal path for the declared scope and reports what
/// actually happened. In <see cref="CompiledSignalMode83.Verify"/> the compiled
/// decision never touches the world: it is compared with the reference backend's
/// own decision for the same frame, and the reference stays the only writer. In
/// <see cref="CompiledSignalMode83.Own"/> the whole registered batch is executed by
/// the compiled scheduler only when every planned body preflights, and the compiled
/// owner publishes the aspects/schedules the reference reply would have published.
/// A partial scope is a named refusal (never a silent partial ownership).</summary>
public sealed partial class CompiledSignalRuntime83
{
    private readonly CompiledSignalCounters83 counters=new();
    private readonly CompiledSignalBody83 body;
    private readonly List<CompiledSignalSlot83> slots=new();
    private readonly Dictionary<int,CompiledSignalSlot83> byIndex=new();
    private readonly Dictionary<string,int> recordToSignal=new(StringComparer.Ordinal);
    private readonly Dictionary<string,(Train Train,TrainVehicle Vehicle,int TravelSign,float Speed)> vehiclesByKey=new(StringComparer.Ordinal);
    private readonly Dictionary<int,CompiledSignalDecision83> pending=new();
    private readonly string? summaryPath;
    private int registered;
    private int defaultSignals;
    private int configuredSignals;
    private long lastReferenceRefreshes;
    private long lastReferenceKindsFrame=-1;
    private bool wroteFailure;
    private string occupancySignature="";
    private bool dirtyPrimed;
    private bool restoredScopeAwaitingBind95;

    private void RebindRestoredScope95(GslHost host)
    {
        var current=host.Signals.ToDictionary(s=>s.Index);
        if(current.Count!=registered||slots.Count!=registered||byIndex.Count!=registered)
            throw new InvalidDataException("Restored signal scope population differs from its bound native services.");
        foreach(var slot in slots)
        {
            if(!current.TryGetValue(slot.Index,out var source)||source.Kuid!=slot.Info.Kuid||
                !source.RecordIds.SequenceEqual(slot.Info.RecordIds,StringComparer.Ordinal)||
                !host.NativeSignalSchedules.TryGetValue(slot.Index,out var owned))
                throw new InvalidDataException("Restored signal scope identity differs from its bound native services.");
            var saved=slot.Schedule;
            if(saved.Flags!=owned.Flags||saved.Pending!=owned.Pending||saved.PendingKind!=owned.PendingKind||
                BitConverter.SingleToUInt32Bits(saved.Elapsed)!=BitConverter.SingleToUInt32Bits(owned.Elapsed)||
                saved.OwnerState!=owned.OwnerState||saved.OwnerKind!=owned.OwnerKind||saved.Cache!=owned.Cache||saved.CachedKind!=owned.CachedKind)
                throw new InvalidDataException("Restored compiled and native signal schedule owners differ.");
        }
        // These are the same validated source instances. Do not recreate their
        // decided aspects, hints, coroutine locals, dirty flags or counters.
        restoredScopeAwaitingBind95=false;
    }
    private int scopeCount;

    /// <summary>The active compiled mode, for body-side diagnostics that must not be
    /// expensive in own mode (the reference-error probe is a verification aid).</summary>
    internal static CompiledSignalMode83 CurrentMode83;

    public CompiledSignalRuntime83(CompiledSignalMode83 mode,string? summaryPath)
    {
        Mode=mode;CurrentMode83=mode;
        this.summaryPath=summaryPath;
        body=new CompiledSignalBody83(counters);
    }

    /// <summary>Approach-search A/B (task-29 divergence #1): the source call site opens
    /// <c>BeginTrackSearch(false)</c>; with this switch the compiled approach walk opens the
    /// reverse side (facing = -signal facing) while the main walk keeps the placed facing.
    /// Original4b981c execution confirms this reverse-side default. The forward
    /// override is a retained diagnostic, not the source call-site behavior.</summary>
    public static readonly bool ApproachReverse83=!string.Equals(
        Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_APPROACH_DIR"),
        "forward",StringComparison.OrdinalIgnoreCase);

    /// <summary>JunctionBase dispatch A/B: 0 treats junction levers as scenery (old
    /// compiled behaviour); 1 applies the reference GSL type test
    /// (<c>local2 is JunctionBase</c>), where a lever also becomes local3 with the
    /// lever's own fixed direction 0 (gsl_host.update_junctions updates only spawned
    /// junction objects).</summary>
    public static readonly int LeverJunctionMode83=string.Equals(
        Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_LEVER"),
        "0",StringComparison.Ordinal)?0:1;

    /// <summary>Local4 experiment selector: 0 keeps the decoded law; 1 forces the
    /// junction cascade to take the direction branch (diagnostic A/B only).</summary>
    public static readonly int Local4Mode83=ParseClampMode83(
        Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_LOCAL4"),1);

    /// <summary>The runtime reference oracle is the C# typed query transport
    /// (native_signal_queries83 -> TrainSim.BeginSignalQuery83 / native iterator), not
    /// the Python TrackHost walk (task-32). The typed native-iterator session is the
    /// default compiled walk; TRAINZLAB_COMPILED_SIGNAL_WALK=dense selects the dense
    /// Python `track.bin` walk for Python-spec A/B only.</summary>
    public static readonly bool UseReferenceWalk83=string.Equals(
        Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_WALK"),
        "dense",StringComparison.OrdinalIgnoreCase);

    /// <summary>The Init statics are class-level in the reference VM and are reassigned
    /// by every Init in registration order, so the last registered population decides
    /// the runtime value (task-18 evidence line 66-70). The registration order is the
    /// route loop first and the unpinned default-admission groups last; their
    /// originalConfig has no always-controlled tag, so the runtime value is false.
    /// A/B switch: TRAINZLAB_COMPILED_SIGNAL_STATICS=per-signal restores the per-slot
    /// pinned interpretation.</summary>
    public static readonly bool ClassStatics83=!string.Equals(
        Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_STATICS"),
        "per-signal",StringComparison.OrdinalIgnoreCase);

    /// <summary>Junction dispatch A/B (task-36). The source type test is
    /// <c>local2 is JunctionBase</c>. Three interpretations are selectable:
    /// <c>kind</c> (default, restored): every junction-kind peer takes the JunctionBase
    /// branch; <c>class</c>: only GsClass=="JunctionBase" does, plain Junction behaves
    /// as Trackside (GetIsSearchLimit false -> continue); <c>lever-trackside</c>: the
    /// junction-lever facade peers behave as Trackside and spawned node junctions keep
    /// the JunctionBase branch. TRAINZLAB_COMPILED_SIGNAL_JUNCTION selects the mode.</summary>
    public static readonly string JunctionDispatchMode83=ParseJunctionMode83();
    private static string ParseJunctionMode83()
    {
        string value=(Environment.GetEnvironmentVariable(
            "TRAINZLAB_COMPILED_SIGNAL_JUNCTION")??"kind").Trim().ToLowerInvariant();
        return value is "class" or "lever-trackside"?value:"kind";
    }

    /// <summary>SceneryWithTrack A/B. The reference Trackside::GetTrack returns a Track
    /// wrapper with only its host placement and no array (trackhost.track_object), so
    /// <c>GetTrack().Count</c> is 0 for every hit and the 0x08C8-0x0A5A cascade block is
    /// dead. The compiled default therefore continues past every scenery peer;
    /// TRAINZLAB_COMPILED_SIGNAL_SCENERY=portal restores the old portal walk for A/B.</summary>
    public static readonly bool SceneryContinue83=!string.Equals(
        Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_SCENERY"),
        "portal",StringComparison.OrdinalIgnoreCase);

    /// <summary>Facing law A/B: the runtime transport serves GetFacingRelativeToSearchDirection
    /// from the C# typed facing owner, so the compiled default queries the same typed
    /// implementation. TRAINZLAB_COMPILED_SIGNAL_FACING=python restores the Python-law
    /// delegate (kept only for A/B evidence).</summary>
    public static readonly bool FacingLaw83=!string.Equals(
        Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_FACING"),
        "python",StringComparison.OrdinalIgnoreCase);

    /// <summary>Direction experiment selector: 0 plain native forward, 1/2 force the
    /// physical direction from the reference facing with the two flip conventions
    /// (TRAINZLAB_COMPILED_SIGNAL_DIRMODE). It changes no default behaviour.</summary>
    public static readonly int DirectionMode83=ParseClampMode83(
        Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_DIRMODE"),2);

    public CompiledSignalMode83 Mode {get;}
    public CompiledSignalCounters83 Counters=>counters;
    public int ScopeCount=>scopeCount;
    public int Registered=>registered;
    public int DefaultSignals=>defaultSignals;
    public int ConfiguredSignals=>configuredSignals;

    /// <summary>Accept an actual native query-publication group directly. The old
    /// transport delivered these notifications to script observers before acknowledging
    /// their journal. A direct host must retain the same invalidation boundary. Until
    /// dependencies have been narrowed, real publication groups conservatively dirty
    /// the registered population; idle frames do not manufacture notifications.</summary>
    internal void ObserveInProcessPublications83(IReadOnlyList<NativeSignalQueryPublications83.Event> events)
    {
        if (Mode != CompiledSignalMode83.Own)
            throw new InvalidOperationException("A direct publication needs the sole compiled signal owner.");
        ulong previous = 0;
        foreach (var item in events)
        {
            if (item.Seq <= previous || item.Kind is not ("context" or "object" or "classified") ||
                item.Identity is 0 or uint.MaxValue || item.Retiring)
                throw new InvalidDataException("Invalid direct native query-publication group.");
            previous = item.Seq;
        }
        if (events.Count == 0) return;
        foreach (var slot in slots)
        {
            if ((slot.DirtyWord & 1u) == 0) counters.DirtyWrites++;
            slot.DirtyWord |= 1u;
            slot.Schedule.Flags |= 1u;
        }
    }

    /// <summary>Rebuild the owned scope from the actual registered population. Fields
    /// counted separately stay attributable: default-signal admission and the config
    /// soup join. Retained schedule words from the session bind are adopted.</summary>
#if TRAINZLAB_SURVEYOR_90S1
    private static bool OwnsFreshDefault98(GslHost host, GslSignalInfo info, CompiledSignalConfigSet83? configs)
    {
        var assets = host.InProcessRegistry83?.EffectiveTrackInput53?.Assets93;
        if (configs?.FreshDefaults98.Contains(info.Kuid) != true || info.RecordIds.Count != 1 ||
            assets?.NativeRemainingPlan93?.Scenery is not { } scene)
            return false;
        if (!scene.ActorAliases.TryGetValue("route:" + info.RecordIds[0], out var key) ||
            !scene.Actors.TryGetValue(key, out var projected) || projected.DormantTrackside98 ||
            projected.Actor.Tag != Surveyor.ManagedS1.SurveyorTrackside97.Signal)
            return false;
        var resource = projected.Actor.Resource;
        if (assets.LocalAddons98.Trackside.GetValueOrDefault(resource)?.LocalSignal98 is not null)
            return Surveyor.ManagedS1.SurveyorTrackside97.Wire(resource) == info.Kuid;
        return NativeDomainBytes93.Kuid(resource) == info.Kuid;
    }
#endif

    internal void BindScope(GslHost host,NativeDefaultSignalBindings83? bindings,
        CompiledSignalConfigSet83? configs)
    {
        if(restoredScopeAwaitingBind95){RebindRestoredScope95(host);return;}
        slots.Clear();byIndex.Clear();recordToSignal.Clear();vehiclesByKey.Clear();
        defaultSignals=0;configuredSignals=0;
        registered=host.Signals.Count;
        foreach(GslSignalInfo signal in host.Signals)
        {
            var slot=new CompiledSignalSlot83{Index=signal.Index,Info=signal};
            if(signal.RecordIds.Count>0)
                foreach(string record in signal.RecordIds)
                    recordToSignal[record]=signal.Index;
            bool defaultAdmission=bindings is not null&&bindings.Owns(signal);
#if TRAINZLAB_SURVEYOR_90S1
            defaultAdmission |= OwnsFreshDefault98(host, signal, configs);
#endif
            if(defaultAdmission)
            {
                defaultSignals++;
                slot.NativeLampEnabled=true;
            }
            if(configs is not null&&configs.ByKuid.TryGetValue(signal.Kuid,out var config))
            {
                // Route-loop signals carry the reference host's pinned session rules;
                // only the default-admission population keeps absent-tag defaults.
                slot.Config=defaultAdmission?config:config.PinnedRouteStatics();
                configuredSignals++;
            }
            if(host.NativeSignalSchedules.TryGetValue(signal.Index,out var saved))
            {
                slot.Schedule.Flags=saved.Flags;
                slot.Schedule.Pending=saved.Pending;
                slot.Schedule.PendingKind=saved.PendingKind;
                slot.Schedule.Elapsed=saved.Elapsed;
                slot.Schedule.OwnerState=saved.OwnerState;
                slot.Schedule.OwnerKind=saved.OwnerKind;
                slot.Schedule.Cache=saved.Cache;
                slot.Schedule.CachedKind=saved.CachedKind;
            }
            slots.Add(slot);
            byIndex[signal.Index]=slot;
        }
        scopeCount=slots.Count(s=>s.HasSource);
        counters.BindCount++;
        counters.HostSerial=host.HostSerial83;
        // Class-level statics: the last Init in registration order wins. Slots are in
        // registration order, so the last bound slot's config is the runtime value.
        if(slots.Count>0)
            ClassAlwaysControlledValue83=slots[^1].Config?.AlwaysControlled??false;
        // A rebind creates fresh slots. Re-prime the occupancy signature so the next
        // frame re-dirties every slot; otherwise a warm signature would leave the new
        // population clean and therefore undecided forever.
        dirtyPrimed=false;
        occupancySignature="";
        foreach(CompiledSignalSlot83 bound in slots)bound.DirtyWord|=1u;
    }

    /// <summary>Run the compiled bodies for the frame, before the reference request so
    /// both backends see the same world point. Returns true when the compiled owner
    /// has taken the whole batch (own mode); the caller then skips the reference
    /// request entirely.</summary>
    public bool BeforeReference(GslHost host,float dt,Action<string>? log)
    {
        counters.Frames++;
        pending.Clear();
        TrainSim? world=host.NativeServiceWorld;
        if(world is null)
        {
            counters.Fallback("world:no-native-service-world");
            log?.Invoke("compiled-signals: no native world; reference backend keeps the batch");
            return false;
        }
        if(Mode==CompiledSignalMode83.Own)
        {
            if(scopeCount!=registered||registered==0||configuredSignals!=registered)
            {
                counters.Fallback($"own:partial-scope {scopeCount}/{registered} "+
                    $"configured {configuredSignals}");
                counters.OwnRefusals++;
                if(!wroteFailure)
                {
                    wroteFailure=true;
                    log?.Invoke($"compiled-signals: own mode refused, recorded scope "+
                        $"{scopeCount}/{registered} signals, config {configuredSignals}/{registered}");
                }
                return false;
            }
            return StepOwn(host,world,dt,log);
        }
        // Verify mode reads the reference backend's committed owner kinds for the same
        // frame point (the batch reply of the previous step) before deciding.
        RefreshReferenceKinds(host);
        RebuildVehicleIndex(host);
        AdoptReferenceCommittedStates83(host);
        Dictionary<int,uint> simulated=slots.ToDictionary(s=>s.Index,
            s=>s.Config?.DefaultAdmission==true?s.Schedule.OwnerKind:(uint)s.CurrentState);
        // A/B: SIMINPUT=prev keeps the previous reference owner kinds for every body
        // of the frame (isolates body logic from same-frame compiled state feedback).
        bool feedPrevious=string.Equals(
            Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_SIMINPUT"),
            "prev",StringComparison.OrdinalIgnoreCase);
        long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
        foreach(CompiledSignalSlot83 slot in slots)
        {
            if(!slot.HasSource)continue;
            // Verify mode compares the bodies the reference actually refreshed this
            // frame (its readback marks them with the negative jitter interval); a
            // whole-registration walk would only repeat the same decisions.
            if(refreshObservedThisFrame.Count>0&&!refreshObservedThisFrame.Contains(slot.Index))
            {
                counters.VerifySkipped++;
                continue;
            }
            CompiledSignalDecision83 decision;
            try
            {
                decision=body.Decide(world,host,slot,
                    index=>simulated.GetValueOrDefault(index),SignalIndexOf,
                    (key,direction)=>SearchVelocity(host,key,direction),
                    SignalFacingByKey,VehicleTravelByKey,out _);
            }
            catch(Exception e)when(e is not OutOfMemoryException)
            {
                counters.Fallback("body:"+e.GetType().Name+":"+e.Message);
                continue;
            }
            if(decision.Supported)
            {
                counters.Bodies++;
                if(!feedPrevious)simulated[slot.Index]=(uint)decision.State;
            }
            else counters.Fallback(decision.Unsupported??"body:unsupported");
            pending[slot.Index]=decision;
        }
        counters.BodyMs+=System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        // Verify mode never owns the batch: the reference backend still performs it.
        return false;
    }

    /// <summary>Compare the compiled decisions with the reference backend's own
    /// decisions for the same frame. Verification only: no effect is applied and the
    /// reference stays the single writer of aspect/lamp state.</summary>
    internal static TrainSim? worldRefForCounters83;

    public void AfterReference(GslHost host,Action<string>? log)
    {
        if(Mode==CompiledSignalMode83.Own)return;
        if(Mode==CompiledSignalMode83.Verify)
        {
            IReadOnlyList<GslVmError> vmErrors=host.VmErrors;
            if(vmErrors.Count>vmErrorsSeen83)
            {
                for(int i=vmErrorsSeen83;i<vmErrors.Count;i++)
                {
                    counters.ReferenceVmErrors++;
                    if(counters.VmErrorSamples.Count<12)
                        counters.VmErrorSamples.Add(vmErrors[i].Obj+"/"+
                            vmErrors[i].Entry+": "+vmErrors[i].Error);
                }
                vmErrorsSeen83=vmErrors.Count;
            }
        }
        counters.ReferenceMs+=host.LastNativeSignalBatchMs;
        counters.ReferenceRefreshes+=host.NativeSignalRefreshes-lastReferenceRefreshes;
        lastReferenceRefreshes=host.NativeSignalRefreshes;
        if(Mode!=CompiledSignalMode83.Verify||pending.Count==0)return;
        IReadOnlyList<GslSignalState> states=host.States;
        foreach((int index,CompiledSignalDecision83 decision)in pending)
        {
            if(!decision.Supported)continue;
            GslSignalState? reference=states.FirstOrDefault(s=>s.Index==index);
            if(reference is null||!reference.Decided)
            {
                counters.ReferenceUndecided++;
                continue;
            }
            counters.Compared++;
            bool same=reference.State==decision.State&&
                string.Equals(reference.Reason,decision.Reason,StringComparison.Ordinal);
            CompareCompiledLamp83(index,decision,reference);
            if(same)counters.Matches++;
            else if(reference.State==decision.State)counters.MatchesStateOnly++;
            else
            {
                counters.Mismatches++;
                string family=(decision.Reason??"<none>")+"/"+decision.State.ToString(
                    System.Globalization.CultureInfo.InvariantCulture)+" -> "+
                    (reference.Reason??"<none>")+"/"+reference.State.ToString(
                        System.Globalization.CultureInfo.InvariantCulture);
                counters.MismatchFamilies.TryGetValue(family,out long familyCount);
                counters.MismatchFamilies[family]=familyCount+1;
                string signalKey=index.ToString(System.Globalization.CultureInfo.InvariantCulture);
                counters.MismatchBySignal.TryGetValue(signalKey,out long signalCount);
                counters.MismatchBySignal[signalKey]=signalCount+1;
                if(counters.MismatchDetails.Count<24)
                    counters.MismatchDetails.Add(
                        $"signal {index}: compiled {decision.State}/{decision.Reason} "+
                        $"reference {reference.State.ToString(System.Globalization.CultureInfo.InvariantCulture)}/{reference.Reason??"<none>"}");
            }
        }
        pending.Clear();
    }

    internal static bool ClassAlwaysControlledValue83;

    internal static readonly HashSet<int> Local4ForcedIndexes83=ParseIndexSet83(
        Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_LOCAL4_INDEX"));
    internal static readonly HashSet<int> SkipJunctionIndexes83=ParseIndexSet83(
        Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_SKIP_JUNCTION_INDEX"));
    private static int ParseClampMode83(string? text,int maximum)
        =>int.TryParse(text,out int mode)&&mode>0?Math.Min(mode,maximum):0;

    internal static bool? ParseNullableBool83(string? text)
        =>bool.TryParse(text,out bool value)?value:null;

    private static HashSet<int> ParseIndexSet83(string? text)
    {
        var set=new HashSet<int>();
        if(string.IsNullOrWhiteSpace(text))return set;
        foreach(string part in text.Split(',',StringSplitOptions.RemoveEmptyEntries))
            if(int.TryParse(part.Trim(),out int index))set.Add(index);
        return set;
    }
    private int vmErrorsSeen83;

    /// <summary>Reference lamp differential: the compiled expectation is the same
    /// Lit/colour law own mode publishes (see Commit), compared per compared body
    /// against the reference-published fields.</summary>
    private void CompareCompiledLamp83(int index,CompiledSignalDecision83 decision,
        GslSignalState reference)
    {
        if(!byIndex.TryGetValue(index,out CompiledSignalSlot83? slot)||slot.Config is null)return;
        bool lit;
        Vector3 colour;
        if(slot.Config.DefaultAdmission)
        {
            lit=true;colour=Vector3.Zero;
        }
        else if(slot.Config.LampColour(decision.State) is{} rgb)
        {
            lit=true;colour=rgb;
        }
        else
        {
            lit=false;colour=Vector3.Zero;
        }
        if(lit==reference.Lit)counters.LampLitMatches++;
        else counters.LampLitMismatches++;
        if(lit&&reference.Lit)
        {
            if(reference.Color.LengthSquared<=1e-8f)counters.LampColourUnknown++;
            else if((colour-reference.Color).LengthSquared<=2e-6f)counters.LampColourMatches++;
            else counters.LampColourMismatches++;
        }
        if(slot.NativeLampEnabled==reference.NativeLampEnabled83)counters.NativeLampEnabledMatches++;
        else counters.NativeLampEnabledMismatches++;
    }
    private readonly HashSet<int> refreshObservedThisFrame=new();
    /// <summary>The reference's non-native-schedule signals read their decided aspect
    /// from the committed published state, so the verification body must use the same
    /// value when it reads a found signal's state.</summary>
    private void AdoptReferenceCommittedStates83(GslHost host)
    {
        IReadOnlyList<GslSignalState> states=host.States;
        if(states.Count==0)return;
        foreach(GslSignalState state in states)
            if(byIndex.TryGetValue(state.Index,out CompiledSignalSlot83? slot)&&
                state.Decided)slot.CurrentState=state.State;
    }

    /// <summary>Diagnostic carrier: the sidecar's in-memory stderr tail (querydiag/
    /// reftrace/diagstart lines only), so reference-VM diagnostics reach evidence.</summary>
    public void RecordSidecarStderr83(IEnumerable<string> lines)
    {
        foreach(string line in lines)
        {
            if(line.StartsWith("querydiag:")||line.StartsWith("reftrace:")||
                line.StartsWith("diagstart:"))
            {
                if(counters.SidecarTrace.Count<200)counters.SidecarTrace.Add(line);
                continue;
            }
            if(line.Contains("Traceback",StringComparison.Ordinal)||
                line.Contains("Error:",StringComparison.Ordinal))
                if(counters.SidecarTrace.Count<200)
                    counters.SidecarTrace.Add("stderr:"+line);
        }
    }

    /// <summary>Counts sidecar frame replies whose signal rows were ignored because the
    /// compiled runtime owns the publication in own mode.</summary>
    public void NoteStaleSidecarSignalFrame83()=>counters.StaleSidecarSignalFrames++;

    /// <summary>Host-identity evidence: the host's own final published state array at
    /// Dispose (the array the scenario snapshot reads through _gslHost.States).</summary>
    public void RecordFinalStates83(IReadOnlyList<GslSignalState> states)
    {
        counters.FinalStatesCount=states.Count;
        counters.FinalStatesDecided=states.Count(s=>s.Decided);
    }

    private void RefreshReferenceKinds(GslHost host)
    {
        if(lastReferenceKindsFrame==host.NativeSignalBatches)return;
        lastReferenceKindsFrame=host.NativeSignalBatches;
        refreshObservedThisFrame.Clear();
        foreach(CompiledSignalSlot83 slot in slots)
            if(host.NativeSignalSchedules.TryGetValue(slot.Index,out var row))
            {
                slot.Schedule.OwnerKind=row.OwnerKind;
                // A reference refresh replaces elapsed with a negative jitter word;
                // only those signals were re-decided by the reference this frame.
                if((BitConverter.SingleToUInt32Bits(row.Elapsed)&0x80000000u)!=0)
                    refreshObservedThisFrame.Add(slot.Index);
            }
    }

    // build94-fix1: the "vehicle:"+key alias string is built once per car, not per car per step.
    private readonly Dictionary<string,string> vehicleAlias94f1=new(StringComparer.Ordinal);
    private void RebuildVehicleIndex(GslHost host)
    {
        vehiclesByKey.Clear();
        TrainSim? sim=host.NativeServiceWorld;
        counters.WalkVehicles=sim?.WalkVehicleCount83??0;
        if(sim is null)return;
        counters.TrainsSeen=sim.Trains.Count;
        counters.VehiclesSeen=sim.Trains.Sum(train=>train.Consumed?0:train.Vehicles.Count);
        foreach(Train train in sim.Trains)
        {
            if(train.Consumed)continue;
            foreach(TrainVehicle vehicle in train.Vehicles)
            {
                // The reference feed signs each car by its physical travel axis:
                // sbyte(Pose.Dir * (train.Direction>=0?1:-1)).
                int dir=vehicle.Pose.Dir*(train.Direction>=0?1:-1);
                string key=vehicle.SourceKey;
                vehiclesByKey[key]=(train,vehicle,dir>=0?1:-1,train.Speed);
                if(!vehicleAlias94f1.TryGetValue(key,out var alias94)){alias94="vehicle:"+key;vehicleAlias94f1[key]=alias94;}
                vehiclesByKey[alias94]=(train,vehicle,dir>=0?1:-1,train.Speed);
            }
        }
    }

    /// <summary>The original Vehicle.GetVelocity has no search-direction input:
    /// it reads its actual+410 physics window and returns binary32 momentum/mass.</summary>
    private float SearchVelocity(GslHost host,string vehicleKey,int searchDirection)
    {
        if(!vehiclesByKey.TryGetValue(vehicleKey,out var row)&&
            !vehiclesByKey.TryGetValue("vehicle:"+vehicleKey,out row))
            return 0f;
        return NativeSignalApproachPolicy83.VehicleVelocity(row.Vehicle.SourceGeometry?.Motion.HasPhysics==false?null:
            (host.NativeServiceWorld??throw new InvalidOperationException("Signal vehicle has no native world.")).MotionSample(row.Vehicle));
    }

    private int? SignalIndexOf(string key)
        =>recordToSignal.TryGetValue(key,out int index)?index:null;

    internal (string? Hint,string? Kind,string? Junction) AutopilotLinks83(string record)
    {
        if(Mode!=CompiledSignalMode83.Own||!recordToSignal.TryGetValue(record,out int index)||!byIndex.TryGetValue(index,out var slot))
            throw new InvalidOperationException("Autopilot Signal has no current committed compiled owner: "+record);
        return(slot.HintKey,slot.HintKind,slot.JunctionKey);
    }

    /// <summary>Found signal's placed facing sign (the reference host's Placed.facing).</summary>
    private int? SignalFacingByKey(string key)
        =>recordToSignal.TryGetValue(key,out int index)&&byIndex.TryGetValue(index,out var slot)
            ?(slot.Info.Facing>=0?1:-1):null;

    /// <summary>One vehicle's signed travel axis as the reference feed signs it.</summary>
    private int? VehicleTravelByKey(string key)
    {
        if(vehiclesByKey.TryGetValue(key,out var row))return row.TravelSign;
        if(vehiclesByKey.TryGetValue("vehicle:"+key,out row))return row.TravelSign;
        return null;
    }

    /// <summary>Whole-batch own execution: preflight the exact scheduler plan and every
    /// planned body (sequentially, on simulated owner-kind commits), then commit
    /// schedule words, effects, RNG draws and publication. One unsupported body refuses
    /// the whole frame â€” never a partial or double refresh.</summary>
    private bool StepOwn(GslHost host,TrainSim world,float dt,Action<string>? log)
    {
        long allocStart=GC.GetTotalAllocatedBytes(false);
        long ownThreadStart=GC.GetAllocatedBytesForCurrentThread();
        double pauseStart=GC.GetTotalPauseDuration().TotalMilliseconds;
        int gen0Start=GC.CollectionCount(0),gen1Start=GC.CollectionCount(1),
            gen2Start=GC.CollectionCount(2);
        counters.PublishHostSerial=host.HostSerial83;
        worldRefForCounters83=host.NativeServiceWorld;
        PrimeDirty(host);
        RebuildVehicleIndex(host);
        var plan=plan97f5;plan.Clear(); // build97-fix5: reused every frame
        foreach(CompiledSignalSlot83 slot in slots)
        {
            var state=slot.Schedule;
            if(state.Pending!=-1){plan.Add((slot,false,true));continue;}
            float elapsed=state.Elapsed+dt;
            bool eligible=elapsed>0.5f&&slot.DirtyWord!=0;
            plan.Add((slot,eligible,false));
        }
        // build97-fix5: the frame's working sets are reused instead of reallocated.
        var decisions=decisions97f5;decisions.Clear();
        var effects=effects97f5;effects.Clear();
        var simulated=simulated97f5;simulated.Clear();
        foreach(CompiledSignalSlot83 s97f5 in slots)
            simulated.Add(s97f5.Index,s97f5.Config?.DefaultAdmission==true?s97f5.Schedule.OwnerKind:(uint)s97f5.CurrentState);
        long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
        int verifyPasses=1;
        if(int.TryParse(Environment.GetEnvironmentVariable(
            "TRAINZLAB_COMPILED_SIGNAL_VERIFY_PASSES"),out int parsedPasses)&&
            parsedPasses>1)verifyPasses=Math.Min(parsedPasses,4);
        for(int pass=0;pass<verifyPasses;pass++)
        foreach(var row in plan)
        {
            if(!row.Refresh)continue;
            CompiledSignalDecision83 decision;
            CompiledSignalEffects83 effect;
            try
            {
                // build97-fix5: the previous decision is reused when everything it read is unchanged; otherwise the
                // body runs (recording its reads for the next refresh).
                if(!TryReuseSignalDecision97f5(row.Slot,world,host,simulated,out decision,out effect))
                    decision=DecideRecorded97f5(row.Slot,world,host,simulated,out effect);
            }
            catch(Exception e)when(e is not OutOfMemoryException)
            {
                decision=CompiledSignalDecision83.UnsupportedBy("body:"+e.GetType().Name+":"+e.Message);
                effect=new();
            }
            if(!decision.Supported)
            {
                counters.Fallback(decision.Unsupported??"own:unsupported");
                counters.OwnRefusals++;
                if(!wroteFailure)
                {
                    wroteFailure=true;
                    log?.Invoke("compiled-signals: own mode refused at signal "+
                        row.Slot.Index+": "+(decision.Unsupported??"unsupported"));
                }
                return false;
            }
            if(pass==0)counters.Bodies++;
            simulated[row.Slot.Index]=(uint)decision.State;
            decisions[row.Slot.Index]=decision;
            effects[row.Slot.Index]=effect;
        }
        counters.BodyMs+=System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        long ownThreadAfterDecide=GC.GetAllocatedBytesForCurrentThread();
        counters.AllocBytesDecidePass+=ownThreadAfterDecide-ownThreadStart;
        int performed=0;
        foreach(var row in plan)
        {
            CompiledSignalSlot83 slot=row.Slot;
            var state=slot.Schedule;
            if(row.Pending)
            {
                counters.OwnPendingApplied++;
                if(state.Pending!=-2)state.OwnerState=unchecked((uint)state.Pending);
                state.OwnerKind=state.PendingKind;
                state.Elapsed=1.0f;
                if(state.Pending==-2)NativeSignalScheduler83.ResetOwner(state);
                state.Cache=0;
                state.CachedKind=uint.MaxValue;
                state.Pending=-1;
                continue;
            }
            state.Elapsed+=dt;
            if(!(state.Elapsed>0.5f))continue;
            state.Flags=slot.DirtyWord;
            if(state.Flags==0){counters.OwnEligibleClean++;continue;}
            counters.OwnEligibleDirty++;
            slot.DirtyWord=0;
            state.Flags=0;
            counters.OwnDirtyClears++;
            CompiledSignalDecision83 committed=decisions[slot.Index];
            if(committed.ReferenceKeepPrevious)
            {
                // Reference parity: the refresh is consumed but the aspect is not
                // updated (PerformLogic threw after the scheduler cleared the dirty word).
                uint keepWord=host.NextCompiledSignalRandomWord83();
                if(keepWord!=0)counters.OwnJitterDraws++;
                state.Elapsed=NativeSignalScheduler83.Negate(
                    NativeSignalScheduler83.Jitter(keepWord));
                counters.OwnRefreshes++;
                performed++;
                continue;
            }
            LoadCommitted(slot,committed,effects[slot.Index]);
            uint word=host.NextCompiledSignalRandomWord83();
            if(word!=0)counters.OwnJitterDraws++;
            state.Elapsed=NativeSignalScheduler83.Negate(NativeSignalScheduler83.Jitter(word));
            state.Flags=slot.DirtyWord;
            if(state.Flags!=0)counters.OwnSurvivingDirtyWrites++;
            counters.OwnRefreshes++;
            performed++;
        }
        var states=new List<GslSignalState>(slots.Count);
        var schedules=new Dictionary<int,GslNativeSignalSchedule>(slots.Count);
        foreach(CompiledSignalSlot83 slot in slots)
        {
            states.Add(new GslSignalState
            {
                Index=slot.Index,
                State=slot.CurrentState,
                Decided=slot.Decided,
                Lit=slot.Lit,
                Reason=slot.Reason,
                Color=slot.Colour,
                NativeLampEnabled83=slot.NativeLampEnabled,
            });
            schedules[slot.Index]=new GslNativeSignalSchedule
            {
                Flags=slot.Schedule.Flags,
                Pending=slot.Schedule.Pending,
                PendingKind=slot.Schedule.PendingKind,
                Elapsed=slot.Schedule.Elapsed,
                OwnerState=slot.Schedule.OwnerState,
                OwnerKind=slot.Schedule.OwnerKind,
                Cache=slot.Schedule.Cache,
                CachedKind=slot.Schedule.CachedKind,
            };
        }
        int decided=0;
        foreach(GslSignalState published in states)if(published.Decided)decided++;
        counters.LastDecided=decided;
        if(decided<counters.MinDecided)counters.MinDecided=decided;
        host.ApplyCompiledSignalFrame83(states,schedules,performed);
        counters.OwnPublications++;
        long ownThreadDelta=GC.GetAllocatedBytesForCurrentThread()-ownThreadStart;
        counters.AllocBytesOwnThreadBatch+=ownThreadDelta;
        if(ownThreadDelta>counters.AllocBytesOwnThreadBatchMax)
            counters.AllocBytesOwnThreadBatchMax=ownThreadDelta;
        counters.AllocBytesCommitPass+=ownThreadDelta-(ownThreadAfterDecide-ownThreadStart);
        long allocDelta=GC.GetTotalAllocatedBytes(false)-allocStart;
        counters.AllocBytesSignalBatch+=allocDelta;
        if(allocDelta>counters.AllocBytesSignalBatchMax)counters.AllocBytesSignalBatchMax=allocDelta;
        counters.GcGen0SignalBatch+=GC.CollectionCount(0)-gen0Start;
        counters.GcGen1SignalBatch+=GC.CollectionCount(1)-gen1Start;
        counters.GcGen2SignalBatch+=GC.CollectionCount(2)-gen2Start;
        double pauseDelta=GC.GetTotalPauseDuration().TotalMilliseconds-pauseStart;
        counters.GcPauseMsSignalBatch+=pauseDelta;
        if(pauseDelta>counters.GcPauseMsSignalBatchMax)counters.GcPauseMsSignalBatchMax=pauseDelta;
        return true;
    }

    [ThreadStatic] private static System.Text.StringBuilder? primeSignature93;
    private void PrimeDirty(GslHost host)
    {
        // Port dependency signature: approach decisions consume native velocity
        // as well as occupancy. A train can stop without changing rounded pose.
        // This is not a reconstruction of the original native invalidation hook.
        // build93-fix1: reused builder, span-formatted numbers, string only on change.
        var signature=primeSignature93??=new System.Text.StringBuilder();signature.Clear();
        Span<char> number93=stackalloc char[64];
        TrainSim? sim=host.NativeServiceWorld;
        if(sim is not null)
            for(int t=0;t<sim.Trains.Count;t++)
            {
                Train train=sim.Trains[t];
                if(train.Consumed)continue;
                signature.Append(t).Append(':');
                foreach(TrainVehicle vehicle in train.Vehicles)
                {
                    int edge=vehicle.Pose.Edge;
                    float fraction=0f;
                    if(edge>=0&&edge<sim.Network.EdgeCount)
                    {
                        float length=sim.Network.Edge(edge).Length;
                        if(length>1e-3f)fraction=Math.Clamp(vehicle.Pose.S,0f,length)/length;
                    }
                    signature.Append('(').Append(edge).Append(',')
                        .Append(Math.Round(fraction,3).TryFormat(number93,out int written93,"R",CultureInfo.InvariantCulture)?number93[..written93]:Math.Round(fraction,3).ToString("R",CultureInfo.InvariantCulture).AsSpan())
                        .Append(',').Append(BitConverter.SingleToUInt32Bits(NativeSignalApproachPolicy83.VehicleVelocity(
                            vehicle.SourceGeometry?.Motion.HasPhysics==false?null:sim.MotionSample(vehicle))))
                        .Append(')');
                }
                signature.Append(';');
            }
        if(!dirtyPrimed)
        {
            dirtyPrimed=true;
            occupancySignature=signature.ToString();
            foreach(CompiledSignalSlot83 slot in slots)slot.DirtyWord|=1u;
            return;
        }
        if(occupancySignature is null||!signature.Equals(occupancySignature.AsSpan()))
        {
            // Invalidate the port's cached decisions when an input changes.
            occupancySignature=signature.ToString();
            foreach(CompiledSignalSlot83 slot in slots)slot.DirtyWord|=1u;
        }
    }

    private void LoadCommitted(CompiledSignalSlot83 slot,CompiledSignalDecision83 decision,
        CompiledSignalEffects83 effect)
    {
        slot.Decided=true;
        slot.CurrentState=decision.State;
        slot.Reason=decision.Reason;
        var config=slot.Config!;
        var colour=config.LampColour(decision.State);
        if(config.DefaultAdmission)
        {
            // The original MOSignal constructor store (454=1): this family is lit
            // independent of the script lamp rows, and publishes no colour.
            slot.Colour=Vector3.Zero;
            slot.Lit=true;
        }
        else if(colour is{} rgb)
        {
            slot.Colour=rgb;
            slot.Lit=true;
        }
        else
        {
            slot.Colour=Vector3.Zero;
            slot.Lit=false;
        }
        slot.HintKey=effect.HintKey;
        slot.HintKind=effect.HintKind;
        slot.JunctionKey=effect.JunctionKey;
        counters.EffectsApplied+=effect.HintKey is null?0:1;
        counters.EffectsApplied+=effect.JunctionKey is null?0:1;
        if(effect.HintKey is not null||effect.JunctionKey is not null)counters.DirtyWrites++;
        // Aspect publication: pending owner kind becomes the decided state; a changed
        // kind resets the owner exactly as the reference scheduler does (0x367720).
        slot.Schedule.PendingKind=(uint)decision.State;
        if(slot.Schedule.OwnerKind!=(uint)decision.State)
        {
            slot.Schedule.OwnerKind=(uint)decision.State;
            NativeSignalScheduler83.ResetOwner(slot.Schedule);
            counters.EffectsApplied++;
        }
    }

    public string Describe()
        =>$"compiled-signals[{Mode}] scope={scopeCount}/{registered} "+
          $"(default {defaultSignals}, config {configuredSignals}) frames={counters.Frames} "+
          $"bodies={counters.Bodies} unsupported={counters.BodiesUnsupported} "+
          $"begin={counters.QueriesBegin} next={counters.QueriesNext} facing={counters.QueriesFacing} "+
          $"effects={counters.EffectsApplied} bodyMs={counters.BodyMs:F2} "+
          $"referenceMs={counters.ReferenceMs:F2} refreshes={counters.ReferenceRefreshes} "+
          $"matches={counters.Matches} mismatches={counters.Mismatches}";

    /// <summary>Write the counter document. Called on dispose and after a named
    /// refusal so a refused run still leaves attributable numbers.</summary>
    public void WriteSummary()
    {
        if(summaryPath is null)return;
        try
        {
            string? directory=Path.GetDirectoryName(summaryPath);
            if(!string.IsNullOrEmpty(directory))Directory.CreateDirectory(directory);
            var document=new Dictionary<string,object?>
            {
                ["schema"]="compiled-signal-runtime83/1",
                ["mode"]=Mode.ToString(),
                ["scope"]=scopeCount,
                ["registered"]=registered,
                ["defaultSubset"]=defaultSignals,
                ["configured"]=configuredSignals,
                ["mapping"]="signal.gsl entry14 extracted table + entry18 five-branch body (tools/extract-nearest-state.py)",
                ["counters"]=counters.ToJson(),
            };
            File.WriteAllText(summaryPath,JsonSerializer.Serialize(document,new JsonSerializerOptions{WriteIndented=true}));
        }
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
}





