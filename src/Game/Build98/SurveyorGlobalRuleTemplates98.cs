using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal static partial class SurveyorGlobalRuleTemplates98
{
    private sealed record Template(JsonElement Descriptor, JsonElement Source, string[] Categories, bool AcceptsChildren);
    private static readonly IReadOnlyDictionary<string, Template> Templates = ReadTemplates();

    internal const string ProgressiveList = "-18:1202:0";
    internal const string RandomList = "-18:1203:0";
    internal const string ResetList = "-18:1204:0";
    internal const string ProgressMode = "progressive-list-rule.progress-mode";
    internal const string CouplerMasks = "-18:1255:0";

    internal static bool IsAdditionalList(string identity) => identity is ProgressiveList or RandomList or ResetList;
    internal static bool IsDirectTemplate(string identity) => IsAdditionalList(identity) || NavigationRules98.OwnsAsset(identity) ||
        identity is CouplerMasks or SessionModeRules98.ControlAsset or SessionModeRules98.RealismAsset or
            ObjectiveRules98.NewAsset or ObjectiveRules98.ClearAsset or ObjectiveRules98.RemoveAsset or HelperIconScaleRule98.Asset or
            WaitCameraRule98.Asset or CouplerBreakageCheck98.Asset or CouplerBreakageHudRule98.Asset or
            DriverHudRules98.MainMenuAsset or DriverHudRules98.IconAsset or WaitHudClickRule98.Asset or DisabledHudNotifyRule98.Asset or
            DriverCommandRules98.CheckAsset or DriverCommandRules98.FilterAsset or WaitDriverRules98.DriverAsset or
            WaitWaybillRule98.Asset or MultiResourceRule98.Asset or LegacyHtmlRule98.Asset or StationVisitRule98.Asset or TriggerRule98.Asset or LoadSessionRule98.Asset or TimetableRule98.Asset or InputTableRule98.Asset or PowerStationRule98.Asset or DeveloperRules98.CustomAsset or DeveloperRules98.InspectorAsset or MultiplayerRule98.Asset or LegacyHtmlRule98.VideoAsset or MapViewTransitionRule98.Asset;

    private static Dictionary<string, Template> ReadTemplates()
    {
        var templates = JsonSerializer.Deserialize<Dictionary<string, Template>>(SourceJson,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!;
        // Empty SetProperties followed by GetProperties in additional-list-original-r5.
        AddList(ProgressiveList, "Progressive List", "ProgressiveListRule", "progressivelistrule.gs",
            new() { ["progressive-list-rule.progress"] = [0], [ProgressMode] = [0] });
        AddList(RandomList, "Random List", "RandomListRule", "randomlistrule.gs",
            new() { ["random-list-rule.random-child"] = [0] });
        AddList(ResetList, "Reset List", "ResetListRule", "resetlistrule.gs", new());
        AddDirect(CouplerMasks, "Set Coupler Masks", "SetCouplerMasksRule", "setcouplermasksrule.gs",
            SurveyorCouplerMasks98.Fresh(), acceptsChildren: false);
        AddDirect(SessionModeRules98.ControlAsset, "Control Type", SessionModeRules98.ControlClass, "behaviour.gs",
            SessionModeRules98.Fresh(SessionModeRules98.ControlField, 2), acceptsChildren: false);
        AddDirect(SessionModeRules98.RealismAsset, "Derailment Realism", SessionModeRules98.RealismClass, "realismrule.gs",
            SessionModeRules98.Fresh(SessionModeRules98.RealismField, 0), acceptsChildren: false);
        AddDirect(ObjectiveRules98.NewAsset, "Objective New", ObjectiveRules98.NewClass, "objectivenew.gs",
            ObjectiveRules98.Fresh(ObjectiveRules98.NewAsset), acceptsChildren: false);
        AddDirect(ObjectiveRules98.ClearAsset, "Objective Clear", ObjectiveRules98.ClearClass, "objectiveclear.gs",
            ObjectiveRules98.Fresh(ObjectiveRules98.ClearAsset), acceptsChildren: false);
        AddDirect(ObjectiveRules98.RemoveAsset, "Objective Remove", ObjectiveRules98.RemoveClass, "objectiveremove.gs",
            ObjectiveRules98.Fresh(ObjectiveRules98.RemoveAsset), acceptsChildren: false);
        AddDirect(HelperIconScaleRule98.Asset, "Set Helper Icon Size", HelperIconScaleRule98.Class, "sethelpericonsizerule.gs",
            HelperIconScaleRule98.Fresh(), acceptsChildren: false);
        AddDirect(WaitCameraRule98.Asset, "Wait for Camera View Mode", WaitCameraRule98.Class,
            "waitforcameraviewmode.gs", WaitCameraRule98.Fresh(), acceptsChildren: true);
        AddDirect(CouplerBreakageCheck98.Asset, "Coupler Breakage Check", CouplerBreakageCheck98.Class,
            "couplerbreakagecheckrule.gs", CouplerBreakageCheck98.Fresh(), acceptsChildren: true);
        AddDirect(CouplerBreakageHudRule98.Asset, "Coupler Breakage HUD", CouplerBreakageHudRule98.Class,
            "couplerbreakagerule.gs", CouplerBreakageHudRule98.Fresh(), acceptsChildren: false);
        AddDirect(DriverHudRules98.MainMenuAsset, "Driver Main Menu Options", DriverHudRules98.MainMenuClass,
            "drivermainmenuoptions.gs", DriverHudRules98.FreshMainMenu(), acceptsChildren: false);
        AddDirect(DriverHudRules98.IconAsset, "Enable/Disable HUD Icons", DriverHudRules98.IconClass,
            "enabledisablehudicons.gs", DriverHudRules98.FreshIcons(), acceptsChildren: false);
        AddDirect(WaitHudClickRule98.Asset, "Wait for Click on HUD Icon", WaitHudClickRule98.Class,
            "waitforclickonhudicon.gs", WaitHudClickRule98.Fresh(), acceptsChildren: true);
        AddDirect(DisabledHudNotifyRule98.Asset, "Disabled HUD Icon Notification", DisabledHudNotifyRule98.Class,
            "disabledhudiconnotify.gs", DisabledHudNotifyRule98.Fresh(), acceptsChildren: true);
        AddDirect(NavigationRules98.DisplayAsset, "Navigation Display", NavigationRules98.DisplayClass,
            "navdisplay.gs", NavigationRules98.Fresh(NavigationRules98.DisplayAsset), acceptsChildren: true);
        AddDirect(NavigationRules98.CheckAsset, "Navigation Set Check", NavigationRules98.CheckClass,
            "navsetcheck.gs", NavigationRules98.Fresh(NavigationRules98.CheckAsset), acceptsChildren: true);
        AddDirect(NavigationRules98.ClearAsset, "Navigation Set Clear", NavigationRules98.ClearClass,
            "navsetclear.gs", NavigationRules98.Fresh(NavigationRules98.ClearAsset), acceptsChildren: true);
        AddDirect(NavigationRules98.VisibilityAsset, "Navigation Set Hide/Show", NavigationRules98.VisibilityClass,
            "navsethide.gs", NavigationRules98.Fresh(NavigationRules98.VisibilityAsset), acceptsChildren: true);
        AddDirect(DriverCommandRules98.CheckAsset, "Driver Command Check", DriverCommandRules98.CheckClass,
            "drivercommandcheckrule.gs", DriverCommandRules98.Fresh(DriverCommandRules98.CheckAsset), acceptsChildren: true);
        AddDirect(DriverCommandRules98.FilterAsset, "Enable/Disable Driver Commands", DriverCommandRules98.FilterClass,
            "enabledisabledrivercommands.gs", DriverCommandRules98.Fresh(DriverCommandRules98.FilterAsset), acceptsChildren: false);
        AddDirect(WaitDriverRules98.DriverAsset, "Wait for Driver On/Off Train", WaitDriverRules98.DriverClass,
            "waitfordriveronofftrain.gs", WaitDriverRules98.FreshDriver(), acceptsChildren: true);
        AddDirect(WaitWaybillRule98.Asset, "Wait on Waybill Screen/Main Screen", WaitWaybillRule98.Class,
            "waitwaybillscreen.gs", WaitWaybillRule98.Fresh(), acceptsChildren: true);
        AddDirect(MultiResourceRule98.Asset, "Multiple Resource Check", MultiResourceRule98.Class,
            "multiresourcecheckrule.gs", MultiResourceRule98.Fresh(), acceptsChildren: true);
        AddDirect(LegacyHtmlRule98.Asset, "Display HTML", LegacyHtmlRule98.Class,
            "behaviour.gs", LegacyHtmlRule98.Fresh(), acceptsChildren: false);
        AddDirect(StationVisitRule98.Asset, "Station Visited Check Rule", StationVisitRule98.Class,
            "industryvisitedcheckrule.gs", StationVisitRule98.Fresh(), acceptsChildren: true);
        AddDirect(TriggerRule98.Asset, "Trigger Rule", TriggerRule98.Class,
            "triggerrule.gs", TriggerRule98.Fresh(), acceptsChildren: true);
        AddDirect(LoadSessionRule98.Asset, "Load Session", LoadSessionRule98.Class,
            "loadsession.gs", LoadSessionRule98.Fresh(), acceptsChildren: false);
        AddDirect(TimetableRule98.Asset, "Schedule Rule", TimetableRule98.Class,
            "schedulerule.gs", TimetableRule98.Fresh(), acceptsChildren: false);
        AddDirect(InputTableRule98.Asset, "InputTable", InputTableRule98.Class,
            "worktable.gs", InputTableRule98.Fresh(), acceptsChildren: false);
        AddDirect(PowerStationRule98.Asset, "Power Station Rule", PowerStationRule98.Class,
            "test.gs", PowerStationRule98.Fresh(), acceptsChildren: false);
        AddDirect(DeveloperRules98.CustomAsset, "Custom Script", DeveloperRules98.CustomClass,
            "customscript.gs", DeveloperRules98.Fresh(), acceptsChildren: false);
        AddDirect(DeveloperRules98.InspectorAsset, "GenericTreeNode Debug Window", DeveloperRules98.InspectorClass,
            "generictreenodewindow.gs", DeveloperRules98.Fresh(), acceptsChildren: false);
        AddDirect(MultiplayerRule98.Asset, "Multiplayer Rule", MultiplayerRule98.Class,
            "multiplayerrule.gs", MultiplayerRule98.Fresh(), acceptsChildren: false);
        AddDirect(LegacyHtmlRule98.VideoAsset, "Display Video", LegacyHtmlRule98.VideoClass,
            "behaviour.gs", LegacyHtmlRule98.Fresh(), acceptsChildren: false);
        AddDirect(MapViewTransitionRule98.Asset, MapViewTransitionRule98.Title, MapViewTransitionRule98.Class,
            "mapviewtransition98", MapViewTransitionRule98.Fresh(), acceptsChildren: false);
        return templates;

        void AddList(string identity, string name, string scriptClass, string script,
            Dictionary<string, int[]> classProperties)
        {
            var instance = new Dictionary<string, int[]> { ["scenariobehavior.stateflags"] = [1] };
            foreach (var (key, value) in classProperties)
                instance.Add(key, value);
            AddDirect(identity, name, scriptClass, script, JsonSerializer.SerializeToElement(instance), acceptsChildren: true);
        }

        void AddDirect(string identity, string name, string scriptClass, string script,
            JsonElement instance, bool acceptsChildren)
        {
            if (!CompiledAuthoredClassContracts83.TryGet(scriptClass, out var contract))
                throw new InvalidDataException("The authored rule has no source contract.");
            string librarySha256 = contract.LibrarySha256;
            var descriptor = new
            {
                scriptClass, resolvedScriptAsset = identity, librarySha256, libraryScript = script,
                stateFlags = instance.TryGetProperty("scenariobehavior.stateflags", out var state)
                    ? state : JsonSerializer.SerializeToElement(new[] { 1 })
            };
            var source = new
            {
                kuid = identity[..identity.LastIndexOf(':')], name, kind = "behavior",
                script = scriptClass, revision = 0, scriptClass, resolvedScriptAsset = identity,
                compiledLibrary = new { script, sha256 = librarySha256 },
                keys = instance.EnumerateObject().Select(field => field.Name).ToArray(), instance,
                executed = false, resolved = (string?)null, parent = (int?)null, children = Array.Empty<int>()
            };
            templates.Add(identity, new(JsonSerializer.SerializeToElement(descriptor),
                JsonSerializer.SerializeToElement(source), acceptsChildren ? ["containerRules"] : [], acceptsChildren));
        }
    }

    internal static bool Contains(string identity) => Templates.ContainsKey(identity);
    internal static JsonElement Descriptor(string identity) => Templates[identity].Descriptor;
    internal static JsonElement Source(string identity) => Templates[identity].Source;
    internal static bool IsCategory(string identity,string category) => Templates[identity].Categories.Contains(category);
    internal static bool AcceptsChildren(string identity) => Templates[identity].AcceptsChildren;

    internal static SurveyorRule93 FreshRule(string identity, (int Width, int Height)? display = null)
    {
        var source = Source(identity);
        var instance = source.GetProperty("instance");
        if (identity == "61392:2005:13" && display is { } size)
        {
            // The original timed window's SetProperties uses the current display
            // dimensions when its four stored bounds are absent during Add.
            var values = JsonNode.Parse(instance.GetRawText())!.AsObject();
            values["left"] = new JsonArray(size.Width / 4);
            values["top"] = new JsonArray(size.Height / 4);
            values["width"] = new JsonArray(size.Width / 2);
            values["height"] = new JsonArray(size.Height / 2);
            instance = JsonSerializer.SerializeToElement(values);
        }
        return new("", source.GetProperty("script").GetString() ?? "",
            source.GetProperty("kuid").GetString()!, instance, -1);
    }

    internal static HashSet<string> AvailableFromCatalogue98(CompiledSessionCatalog83 catalogue)
    {
        static object Binding(CompiledSessionProgram83 program) => new
        {
            program.ProgramKey, program.ScriptClass, program.LibrarySha256, program.ContentSha256, program.UnsupportedCodes,
        };
        return Available(JsonSerializer.SerializeToUtf8Bytes(new
        {
            programs = catalogue.Programs.Select(Binding),
            blockedPrograms = catalogue.BlockedPrograms.Select(Binding),
        }, CompiledSessionCatalog83.JsonOptions));
    }

    internal static HashSet<string> Available(byte[] catalogueBytes)
    {
        using var catalogue = JsonDocument.Parse(catalogueBytes);
        var programs = catalogue.RootElement.GetProperty("programs").EnumerateArray()
            .ToDictionary(program => program.GetProperty("programKey").GetString()!, StringComparer.Ordinal);
        var blocked = catalogue.RootElement.TryGetProperty("blockedPrograms", out var unsupported)
            ? unsupported.EnumerateArray().ToDictionary(program => program.GetProperty("programKey").GetString()!, StringComparer.Ordinal)
            : new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        return Templates.Where(pair =>
        {
            var descriptor = pair.Value.Descriptor;
            string? key = descriptor.TryGetProperty("programKey", out var programKey) ? programKey.GetString() : null;
            if (key is null)
            {
                if (IsDirectTemplate(pair.Key))
                    return CompiledSessionRuntime83.HasAuthoredDirectSource98(
                        descriptor.Deserialize<CompiledSessionRuleDescriptor83>(CompiledSessionCatalog83.JsonOptions)!);
                return pair.Key == "47662:20002:2" && AvailableNativeSignal(descriptor, blocked);
            }
            return programs.TryGetValue(key, out var program) &&
                program.GetProperty("contentSha256").GetString() == descriptor.GetProperty("programSha256").GetString() &&
                program.GetProperty("librarySha256").GetString() == descriptor.GetProperty("librarySha256").GetString() &&
                program.GetProperty("scriptClass").GetString() == descriptor.GetProperty("scriptClass").GetString() &&
                program.GetProperty("unsupportedCodes").GetArrayLength() == 0;
        }).Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
    }

    private static bool AvailableNativeSignal(JsonElement descriptor, IReadOnlyDictionary<string, JsonElement> blocked)
    {
        string className = descriptor.GetProperty("scriptClass").GetString()!;
        string? library = descriptor.GetProperty("librarySha256").GetString();
        return CompiledSessionRuntime83.HasDirectNativeRule98(className, library) &&
            descriptor.GetProperty("blockedProgramKey").GetString() is { } sourceKey &&
            blocked.TryGetValue(sourceKey, out var source) &&
            source.GetProperty("scriptClass").GetString() == className &&
            source.GetProperty("librarySha256").GetString() == library &&
            descriptor.GetProperty("refusal").GetString() == "M5-UNSUPPORTED-CONSTRUCT" &&
            descriptor.GetProperty("refusalDetail").GetString() == "M5-UNRESOLVED-BRANCH" &&
            source.GetProperty("unsupportedCodes").GetArrayLength() == 1 &&
            source.GetProperty("unsupportedCodes")[0].GetString() == "M5-UNRESOLVED-BRANCH";
    }

    internal static void RequireSaved(SurveyorRuleGraph93 graph, IReadOnlySet<string> available)
    {
        if (graph.Nodes.Any(node => node.GlobalRule98 is { } identity && !available.Contains(identity)))
            throw new InvalidDataException("A saved rule's exact original program is absent from the current catalogue.");
    }
}
