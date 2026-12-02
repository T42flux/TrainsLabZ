#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Globalization;
using System.Text.RegularExpressions;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record RuleArt98(string Title,string Description,string? Icon);
    private sealed record RuleRow98(string Title,string Description,string? Icon,int Depth);
    private sealed record RuleProperty98(string Key,string Title,int Maximum,string? OptionPrefix=null,
        bool Advance=false,int Minimum=0,bool Text=false,bool NumericText=false);
    private sealed record RuleText98(string Text,RuleProperty98? Field=null,bool? Checked=null,int? RadioValue=null,
        bool SourceCheckbox=false,bool Gold=false,QuickDriveSavedVehicle[]? Consist=null,string? Picture=null,
        bool White=false,float PictureWidth=32,float PictureHeight=32,string? EditKey=null,bool Divider=false,
        float CellWidth=0,bool HangingIndent=false,SurveyorOrderQueue98? Orders=null);
    private const string CleanupDelayKey98="cleanupderailedtrainsrule.delay";
    private const string CustomHudRuleKey98="displaycustomhud.showhud";
    private const string OrderedRepeatsKey98="ordered-list-rule.repeats";
    private const string EndScenarioFadeKey98="endscenariorule.fadetime";
    private const string CompletionPercentKey98="tutorialcompleterule.complete";
    // Original common.gs selects 24 when installation right 12 returns true.
    private const float RuleRadioSize98=24;
    private IReadOnlyDictionary<string,RuleArt98>? _ruleArt98;
    private Dictionary<string,Dictionary<string,string>>? _rulePropertyStrings98;
    private Dictionary<string,int>? _rulePickerOrder98;
    private Dictionary<string,JsonElement>? _freshRuleDefaults98;
    private static readonly string[] RuleMoveArt98=["indent","outdent","moveup","movedn"];
    private static readonly string[] RuleMoveStates98=["off","on","glo"];

    private JsonElement SessionRuleDefaults98(string identity)
    {
        if(_freshRuleDefaults98 is null)
        {
            string path=Path.Combine(_options.AssetsDir,"ui","profile-rules","fresh-defaults.json");
            _freshRuleDefaults98=File.Exists(path)
                ? JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(File.ReadAllBytes(path)) ?? new()
                : new();
        }
        return _freshRuleDefaults98.TryGetValue(identity,out var captured) ? captured
            : SurveyorGlobalRuleTemplates98.Contains(identity)
                ? SurveyorGlobalRuleTemplates98.Source(identity).GetProperty("instance") : default;
    }

    private Dictionary<string,string>? SessionRulePropertyStrings98(string identity)
    {
        if(_rulePropertyStrings98 is null)
        {
            string path=Path.Combine(_options.AssetsDir,"ui","profile-rules","property-strings.json");
            _rulePropertyStrings98=File.Exists(path)
                ? JsonSerializer.Deserialize<Dictionary<string,Dictionary<string,string>>>(File.ReadAllBytes(path)) ?? new()
                : new();
        }
        return _rulePropertyStrings98.GetValueOrDefault(identity);
    }

    // The limits and serialized tags are defined by the installed GSL rule classes.
    private static RuleProperty98[] SessionRuleProperties98(string identity) => identity switch
    {
        "-3:10089:0" or HighlandRetainedSessionRules98.WeatherAsset =>
        [
            new("weatherrule.type","weather_cond_name",7,"weather_list_"),
            new("weatherrule.changeability","weather_chng_name",2,"changeability_list_")
        ],
        "-3:10113:0" or HighlandRetainedSessionRules98.TimeAsset =>
        [
            new("timeraterule.hour","time_hour_name",23),
            new("timeraterule.mins","time_mins_name",59),
            new("timeraterule.rate","time_rate_name",15,"time_rate_")
        ],
        "-16:2033:0" => [new(OrderedRepeatsKey98,"repeats_name",10000)],
        "-18:1201:0" => [new("simultaneous-list-rule.simultaneous-mode","description",2,"description_mode",Advance:true)],
        "-19:12198:0" =>
        [
            new(EndScenarioFadeKey98,"fadetime_name",int.MaxValue,Minimum:int.MinValue,NumericText:true),
            new("endscenariorule.restart","restart_name",1,Advance:true)
        ],
        "447264:1011:0" => [new(CompletionPercentKey98,"complete_name",100)],
        "122381:10016:1" => [new("time","time",10000),new("variation","variation",10000)],
        "122381:10008:2" => [new("time","str_property_name_time",0,Text:true)],
        "-3:10200:0" =>
        [
            new("penaltyrule.modifieraction","property-name0",2,"property-action"),
            new("penaltyrule.modifieramount","property-name1",10000,Minimum:1),
            new("penaltyrule.modifiertime","property-name2",60,Minimum:1),
            new("penaltyrule.modifiervariable","property-name3",0,Text:true)
        ],
        "-3:10198:0" =>
        [
            new("modifyscorerule.modifieraction","property-name0",2,"property-action-list"),
            new("modifyscorerule.modifieramount","property-name1",10000),
            new("modifyscorerule.modifiervariable","property-name2",0,Text:true),
            new("modifyscorerule.minimum","property-name3",int.MaxValue,Minimum:int.MinValue,NumericText:true),
            new("modifyscorerule.maximum","property-name4",int.MaxValue,Minimum:int.MinValue,NumericText:true),
            new("modifyscorerule.hasminimum","",1,Advance:true),
            new("modifyscorerule.hasmaximum","",1,Advance:true),
            new("modifyscorerule.undoaction","",1,Advance:true)
        ],
        "-3:10299:0" =>
        [
            new("variablecheckrule.checkaction","property-name0",5,"check-action"),
            new("variablecheckrule.checkamount","property-name1",10000,Minimum:1),
            new("variablecheckrule.checkvariable","property-name3",0,Text:true),
            new("variablecheckrule.m_pollingbehavior","",1,Advance:true)
        ],
        "-16:10212:0" =>
        [
            new("startupoptions.controlmethod","Control method",2,"control_",Advance:true),
            new("startupoptions.weathertype","weather_cond_name",7,"weather_list_"),
            new("startupoptions.changeability","weather_chng_name",2,"changeability_list_"),
            new("startupoptions.hour","time_hour_name",23),
            new("startupoptions.mins","time_mins_name",59),
            new("startupoptions.rate","time_rate_name",15,"time_rate_"),
            new("startupoptions.derailtype","derail_type_name",2,"derail_list_"),
            new("startupoptions.showonscreenhelp","onscreen_help_name",1,Advance:true),
            new("startupoptions.usemetric","units_name",2,"units_desc_",Advance:true)
        ],
        "60850:89003:1" =>
        [
            new("cleanupderailedtrainsrule.hours","hours_name",23),
            new("cleanupderailedtrainsrule.minutes","minutes_name",59),
            new("cleanupderailedtrainsrule.seconds","seconds_name",59)
        ],
        _ => []
    };

    private static int RuleInteger98(int value,int maximum) => value>=0 && value<=maximum ? value : 0;

    private static float CompletionRuleValue98(string key,int value)
        =>key==CompletionPercentKey98?(float)value/100f:(float)value;

    private static int ReadCompletionRuleValue98(SurveyorRule93 rule,string key)
    {
        if(!rule.Instance.TryGetProperty(key,out var value))return 0;
        if(value.ValueKind==JsonValueKind.Array)value=value[0];
        float number=value.GetSingle();
        if(key==CompletionPercentKey98)number=number*100f+.5f;
        return (int)Math.Clamp((double)number,int.MinValue,int.MaxValue);
    }

    private static int RuleIntegerText98(string text) => SourceAuthoredTimeCheck89.ReadInteger(text);

    private static int CleanupDelayPart98(int delay,string key) => key switch
    {
        "cleanupderailedtrainsrule.hours" => delay/3600,
        "cleanupderailedtrainsrule.minutes" => (delay/60)%60,
        _ => delay%60
    };

    private static int ChangeCleanupDelay98(int delay,string key,int value)
    {
        // The original numeric dialog allows 59. The rule's setter ignores 59 in the two smaller fields.
        int hours=delay/3600, minutes=(delay/60)%60, seconds=delay%60;
        if(value>=0)
        {
            if(key=="cleanupderailedtrainsrule.hours"&&value<24)hours=value;
            if(key=="cleanupderailedtrainsrule.minutes"&&value<59)minutes=value;
            if(key=="cleanupderailedtrainsrule.seconds"&&value<59)seconds=value;
        }
        return Math.Max(30,unchecked(3600*hours+60*minutes+seconds));
    }

    private static int ReadRuleProperty98(SurveyorRule93 rule,string key)
    {
        if(!rule.Instance.TryGetProperty(key,out var value))return 0;
        if(value.ValueKind==JsonValueKind.Array&&value.GetArrayLength()==1)value=value[0];
        return value.ValueKind switch
        {
            JsonValueKind.True => 1,
            JsonValueKind.Number when value.TryGetInt32(out int number) => number,
            JsonValueKind.Number when key==CleanupDelayKey98 && value.TryGetDouble(out double delay) &&
                delay>=int.MinValue&&delay<=int.MaxValue => (int)delay,
            _ => 0
        };
    }

    private static string ReadRuleText98(SurveyorRule93 rule,string key)
    {
        if(!rule.Instance.TryGetProperty(key,out var value))return "";
        if(value.ValueKind==JsonValueKind.Array&&value.GetArrayLength()==1)value=value[0];
        return value.ValueKind==JsonValueKind.String?value.GetString()??"":"";
    }

    private IReadOnlyDictionary<string,RuleArt98> SessionRuleArt98()
    {
        if (_ruleArt98 is not null) return _ruleArt98;
        string catalog=Path.Combine(_options.AssetsDir,"ui","profile-rules","catalog.json");
        var art=File.Exists(catalog)
            ? JsonSerializer.Deserialize<Dictionary<string,RuleArt98>>(File.ReadAllBytes(catalog),
                new JsonSerializerOptions { PropertyNameCaseInsensitive=true }) ?? new()
            : new Dictionary<string,RuleArt98>();
        art.TryAdd(SurveyorGlobalRuleTemplates98.ProgressiveList,
            new("Progressive List", "Runs the next child rule each time the list starts.", null));
        art.TryAdd(SurveyorGlobalRuleTemplates98.RandomList,
            new("Random List", "Picks one child rule to run and finishes when that child finishes.", null));
        art.TryAdd(SurveyorGlobalRuleTemplates98.ResetList,
            new("Reset List", "Starts all child rules and restarts each one when it finishes.", null));
        art.TryAdd(SurveyorGlobalRuleTemplates98.CouplerMasks,
            new("Set Coupler Masks", "Controls which ends of a vehicle can couple or uncouple.", null));
        art.TryAdd(SessionModeRules98.ControlAsset, new("Control Type", "Choose how the player drives trains.", null));
        art.TryAdd(SessionModeRules98.RealismAsset, new("Derailment Realism", "Choose the derailment level.", null));
        art.TryAdd(ObjectiveRules98.NewAsset, new("Objective New", "Add or update a session objective.", null));
        art.TryAdd(ObjectiveRules98.ClearAsset, new("Objective Clear", "Clear the session objectives.", null));
        art.TryAdd(ObjectiveRules98.RemoveAsset, new("Objective Remove", "Remove a session objective by its ID.", null));
        art.TryAdd(HelperIconScaleRule98.Asset, new("Set Helper Icon Size", "Set the size of the in-world helper icons.", null));
        art.TryAdd(WaitCameraRule98.Asset, new("Wait for Camera View Mode", "Wait for a camera mode or vehicle.", null));
        art.TryAdd(CouplerBreakageCheck98.Asset, new("Coupler Breakage Check", "Checks for breaking couplers.", null));
        art.TryAdd(CouplerBreakageHudRule98.Asset, new("Coupler Breakage HUD", "Controls coupler breakage options", null));
        art.TryAdd(DriverHudRules98.MainMenuAsset, new("Driver Main Menu Options", "Show or hide the Driver menu bar.", null));
        art.TryAdd(DriverHudRules98.IconAsset, new("Enable/Disable HUD Icons", "Enable or disable selected Driver controls.", null));
        art.TryAdd(WaitHudClickRule98.Asset, new("Wait for Click on HUD Icon", "Wait for a selected Driver control.", null));
        art.TryAdd(DisabledHudNotifyRule98.Asset, new("Disabled HUD Icon Notification", "Waits for a disabled HUD Panel icon to be clicked", null));
        art.TryAdd(NavigationRules98.DisplayAsset, new("Navigation Display", "Creates a navigation point set for display in Driver", null));
        art.TryAdd(NavigationRules98.CheckAsset, new("Navigation Set Check", "Checks if a navigation point set is complete/incomplete", null));
        art.TryAdd(NavigationRules98.ClearAsset, new("Navigation Set Clear", "Clears set of navigation points in Driver", null));
        art.TryAdd(NavigationRules98.VisibilityAsset, new("Navigation Set Hide/Show", "Shows or hides a set of navigation points in Driver", null));
        art.TryAdd(DriverCommandRules98.CheckAsset, new("Driver Command Check", "Verifies the driver commands of a driver character.", null));
        art.TryAdd(DriverCommandRules98.FilterAsset, new("Enable/Disable Driver Commands", "Enable or disable specific driver commands on certain drivers.", null));
        art.TryAdd(WaitDriverRules98.DriverAsset, new("Wait for Driver On/Off Train", "Waits for driver to be on/off a train/vehicle.", null));
        art.TryAdd(WaitWaybillRule98.Asset, new("Wait on Waybill Screen/Main Screen", "Waits for the Waybill window to open/close.", null));
        art.TryAdd(MultiResourceRule98.Asset, new("Multiple Resource Check", "Multiple resource check rule.", null));
        art.TryAdd(StationVisitRule98.Asset, new("Station Visited Check Rule", StationVisitRule98.Labels["description"], null));
        art.TryAdd(MultiplayerRule98.Asset, new("Multiplayer Rule", "Configure players, driver claims and shared orders.", null));
        art.TryAdd(LegacyHtmlRule98.VideoAsset, new("Display Video", "Open an authored video page.", null));
        art.TryAdd(DeveloperRules98.CustomAsset, new("Custom Script", "Base rule for an authored script class.", null));
        art.TryAdd(DeveloperRules98.InspectorAsset, new("GenericTreeNode Debug Window", "Inspect live trains and their drivers.", null));
        art.TryAdd(MapViewTransitionRule98.Asset, new(MapViewTransitionRule98.Title, "Set the zoom speeds for the Map View transition.", null));
        art.TryAdd(PowerStationRule98.Asset, new("Power Station Rule", "Tie industry production to a power station.", null));
        art.TryAdd(InputTableRule98.Asset, new("InputTable", "Store named entries for Driver commands.", null));
        art.TryAdd(TimetableRule98.Asset, new("Schedule Rule", "Assign a timetable to a locomotive.", null));
        art.TryAdd(LoadSessionRule98.Asset, new("Load Session", "Open a selected session in Driver.", null));
        art.TryAdd(TriggerRule98.Asset, new("Trigger Rule", "Run child rules when a train enters a trigger.", null));
        art.TryAdd(LegacyHtmlRule98.Asset, new("Display HTML", "Display a page from a HTML asset in a browser window.", null));
        return _ruleArt98=art;
    }

    private IReadOnlyDictionary<string,int> SessionRuleOrder98()
    {
        if(_rulePickerOrder98 is not null)return _rulePickerOrder98;
        string path=Path.Combine(_options.AssetsDir,"ui","profile-rules","picker-order.json");
        if(!File.Exists(path))return _rulePickerOrder98=new(StringComparer.Ordinal);
        using var order=JsonDocument.Parse(File.ReadAllBytes(path));
        return _rulePickerOrder98=order.RootElement.GetProperty("identities").EnumerateArray()
            .Select((identity,index)=>(Identity:identity.GetString()!,Index:index))
            .ToDictionary(row=>row.Identity,row=>row.Index,StringComparer.Ordinal);
    }

    private Dictionary<string, IReadOnlyDictionary<string, string>>? _navigationRuleStrings98;

    private IReadOnlyDictionary<string, string>? NavigationRuleStrings98(string identity)
    {
        if (_navigationRuleStrings98 is null)
        {
            var rows = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
            _navigationRuleStrings98 = rows;
            string path = Path.Combine(_options.AssetsDir, "backend", "script-assets-v1.json");
            try
            {
                using var catalogue = JsonDocument.Parse(File.ReadAllBytes(path));
                if (catalogue.RootElement.ValueKind != JsonValueKind.Object ||
                    !catalogue.RootElement.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Object)
                    return null;
                foreach (string key in new[] { NavigationRules98.DisplayAsset, NavigationRules98.VisibilityAsset,
                    NavigationRules98.ClearAsset, NavigationRules98.CheckAsset })
                {
                    if (!assets.TryGetProperty(key, out var source) || source.ValueKind != JsonValueKind.Object ||
                        !source.TryGetProperty("config", out var config) || config.ValueKind != JsonValueKind.Object ||
                        !config.TryGetProperty("string-table", out var strings) || strings.ValueKind != JsonValueKind.Object)
                        continue;
                    var table = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (var field in strings.EnumerateObject())
                        if (field.Value.ValueKind == JsonValueKind.String) table[field.Name] = field.Value.GetString()!;
                    string[] required = key switch
                    {
                        NavigationRules98.VisibilityAsset => ["description-param-visible", "description-param-invisible",
                            "lbl-main", "lbl-main-show", "lbl-main-hide", "property-name-set"],
                        NavigationRules98.CheckAsset => ["description-param-complete", "description-param-incomplete", "property-name-set"],
                        NavigationRules98.ClearAsset => ["lbl-main", "property-name-set"],
                        _ => ["lbl-heading", "lbl-id", "lbl-train-filter", "lbl-none", "lbl-mode", "lbl-mode-sequential",
                            "lbl-mode-sequential-skip", "lbl-mode-non-sequential", "lbl-trackmark", "lbl-icon", "lbl-text",
                            "property-name-id", "property-name-train", "property-name-trackmark", "property-name-icon", "property-name-text",
                            .. Enumerable.Range(0, 9).Select(slot => "lbl-icon-name-" + slot.ToString(CultureInfo.InvariantCulture))]
                    };
                    if (table.ContainsKey("description") && table.ContainsKey("description-invalid") &&
                        table.ContainsKey("lbl-select") && required.All(table.ContainsKey)) rows.Add(key, table);
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                // Retain the remaining rule editor when optional presentation data
                // is temporarily unreadable. A new ProfileEdit retries the catalogue.
                return null;
            }
        }
        return _navigationRuleStrings98.GetValueOrDefault(identity);
    }

    private string RuleDescription98(string identity,RuleArt98 source,SurveyorRule93 rule,string? sourceSession)
    {
        string description=source.Description;
        string IntegerText(string key) => ReadRuleProperty98(rule,key).ToString(CultureInfo.InvariantCulture);
        static string Format(string template,params string[] fields)
            => Regex.Replace(template,@"\$[0-2]",match=>fields[match.Value[1]-'0']);
        // navdisplay/navsethide/navsetclear/navsetcheck GetDescription uses
        // live properties and the installed rule's original string table.
        if (NavigationRules98.OwnsAsset(identity) && NavigationRuleStrings98(identity) is { } navigation)
        {
            string set = ReadRuleText98(rule, identity == NavigationRules98.DisplayAsset ? "id" : "set");
            if (set.Length == 0) return navigation["description-invalid"];
            return identity switch
            {
                NavigationRules98.VisibilityAsset => Format(navigation["description"], set,
                    navigation[ReadRuleProperty98(rule, "state") != 0 ? "description-param-visible" : "description-param-invisible"]),
                NavigationRules98.CheckAsset => Format(navigation["description"], set,
                    navigation[ReadRuleProperty98(rule, "check") != 0 ? "description-param-complete" : "description-param-incomplete"]),
                _ => Format(navigation["description"], set)
            };
        }
        if(identity=="-3:10207:0"&&SessionRulePropertyStrings98(identity) is { } variableShow)
        {
            string name=ShowVariableRule98.Name(rule.Instance);
            string label=SurveyorAuthoring93.ReadShowVariableLabel98(rule,sourceSession);
            return Format(ShowVariablePlain98(variableShow[ShowVariableRule98.Visible(rule.Instance)?"description0":"description1"]),
                name,label.Length==0?variableShow["blank-none"]:"'"+label+"'");
        }
        if(identity=="-3:10198:0"&&SessionRulePropertyStrings98(identity) is { } score)
        {
            int action=ReadRuleProperty98(rule,"modifyscorerule.modifieraction");
            if(action is <0 or >2)return score["description-action3"];
            string variable=ReadRuleText98(rule,"modifyscorerule.modifiervariable");
            string amount=IntegerText("modifyscorerule.modifieramount");
            string template=score["description-action"+action.ToString(CultureInfo.InvariantCulture)];
            return Format(template,"",action==2?variable:amount,action==2?amount:variable);
        }
        if(identity=="-3:10299:0"&&SessionRulePropertyStrings98(identity) is { } variableCheck)
        {
            int action=ReadRuleProperty98(rule,"variablecheckrule.checkaction");
            string comparison=action is >=0 and <=5
                ?variableCheck["check-action"+action.ToString(CultureInfo.InvariantCulture)]:variableCheck["check-action"];
            return Format(variableCheck["description"],ReadRuleText98(rule,"variablecheckrule.checkvariable"),
                comparison,IntegerText("variablecheckrule.checkamount"));
        }
        if(identity=="122381:10016:1"&&SessionRulePropertyStrings98(identity) is { } wait)
            return wait["short_description"].Replace("$0",IntegerText("time"),StringComparison.Ordinal)
                .Replace("$1",IntegerText("variation"),StringComparison.Ordinal);
        if(identity=="122381:10009:1"&&SessionRulePropertyStrings98(identity) is { } trainControl)
            return ReadRuleProperty98(rule,"cmd") switch
            {
                1=>Format(trainControl["sdesc_autopilot"],trainControl.GetValueOrDefault("control_"+IntegerText("automode"),"unknown!!"),
                    ReadRuleText98(rule,"train")),
                2=>trainControl["sdesc_turnaround"],
                _=>description
            };
        if(identity=="-3:10200:0"&&SessionRulePropertyStrings98(identity) is { } penalty)
        {
            int action=ReadRuleProperty98(rule,"penaltyrule.modifieraction");
            string amount=IntegerText("penaltyrule.modifieramount"), variable=ReadRuleText98(rule,"penaltyrule.modifiervariable");
            string[] text=["","",action==2?variable:amount,action==2?amount:variable,IntegerText("penaltyrule.modifiertime")];
            return Regex.Replace(penalty["description-info-action"+(action is >=0 and <=2?action:3)],@"\$[0-4]",
                match=>text[match.Value[1]-'0']).Trim();
        }
        if(identity=="-16:2033:0"&&SessionRulePropertyStrings98(identity) is { } ordered)
        {
            int repeats=ReadRuleProperty98(rule,OrderedRepeatsKey98);
            return ordered["description"]+(repeats switch
            {
                0=>" "+ordered["description-infinite"],
                >1=>" "+ordered["description-repeats"].Replace("$0",IntegerText(OrderedRepeatsKey98),StringComparison.Ordinal),
                _=>""
            });
        }
        if(identity=="-3:10113:0"&&SessionRulePropertyStrings98(identity) is { } timeStrings)
        {
            int hour=ReadRuleProperty98(rule,"timeraterule.hour"), minute=ReadRuleProperty98(rule,"timeraterule.mins");
            string rateKey="time_rate_"+ReadRuleProperty98(rule,"timeraterule.rate").ToString(CultureInfo.InvariantCulture);
            return description.Replace("$0",hour.ToString(CultureInfo.InvariantCulture),StringComparison.Ordinal)
                .Replace("$1",minute.ToString("00",CultureInfo.InvariantCulture),StringComparison.Ordinal)
                .Replace("$2",timeStrings.GetValueOrDefault(rateKey,""),StringComparison.Ordinal);
        }
        if(rule.Instance.TryGetProperty("cleanupderailedtrainsrule.delay",out var delay) &&
            delay.ValueKind==JsonValueKind.Array && delay.GetArrayLength()==1 && delay[0].TryGetDouble(out double seconds) &&
            double.IsFinite(seconds) && seconds>=0 && seconds<=int.MaxValue)
        {
            int time=(int)seconds;
            return description.Replace("$0",(time/3600).ToString(CultureInfo.InvariantCulture),StringComparison.Ordinal)
                .Replace("$1",(time/60%60).ToString("00",CultureInfo.InvariantCulture),StringComparison.Ordinal)
                .Replace("$2",(time%60).ToString("00",CultureInfo.InvariantCulture),StringComparison.Ordinal);
        }
        return description.Contains("$0",StringComparison.Ordinal) ? "" : description;
    }

    private void DrawSessionRuleRow98(UiBatch ui,RuleRow98 row,float x,float y,float width,float height,
        float scale,float fontSize,bool selected,int index)
    {
        var fill=selected ? new Vector4(.32f,.30f,.78f,1) :
            index%2==0 ? new Vector4(.74f,.74f,.62f,1) : new Vector4(.65f,.70f,.74f,1);
        ui.Rect(x,y,width,height,fill);
        ui.Rect(x,y,width,1.2f*scale,new Vector4(1,1,1,.86f));
        float indent=row.Depth*16*scale;
        ui.BeginClip(x,y,width,height);
        try
        {
            if(row.Icon is { } icon&&icon==Path.GetFileName(icon))
            {
                string path=Path.Combine(_options.AssetsDir,"ui","profile-rules",icon);
                if(File.Exists(path))ui.Image(ui.Load(path),x+indent+3*scale,y+3*scale,46*scale,46*scale,Vector4.One);
            }
            float line=x+indent+64*scale;
            ui.AndroidText(line,y+10*scale,row.Title,Vector4.One,fontSize);
            if(row.Description.Length>0)
                ui.AndroidText(line,y+27*scale,row.Description,Vector4.One,fontSize);
        }
        finally { ui.EndClip(); }
    }

    private static float RuleDocumentLineHeight98(RuleText98[] paragraph,float k)
        =>(paragraph.Any(part=>part.EditKey is not null)?64:
            paragraph.Any(part=>part.Picture is not null)?paragraph.Max(part=>part.Picture is null?0:part.PictureHeight):
            paragraph.Any(part=>part.RadioValue.HasValue||part.SourceCheckbox)?RuleRadioSize98:19)*k;

    private float RuleDocumentAdvance98(RuleText98 part,float k)
    {
        float indicator=part.Picture is not null?part.PictureWidth:part.RadioValue.HasValue||part.SourceCheckbox
            ?RuleRadioSize98:part.Checked.HasValue?21:0;
        float spacing=part.Picture is not null||part.Field?.Key.Contains('/')==true?6*k:0;
        return MathF.Max(part.CellWidth*k,_ui!.AndroidTextWidth(part.Text,.85f*k)+indicator*k+spacing);
    }

    private void VisitRuleDocument98(SvDialog96 dialog,float x,float y,float width,float height,
        Action<RuleText98,Vector4> visit)
    {
        float k=dialog.K, size=k*.85f;
        float start=x+8*k, right=x+width-8*k, top=y+8*k;
        foreach(var paragraph in dialog.RuleParagraphs98!.Skip(dialog.RuleScroll98?dialog.ListScroll:0))
        {
            if(paragraph is [{ Orders: not null } orders])
            {
                float barHeight=80*k;
                if(top+barHeight>y+height-4*k)return;
                visit(orders,new(start,top,right-start,barHeight));
                top+=barHeight+7*k;
                continue;
            }
            if(paragraph is [{ Consist: not null } consist])
            {
                float previewHeight=24*k;
                if(top+previewHeight>y+height-4*k)return;
                visit(consist,new(start,top,right-start,previewHeight));
                top+=previewHeight+7*k;
                continue;
            }
            float line=RuleDocumentLineHeight98(paragraph,k);
            if(paragraph is [{ Field: null, Checked: null } prose]&&
                _ui!.AndroidTextWidth(prose.Text,size)>right-start)
            {
                int rows=(int)MathF.Floor((y+height-4*k-top)/line);
                foreach(string text in MaintenanceStatusLayout93.Wrap(prose.Text,right-start,rows,
                    value=>_ui.AndroidTextWidth(value,size)))
                {
                    visit(prose with{Text=text},new Vector4(start,top,right-start,line));
                    top+=line;
                }
                top+=7*k;
                continue;
            }
            float left=start;
            float wrapped=paragraph.Length>0&&paragraph[0].HangingIndent?
                start+RuleDocumentAdvance98(paragraph[0],k):start;
            foreach(var part in paragraph)
            {
                float advance=part.EditKey is null&&!part.Divider?RuleDocumentAdvance98(part,k):right-left;
                if(left+advance>right&&left>wrapped) { left=wrapped; top+=line; }
                if(top+line>y+height-4*k) return;
                visit(part,new Vector4(left,top,MathF.Min(advance,right-left),line));
                left+=advance;
            }
            top+=line+7*k;
        }
    }

    private void DrawRuleDocument98(SvDialog96 dialog,float x,float y,float width,float height)
    {
        var ui=_ui!;
        float k=dialog.K;
        var ink=dialog.RuleBlackText98?new Vector4(0,0,0,1):Vector4.One;
        var link=new Vector4(.34f,.68f,1,1);
        NativeWell(x,y,width,height,k);
        ui.BeginClip(x,y,width,height);
        try
        {
            VisitRuleDocument98(dialog,x,y,width-(dialog.RuleScroll98?20*k:0),height,(part,box)=>
            {
                float left=box.X;
                Vector4 textInk=part.White?Vector4.One:ink;
                if(part.Orders is { } orders)
                {
                    DrawSurveyorOrderBar98(dialog,orders,box);
                    return;
                }
                if(part.Divider)
                {
                    ui.Rect(left,box.Y+box.W-2*k,box.Z,2*k,new Vector4(0,0,0,187f/255));
                    return;
                }
                if(part.Consist is { } consist)
                {
                    float thumbnailWidth=70*k;
                    foreach(var vehicle in consist)
                    {
                        DrawQuickDriveTemplateThumbnail(vehicle,left,box.Y,thumbnailWidth,box.W);
                        left+=thumbnailWidth;
                    }
                    return;
                }
                if(part.Picture is { } picture)
                {
                    if(picture.Length>0) DriverImage(picture,left,box.Y,part.PictureWidth*k,part.PictureHeight*k);
                    return;
                }
                if(part.EditKey is { } editKey)
                {
                    NativeWell(left,box.Y,box.Z,box.W,k);
                    var editor=dialog.Edit[editKey];
                    string text=editor.Text;
                    if(dialog.Focus==editKey&&NativeSettingsEditor.CaretVisible((float)_shellWall.Elapsed.TotalSeconds))
                    {
                        int at=editor.PrefixAt(editor.Cursor).Length;
                        text=text.Insert(at,"|");
                    }
                    ui.BeginClip(left,box.Y,box.Z,box.W);
                    try { DialogTextBlock96(text,left+5*k,box.Y+4*k,box.Z-10*k,box.W-8*k,.85f*k,"l",Vector4.One,true); }
                    finally { ui.EndClip(); }
                    return;
                }
                if(part.RadioValue.HasValue||part.SourceCheckbox)
                {
                    string state=part.Checked==true?"on":"off";
                    float artSize=RuleRadioSize98*k;
                    string family=part.SourceCheckbox?"checkbox-":"radiobutton-";
                    DriverImage("profile-rules/"+family+state+".png",left,box.Y,artSize,artSize);
                    var caption=part.Gold?new Vector4(1,215f/255,0,1):textInk;
                    ui.AndroidText(left+artSize,box.Y+(artSize-14*.85f*k)/2,part.Text,caption,.85f*k);
                    return;
                }
                if(part.Checked is { } enabled)
                {
                    ui.Rect(left,box.Y+2*k,14*k,14*k,ink);
                    ui.Rect(left+k,box.Y+3*k,12*k,12*k,Vector4.One);
                    if(enabled)ui.AndroidText(left+2*k,box.Y,"✓",ink,.85f*k);
                    left+=21*k;
                }
                bool linked=part.Field is not null&&!part.Checked.HasValue;
                ui.AndroidText(left,box.Y,part.Text,linked?link:textInk,.85f*k);
                if(linked)ui.Rect(left,box.Y+15*k,RuleDocumentLinkWidth98(part,box.Z,k),k,link);
            });
            if(dialog.RuleScroll98)DrawQuickDriveRuleScroll98(dialog,new(x,y,width,height));
        }
        finally { ui.EndClip(); }
    }

    private float RuleDocumentLinkWidth98(RuleText98 part,float width,float k)
        => part.CellWidth>0?MathF.Min(width,_ui!.AndroidTextWidth(part.Text,.85f*k)):width;

    private void OpenSurveyorProfile98()
    {
        if (_surveyorEditor90 is not { } editor || _surveyorDesktop90 is not { } desktop) return;
        if (_navigationRuleStrings98 is { Count: < 4 }) _navigationRuleStrings98 = null;
        foreach(string name in RuleMoveArt98.SelectMany(control=>RuleMoveStates98.Select(state=>control+"_"+state))
            .Concat(["radiobutton-off","radiobutton-on","checkbox-off","checkbox-on"]))
            EnsureSurveyorRuleImage98("profile-rules/"+name+".png");
        var retainedRules = editor.HighlandRetainedRuleRows98;
        bool northbayFirstSave = _scene?.Assets.NorthbayFirstSave98 is not null;
        var classicRoute = _surveyorCurrentContent90 is
            { RouteOnly98: true, SessionScope: false, ClassicLocalSessionId98: null, ClassicSource98: { } classic }
            ? classic : null;
        var owner = editor.Authoring93;
        long revision = owner.Revision;
        SurveyorAuthoring93 draft;
        if (classicRoute is not null)
        {
            var local = new SurveyorAuthoring93(owner.Snapshot() with
            {
                ClassicLocalSessionId98 = Guid.NewGuid().ToString("N"),
                SessionProperties = new("New Session", "")
            }, allowRoute: false, allowSession: true);
            var assets = _scene?.Assets ?? throw new InvalidOperationException("The Classic route scene is unavailable.");
            local.BindClassicLocalRules98(assets);
            draft = local.OpenSessionDraft98();
        }
        else
        {
            if (retainedRules is null && !northbayFirstSave) desktop.BindAuthoringRuleMetadata93();
            draft = owner.OpenSessionDraft98();
        }
        var properties = draft.Snapshot().SessionProperties;
        var profile = NewSurveyorDialog96("ProfileEdit", classicRoute is null ? null : "New Local Session");
        if (retainedRules is not null) profile.Hidden.UnionWith(["BADD", "BEDT", "BDEL", "BMLT", "BMRT", "BMUP", "BMDN"]);
        SetText96(profile,"NAME",properties.Name);
        SetText96(profile,"DESC",properties.Description);
        var art=SessionRuleArt98();

        var visible = new List<(int Index, int Depth)>();
        string? selected = null;
        void Refresh()
        {
            var document = draft.Snapshot();
            visible.Clear();
            if (document.RuleGraph is { } graph)
            {
                foreach (int root in SurveyorRuleStructure93.Roots98(graph))
                    Append(root,0);
                void Append(int index,int depth)
                {
                    visible.Add((index,depth));
                    foreach (int child in graph.Nodes[index].Children)
                        Append(child,depth+1);
                }
            }
            else
                visible.AddRange(Enumerable.Range(0,document.Rules.Length).Select(i => (i,0)));
            RuleRow98 Describe((int Index,int Depth) row)
            {
                if (retainedRules is not null)
                {
                    var retained = retainedRules[row.Index];
                    return new(retained.Title, retained.Detail, null, 0);
                }
                var rule=document.Rules[row.Index];
                int depth=Math.Min(row.Depth,12);
                if(document.RuleGraph is { } ruleGraph &&
                    SurveyorRuleStructure93.DescribeTemplate98(ruleGraph,ruleGraph.Nodes[row.Index])
                        .TryGetProperty("resolvedScriptAsset",out var identity) &&
                    identity.GetString() is { } id && art.TryGetValue(id,out var visual))
                    return new(visual.Title,RuleDescription98(id,visual,rule,ruleGraph.RuntimeSessionId),visual.Icon,depth);
                string label = northbayFirstSave ? NorthbayFirstSaveEditor98.RuleTitle(rule.Kuid) : rule.Script;
                return new(label,"",null,depth);
            }
            profile.RuleRows98 = visible.Select(Describe).ToArray();
            profile.Options["LIST"] = profile.RuleRows98.Select(row=>row.Title).ToArray();
            profile.Choice["LIST"] = visible.FindIndex(row => document.Rules[row.Index].SourceKey==selected);
        }
        void RestoreProfile()
        {
            Refresh();
            ShowSurveyorDialog96(profile);
        }
        void Choose(string title,IReadOnlyList<string> names,Action<int> accept,Action? resume=null,int initial=0,bool rulePicker=false)
        {
            var picker = NewSurveyorDialog96("PropEditList",rulePicker?"":title);
            picker.Dynamic["NAME"] = () => title;
            picker.RulePicker98=rulePicker;
            picker.RuleBehind98=_svDialog96??profile;
            picker.Options["EDIT"] = names.ToArray();
            picker.Choice["EDIT"] = names.Count>0?Math.Clamp(initial,0,names.Count-1):-1;
            picker.ListScroll=initial;
            picker.OkEnabled = names.Count>0;
            picker.Cancel = resume ?? RestoreProfile;
            picker.Ok = () =>
            {
                try { accept(picker.Choice["EDIT"]); }
                catch { (resume ?? RestoreProfile)(); throw; }
            };
            ShowSurveyorDialog96(picker);
        }
        SurveyorRuleNode93? SelectedNode(SurveyorRuleGraph93 graph) =>
            graph.Nodes.SingleOrDefault(node => node.SourceKey == selected);

        void EditTypedRule(SurveyorRule93 rule,string identity,string title,Dictionary<string,string> strings)
        {
            var fields=SessionRuleProperties98(identity).ToDictionary(field=>field.Key[(field.Key.IndexOf('.')+1)..]);
            bool cleanup=identity=="60850:89003:1";
            string radioProperty=identity=="-16:2033:0"?OrderedRepeatsKey98:CustomHudRuleKey98;
            var changes=new Dictionary<string,int>(StringComparer.Ordinal);
            var textChanges=new Dictionary<string,string>(StringComparer.Ordinal);
            var page=NewSurveyorDialog96("Properties");
            page.RuleBehind98=profile;
            page.RuleBlackText98=identity is "-3:10089:0" or HighlandRetainedSessionRules98.WeatherAsset or "-16:10212:0" or
                "-16:2033:0" or "-3:10299:0" or "-18:1201:0";
            page.Hidden.UnionWith(["LYRL","LYRS","EDGS"]);
            SetText96(page,"NAME",title);
            page.Cancel=RestoreProfile;
            page.Ok=()=>
            {
                foreach(var (key,next) in changes)
                {
                    var original=rule.Instance.GetProperty(key);
                    if(original.ValueKind==JsonValueKind.Array&&original.GetArrayLength()==1)original=original[0];
                    draft.SetRuleProperty(rule.SourceKey,key,key is EndScenarioFadeKey98 or CompletionPercentKey98
                        ? JsonSerializer.SerializeToElement(CompletionRuleValue98(key,next))
                        : original.ValueKind is JsonValueKind.True or JsonValueKind.False
                        ? JsonSerializer.SerializeToElement(next!=0) : JsonSerializer.SerializeToElement(next));
                }
                foreach(var (key,next) in textChanges)
                    draft.SetRuleProperty(rule.SourceKey,key,JsonSerializer.SerializeToElement(next));
                RestoreProfile();
            };
            string Caption(RuleProperty98 field) => strings.GetValueOrDefault(field.Title,field.Title);
            int ReadStored(string key) => changes.GetValueOrDefault(key,key is EndScenarioFadeKey98 or CompletionPercentKey98
                ? ReadCompletionRuleValue98(rule,key):ReadRuleProperty98(rule,key));
            string ReadText(string key) => textChanges.GetValueOrDefault(key,ReadRuleText98(rule,key));
            int Read(RuleProperty98 field) => cleanup?CleanupDelayPart98(ReadStored(CleanupDelayKey98),field.Key):
                field.NumericText?ReadStored(field.Key):RuleInteger98(ReadStored(field.Key),field.Maximum);
            string[] Options(RuleProperty98 field) => field.OptionPrefix is { } prefix
                ? Enumerable.Range(0,field.Maximum+1)
                    .Select(i=>strings[prefix+i.ToString(CultureInfo.InvariantCulture)]).ToArray()
                : [];
            void ShowProperties()
            {
                RuleText98 Field(string key,string? prefix=null,string? format=null)
                {
                    var field=fields[key];
                    string value=field.Text?ReadText(field.Key):Read(field).ToString(format,CultureInfo.InvariantCulture);
                    prefix??=field.OptionPrefix;
                    return new(prefix is null?value:strings.GetValueOrDefault(prefix+value,""),
                        rule.Instance.TryGetProperty(cleanup?CleanupDelayKey98:field.Key,out _)?field:null);
                }
                RuleText98[] Paragraph(string key,params RuleText98[] replacements) =>
                    Regex.Split(strings[key],@"(\$[0-2])").Where(part=>part.Length>0).Select(part=>
                        part.Length==2&&part[0]=='$'?replacements[part[1]-'0']:new RuleText98(part)).ToArray();
                RuleText98[] Clock(string template) => Paragraph(template,Field("hour"),Field("mins",format:"00"),Field("rate"));
                RuleText98[] Weather(string template,string type) =>
                    Paragraph(template,Field(type,"weather_desc_"),Field("changeability","changeability_desc_"));
                RuleText98 Link(string key,string text) => new(text,
                    rule.Instance.TryGetProperty(fields[key].Key,out _)?fields[key]:null);
                RuleText98 StoredCheckbox(string key) => Link(key,"") with
                    { Checked=ReadStored(fields[key].Key)!=0,SourceCheckbox=true };
                RuleText98[][] ModifyScore()
                {
                    int action=ReadStored(fields["modifieraction"].Key);
                    RuleText98 variable=Field("modifiervariable"), amount=Field("modifieramount");
                    RuleText98[] sentence;
                    if(action is >=0 and <=2)
                    {
                        var parts=strings["description-action"+action.ToString(CultureInfo.InvariantCulture)].Split("$0",2);
                        var tail=Regex.Split(parts[1],@"(\$[12])");
                        var first=action==2?variable:amount;
                        var second=action==2?amount:variable;
                        sentence=[Link("modifieraction",parts[0].TrimEnd()),..tail.Where(part=>part.Length>0)
                            .Select(part=>part=="$1"?first:part=="$2"?second:new RuleText98(part))];
                    }
                    else sentence=[Link("modifieraction",strings["description-action3"])];
                    return
                    [
                        Paragraph("modify-score-title"),
                        sentence,
                        action is 0 or 1
                            ? [Link("undoaction",strings[ReadStored(fields["undoaction"].Key)!=0?"description-undo":"description-no-undo"])]
                            : Paragraph("description-no-undo-set"),
                        [StoredCheckbox("hasminimum"),..Paragraph("html-body-text-min",variable),new(" "),Field("minimum"),new(".")],
                        [StoredCheckbox("hasmaximum"),..Paragraph("html-body-text-max",variable),new(" "),Field("maximum"),new(".")]
                    ];
                }
                RuleText98[][] Penalty()
                {
                    int action=ReadStored(fields["modifieraction"].Key);
                    var header=Paragraph("html-rule-title");
                    if(action is <0 or >2)return [header,[Link("modifieraction",strings["description-action3"])]];
                    string[] parts=strings["description-action"+action].Split("$1",2,StringSplitOptions.None);
                    var amount=Field("modifieramount");
                    var variable=Field("modifiervariable");
                    // The original description prints the cadence as plain text.
                    var interval=Field("modifiertime") with { Field=null };
                    var line=Regex.Split(parts[1],@"(\$[2-4])").Select(part=>part switch
                    {
                        "$2"=>action==2?variable:amount,
                        "$3"=>action==2?amount:variable,
                        "$4"=>interval,
                        _=>new RuleText98(part)
                    });
                    return [header,[Link("modifieraction",parts[0].Replace("$0","",StringComparison.Ordinal)),..line]];
                }
                page.RuleParagraphs98=identity switch
                {
                    "-3:10089:0" or HighlandRetainedSessionRules98.WeatherAsset => [Weather("description_text","type")],
                    "-3:10113:0" or HighlandRetainedSessionRules98.TimeAsset => [Clock("description")],
                    "122381:10016:1" => [Paragraph("description",Field("time"),Field("variation"))],
                    "122381:10008:2" => [Paragraph("description",Field("time"))],
                    "-3:10200:0" => Penalty(),
                    "-19:12198:0" => [[new(strings["description_html_heading"])],
                        [Link("restart",strings["restart_name"]) with
                            { Checked=ReadStored(fields["restart"].Key)!=0,SourceCheckbox=true }],
                        Paragraph("description_html_fade",Field("fadetime"))],
                    "447264:1011:0" => [Paragraph("description_html",Field("complete"))],
                    "-3:10198:0" => ModifyScore(),
                    "-3:10299:0" =>
                    [
                        Paragraph("html-rule-name"),
                        [new(strings["html-cond-text-prefix"]+" "),Field("checkvariable"),new(" "),
                            Field("checkaction"),new(" "),Field("checkamount")],
                        [Link("m_pollingbehavior",strings[ReadStored(fields["m_pollingbehavior"].Key)==0?
                            "html-cond-text-suffix":"html-cond-text-suffix1"])]
                    ],
                    "-16:2033:0" =>
                    [
                        Paragraph("html_description"),
                        [RepeatRadio("set-repeats",1),..Paragraph("html_repeats",Field("repeats"))],
                        [RepeatRadio("infinite",0),..Paragraph("html_infinite")]
                    ],
                    "-18:1201:0" => [Paragraph("html_description",Field("simultaneous-mode"))],
                    "-16:287428:0" => [Paragraph("html_description")],
                    "401543:1180:0" => [Paragraph("html-title"),Paragraph("html-noparms")],
                    "-3:10206:0" =>
                    [
                        Paragraph("html_description"),
                        [CustomHudRadio("show-hud",1)],
                        [CustomHudRadio("hide-hud",0)]
                    ],
                    "60850:89003:1" =>
                        [Paragraph("description",Field("hours"),Field("minutes",format:"00"),Field("seconds",format:"00"))],
                    _ =>
                    [
                        Paragraph("html_description"+(Read(fields["controlmethod"])+1),Field("controlmethod")),
                        Weather("weather_description","weathertype"),
                        Clock("time_rate_desc"),
                        Paragraph("derail_description",Field("derailtype","derail_desc_")),
                        [new(strings["onscreen_help_text"],fields["showonscreenhelp"],Read(fields["showonscreenhelp"])!=0)],
                        Paragraph("units_description",Field("usemetric"))
                    ]
                };
                foreach(var parts in page.RuleParagraphs98)
                    foreach(var part in parts)
                        if(part.Field is { } field)
                            page.Commands[field.Key]=part.RadioValue is int selection
                                ?()=>{changes[radioProperty]=selection;ShowProperties();}
                                :()=>EditField(field);
                ShowSurveyorDialog96(page);

                RuleText98 CustomHudRadio(string name,int target) => new(strings[name],new(name,name,1),
                    ReadStored(CustomHudRuleKey98)==target,target,Gold:true);
                RuleText98 RepeatRadio(string name,int target) => new("",new(name,name,1),
                    target==0?ReadStored(OrderedRepeatsKey98)==0:ReadStored(OrderedRepeatsKey98)>0,target);
            }
            void EditField(RuleProperty98 field)
            {
                int value=Read(field);
                void Save(int next)
                {
                    if(cleanup)changes[CleanupDelayKey98]=ChangeCleanupDelay98(ReadStored(CleanupDelayKey98),field.Key,next);
                    else changes[field.Key]=next;
                    if(field.Key=="modifyscorerule.modifieraction"&&next>1&&
                        rule.Instance.TryGetProperty("modifyscorerule.undoaction",out _))
                        changes["modifyscorerule.undoaction"]=0;
                    ShowProperties();
                }
                if(field.Advance) { Save((value+1)%(field.Maximum+1)); return; }
                var options=Options(field);
                if(options.Length>0) { Choose(Caption(field),options,Save,ShowProperties,value); return; }

                var edit=NewSurveyorDialog96(field.Text||field.NumericText&&field.Key!=EndScenarioFadeKey98
                    ?"PropEditString":"PropEditValue",title);
                edit.RuleBehind98=page;
                edit.Dynamic["NAME"]=()=>Caption(field);
                SetText96(edit,"EDIT",field.Text?ReadText(field.Key):value.ToString(CultureInfo.InvariantCulture));
                edit.Cancel=ShowProperties;
                if(field.Text)
                {
                    edit.Ok=()=>
                    {
                        string text=Text96(edit,"EDIT");
                        textChanges[field.Key]=identity=="122381:10008:2"?SourceAuthoredTimeCheck89.Parse(text).Time:
                            text.Length==0?"score":text;
                        ShowProperties();
                    };
                    ShowSurveyorDialog96(edit);
                    return;
                }
                if(field.NumericText)
                {
                    if(field.Key==EndScenarioFadeKey98)
                    {
                        void StepUnbounded(int step)=>SetText96(edit,"EDIT",Math.Clamp(
                            (long)RuleIntegerText98(Text96(edit,"EDIT"))+step,int.MinValue,int.MaxValue).ToString(CultureInfo.InvariantCulture));
                        edit.Commands["DECV"]=()=>StepUnbounded(-1);
                        edit.Commands["INCV"]=()=>StepUnbounded(1);
                    }
                    edit.Ok=()=>Save(RuleIntegerText98(Text96(edit,"EDIT")));
                    ShowSurveyorDialog96(edit);
                    return;
                }
                int ReadEdit() => int.TryParse(Text96(edit,"EDIT"),NumberStyles.Integer,CultureInfo.InvariantCulture,out int n)?n:0;
                void Step(int step) => SetText96(edit,"EDIT",
                    Math.Clamp((long)ReadEdit()+step,field.Minimum,field.Maximum).ToString(CultureInfo.InvariantCulture));
                edit.Commands["DECV"]=()=>Step(-1);
                edit.Commands["INCV"]=()=>Step(1);
                edit.Ok=()=>Save(cleanup?ReadEdit():Math.Max(field.Minimum,RuleInteger98(ReadEdit(),field.Maximum)));
                ShowSurveyorDialog96(edit);
            }
            ShowProperties();
        }

        profile.Commands["LIST:select"] = () =>
        {
            int row=profile.Choice["LIST"];
            var rule = draft.Snapshot().Rules[visible[row].Index];
            selected = rule.SourceKey;
            if (retainedRules is not null)
            {
                if (HighlandRetainedSessionRules98.Editable(rule)) profile.Hidden.Remove("BEDT");
                else profile.Hidden.Add("BEDT");
            }
        };
        profile.Commands["BADD"] = () =>
        {
            var document=draft.Snapshot();
            if(document.RuleGraph is not { } graph)return;
            var roots=SurveyorRuleStructure93.Roots98(graph);
            var anchor=SelectedNode(graph)??(roots.Length==0?null:graph.Nodes[roots[0]]);
            var descriptions=graph.OriginalEntry.GetProperty("rules");
            var order=SessionRuleOrder98();
            var globalPrograms=draft.GlobalRulePrograms98.ToHashSet(StringComparer.Ordinal);
            var local=graph.Nodes.Where(node=>!node.UserAdded&&node.Children.Length==0).Select(node=>
            {
                var descriptor=descriptions[node.TemplateIndex];
                string id=descriptor.TryGetProperty("resolvedScriptAsset",out var identity)?identity.GetString()??"":"";
                var title=art.TryGetValue(id,out var visual)?visual.Title:document.Rules[node.RuntimeIndex].Script;
                return (SourceKey:(string?)node.SourceKey,Identity:id,Title:title);
            }).Where(item=>!globalPrograms.Contains(item.Identity)||!art.ContainsKey(item.Identity))
              .DistinctBy(item=>item.Identity.Length!=0?item.Identity:item.SourceKey,StringComparer.Ordinal);
            // One entry per asset, even when the edited session contains many copies.
            var global=globalPrograms.Where(art.ContainsKey)
                .Select(id=>(SourceKey:(string?)null,Identity:id,Title:art[id].Title));
            var templates=local.Concat(global).OrderBy(template=>order.GetValueOrDefault(template.Identity,int.MaxValue)).ToArray();
            Choose("Rules:",templates.Select(item=>item.Title).ToArray(),i =>
            {
                // The original Add callback takes the selected row's parent and
                // inserts after that row (0x6c0c28 -> 0x6bf758).
                var template=templates[i];
                selected=template.SourceKey is { } sourceKey
                    ? draft.AddRuleAfter98(sourceKey,anchor?.SourceKey,SessionRuleDefaults98(template.Identity))
                    : draft.AddGlobalRuleAfter98(template.Identity,anchor?.SourceKey,(FramebufferSize.X,FramebufferSize.Y));
                profile.RevealRuleSelection98=true;
                RestoreProfile();
            },rulePicker:true);
        };
        profile.Commands["BEDT"] = () =>
        {
            var document=draft.Snapshot();
            var rule=document.Rules.SingleOrDefault(item=>item.SourceKey==selected);
            if(rule is null)return;
            if (retainedRules is not null)
            {
                if (rule.Kuid == HighlandRetainedSessionRules98.ControlAsset)
                    EditSurveyorSessionMode98(draft, rule, "Control Type", true, profile, RestoreProfile,
                        (caption, options, accept, resume, initial) => Choose(caption, options, accept, resume, initial));
                else if (rule.Kuid == HighlandRetainedSessionRules98.TimeAsset)
                    EditTypedRule(rule, rule.Kuid, "Time and Rate", SessionRulePropertyStrings98("-3:10113:0") ??
                        throw new InvalidDataException("The Time and Rate editor strings are missing."));
                else if (rule.Kuid == HighlandRetainedSessionRules98.WeatherAsset)
                    EditTypedRule(rule, rule.Kuid, "Weather", SessionRulePropertyStrings98("-3:10089:0") ??
                        throw new InvalidDataException("The Weather editor strings are missing."));
                else if (rule.Kuid == HighlandRetainedDriverCommands98.Asset)
                    EditSurveyorDriverCommands98(draft, rule, "Driver Command", SessionRulePropertyStrings98("-3:10057:0") ??
                        throw new InvalidDataException("The Driver Command editor strings are missing."), profile, RestoreProfile);
                return;
            }
            if(document.RuleGraph is { } graph&&SelectedNode(graph) is { } node&&
                SurveyorRuleStructure93.DescribeTemplate98(graph,node).TryGetProperty("resolvedScriptAsset",out var identity)&&
                identity.GetString() is { } key&&art.TryGetValue(key,out var visual))
            {
                void ChooseProperty(string caption,IReadOnlyList<string> options,Action<int> accept,Action resume,int initial)
                    =>Choose(caption,options,accept,resume,initial);
                if (key==DriverCommandRules98.CheckAsset)
                {
                    EditDriverCommandCheck98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if (key==DriverCommandRules98.FilterAsset)
                {
                    EditSurveyorTrainFilterRule98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if (key==WaitDriverRules98.DriverAsset)
                {
                    EditSurveyorTrainFilterRule98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty,WaitDriverRules98.DriverLabels);
                    return;
                }
                if (key==WaitWaybillRule98.Asset)
                {
                    EditWaitWaybill98(draft,rule,visual.Title,profile,RestoreProfile);
                    return;
                }
                if (key is DeveloperRules98.CustomAsset or DeveloperRules98.InspectorAsset)
                {
                    var page = HudOptionsPage98(visual.Title,profile,RestoreProfile);
                    page.RuleParagraphs98 = [[new(visual.Description)]];
                    page.Ok = RestoreProfile;
                    ShowSurveyorDialog96(page);
                    return;
                }
                if (key==MapViewTransitionRule98.Asset)
                {
                    EditMapViewTransition98(draft,rule,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if (InputTableRule98.IsRevision(key))
                {
                    EditInputTable98(draft,rule,key!,visual.Title,profile,RestoreProfile);
                    return;
                }
                if (key==TimetableRule98.Asset)
                {
                    EditTimetable98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if (key==LoadSessionRule98.Asset)
                {
                    EditLoadSession98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if (key is TriggerRule98.Asset or PowerStationRule98.Asset)
                {
                    EditLegacyTrigger98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if (key==StationVisitRule98.Asset)
                {
                    EditSurveyorTrainFilterRule98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if (key==MultiResourceRule98.Asset)
                {
                    EditMultiResourceRule98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if (key==MultiplayerRule98.Asset)
                {
                    EditMultiplayerRule98(draft,rule,visual.Title,profile,RestoreProfile);
                    return;
                }
                if (key is LegacyHtmlRule98.Asset or LegacyHtmlRule98.VideoAsset)
                {
                    EditLegacyHtml98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if (NavigationRules98.OwnsAsset(key))
                {
                    var editor = _surveyorEditor90 ?? throw new InvalidOperationException("Surveyor is not open.");
                    var navigationStrings = NavigationRuleStrings98(key)
                        ?? throw new InvalidDataException("The installed navigation rule strings are missing: " + key);
                    EditSurveyorNavigation98(draft,rule,key,visual.Title,navigationStrings,profile,RestoreProfile,ChooseProperty,
                        () => editor.TriggerFilterVehicles98().Select(car => car.Name).Order(StringComparer.Ordinal).ToArray(),
                        () => editor.DriverSetupTrackMarks98().Order(StringComparer.Ordinal).ToArray());
                    return;
                }
                if (key==DisabledHudNotifyRule98.Asset)
                {
                    EditDisabledHudNotify98(draft,rule,visual.Title,profile,RestoreProfile);
                    return;
                }
                if (key==WaitHudClickRule98.Asset)
                {
                    EditWaitHudClick98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if(key==DriverHudRules98.MainMenuAsset)
                {
                    EditDriverMainMenu98(draft,rule,visual.Title,profile,RestoreProfile);
                    return;
                }
                if(key==DriverHudRules98.IconAsset)
                {
                    EditDriverHudIcons98(draft,rule,visual.Title,profile,RestoreProfile);
                    return;
                }
                if(key==CouplerBreakageHudRule98.Asset)
                {
                    EditCouplerBreakageHud98(draft,rule,visual.Title,profile,RestoreProfile);
                    return;
                }
                if(key==CouplerBreakageCheck98.Asset)
                {
                    ShowSurveyorDialog96(HudOptionsPage98(visual.Title,profile,RestoreProfile));
                    return;
                }
                if(key==WaitCameraRule98.Asset)
                {
                    EditWaitCamera98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if(key==HelperIconScaleRule98.Asset)
                {
                    EditHelperIconScale98(draft,rule,visual.Title,profile,RestoreProfile);
                    return;
                }
                if(key is ObjectiveRules98.NewAsset or ObjectiveRules98.RemoveAsset or ObjectiveRules98.ClearAsset)
                {
                    EditSurveyorObjective98(draft,rule,key,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if(key is SessionModeRules98.ControlAsset or SessionModeRules98.RealismAsset)
                {
                    EditSurveyorSessionMode98(draft,rule,visual.Title,key==SessionModeRules98.ControlAsset,
                        profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if(key==SurveyorGlobalRuleTemplates98.CouplerMasks)
                {
                    EditSurveyorCouplerMasks98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if(SurveyorGlobalRuleTemplates98.IsAdditionalList(key))
                {
                    EditSurveyorListRule98(draft,rule,key,visual,profile,RestoreProfile);
                    return;
                }
                if(key=="-18:1206:0")
                {
                    EditSurveyorTrainFilterRule98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty);
                    return;
                }
                if(key=="60850:89007:1")
                {
                    var page=HudOptionsPage98(visual.Title,profile,RestoreProfile);
                    // The original SPADCheck has no property handler.
                    page.RuleParagraphs98=[];
                    ShowSurveyorDialog96(page);
                    return;
                }
                if(SessionRulePropertyStrings98(key) is { } strings)
                {
                    if(key=="-3:10057:0")EditSurveyorDriverCommands98(draft,rule,visual.Title,strings,profile,RestoreProfile);
                    else if(key=="401543:1184:0")EditSurveyorQuickDrive98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="-16:2025:0")EditSurveyorDriverSetup98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="-18:1237:0")EditSurveyorSetJunctions98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="-18:1246:0")EditSurveyorWaitHtmlPages98(draft,rule,visual.Title,strings,profile,RestoreProfile);
                    else if(key=="-18:1244:0")EditSurveyorSetHtmlPages98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="-18:1234:0")EditSurveyorDisplayHtmlPages98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="-18:1263:0")EditSurveyorMessagePopup98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="61392:2005:13")EditSurveyorTimedHtml98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="-3:10157:0")EditSurveyorPlayWave98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="-3:10207:0")EditSurveyorShowVariable98(draft,rule,visual.Title,strings,profile,RestoreProfile);
                    else if(key=="-18:1217:0")EditSurveyorHudPanel98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="-18:1215:0")EditSurveyorMinimapOptions98(draft,rule,visual.Title,strings,profile,RestoreProfile);
                    else if(key=="-18:1216:0")EditSurveyorMultiJunction98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="-18:1208:0")EditSurveyorResourceCheck98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="82445:90001:8")EditSurveyorDriverSchedule98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key is "-18:1213:0" or "-18:1214:0")EditSurveyorFlash98(draft,rule,visual.Title,key=="-18:1213:0",strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="190611:200000:0")EditSurveyorFade98(draft,rule,visual.Title,strings,profile,RestoreProfile);
                    else if(key=="-18:1253:0")EditSurveyorSetCamera98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="60850:89004:1")EditSurveyorSpeedingCheck98(draft,rule,visual.Title,strings,profile,RestoreProfile);
                    else if(key=="122381:10009:1")EditSurveyorTrainControl98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key=="47662:20002:2")EditSurveyorSignalRule98(draft,rule,visual.Title,strings,profile,RestoreProfile,ChooseProperty);
                    else if(key is "-18:1226:0" or "-18:1207:0" or "-16:280742:0")EditSurveyorTrainFilterRule98(draft,rule,visual.Title,profile,RestoreProfile,ChooseProperty,strings);
                    else if(key is "-18:1222:0" or "-18:1248:0" or "-18:1257:0")
                        EditSurveyorBooleanRule98(draft,rule,key,visual.Title,strings,profile,RestoreProfile);
                    else EditTypedRule(rule,key,visual.Title,strings);
                    return;
                }
            }
            var fields=rule.Instance.EnumerateObject().Where(field=>!field.Name.StartsWith("__",StringComparison.Ordinal)).ToArray();
            Choose(rule.Script,fields.Select(field=>field.Name).ToArray(),i =>
            {
                var field=fields[i];
                var edit=NewSurveyorDialog96("PropEditString",rule.Script);
                edit.Dynamic["NAME"]=()=>field.Name;
                bool text=field.Value.ValueKind==JsonValueKind.String;
                SetText96(edit,"EDIT",text?field.Value.GetString()??"":field.Value.GetRawText());
                edit.Cancel=RestoreProfile;
                edit.Ok=()=>
                {
                    try
                    {
                        var value=text?JsonSerializer.SerializeToElement(Text96(edit,"EDIT")):
                            JsonSerializer.Deserialize<JsonElement>(Text96(edit,"EDIT"));
                        draft.SetRuleProperty(rule.SourceKey,field.Name,value);
                    }
                    finally { RestoreProfile(); }
                };
                ShowSurveyorDialog96(edit);
            });
        };
        profile.Commands["BDEL"] = () =>
        {
            if(selected is null)return;
            draft.DeleteUserRule93(selected);
            selected=null;
            Refresh();
        };
        profile.Commands["BMLT"] = () => Move(-1,0);
        profile.Commands["BMRT"] = () => Move(1,0);
        profile.Commands["BMUP"] = () => Move(0,-1);
        profile.Commands["BMDN"] = () => Move(0,1);
        void Move(int indent,int direction)
        {
            if(draft.Snapshot().RuleGraph is not { } graph||SelectedNode(graph) is not { } node)return;
            var parent=node.Parent is int p?graph.Nodes[p]:null;
            var siblings=parent?.Children??SurveyorRuleStructure93.Roots98(graph);
            int at=Array.IndexOf(siblings,node.RuntimeIndex);
            if(indent<0&&parent is not null)
            {
                var nextParent=parent.Parent is int grand?graph.Nodes[grand]:null;
                int[] nextSiblings=nextParent?.Children??SurveyorRuleStructure93.Roots98(graph);
                int slot=Array.IndexOf(nextSiblings,parent.RuntimeIndex)+1;
                draft.ReparentRule93(node.SourceKey,nextParent?.SourceKey,slot);
            }
            else if(indent>0&&at>0)
            {
                var nextParent=graph.Nodes[siblings[at-1]];
                draft.ReparentRule93(node.SourceKey,nextParent.SourceKey,nextParent.Children.Length);
            }
            else if(direction!=0&&at+direction>=0&&at+direction<siblings.Length)
                draft.ReparentRule93(node.SourceKey,parent?.SourceKey,at+direction);
            profile.RevealRuleSelection98=true;
            Refresh();
        }
        profile.Ok=()=>
        {
            try
            {
                draft.SetProperties(SurveyorScope93.Session,new(AuthoringText98(profile,"NAME"),AuthoringText98(profile,"DESC")));
                if (classicRoute is null)
                {
                    owner.ApplySessionDraft98(draft,revision);
                    return;
                }
                var proposed = draft.Snapshot();
                if (proposed.Rules.Length == 0 && proposed.SessionProperties == properties) return;
                if (!ReferenceEquals(_surveyorEditor90, editor) || owner.Revision != revision)
                    throw new InvalidOperationException("The route changed while its new session dialog was open.");
                if (!CommitClassicRouteSessionDraft98(classicRoute, proposed))
                    ShowSurveyorDialog96(profile);
            }
            catch(Exception error) when(SurveyorInputFailure90(error))
            {
                ShowSurveyorDialog96(profile);
                throw;
            }
        };
        Refresh();
        ShowSurveyorDialog96(profile);
    }
}
#endif
