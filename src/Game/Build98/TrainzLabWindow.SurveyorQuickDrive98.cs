#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorQuickDrive98(SurveyorAuthoring93 draft,SurveyorRule93 rule,string title,
        Dictionary<string,string> strings,SvDialog96 profile,Action restore,
        Action<string,IReadOnlyList<string>,Action<int>,Action,int> choose)
    {
        var page=NewSurveyorDialog96("Properties");
        page.RuleBehind98=profile;
        page.RuleScroll98=true;
        page.Hidden.UnionWith(["LYRL","LYRS","EDGS"]);
        SetText96(page,"NAME",title);
        var changed=new Dictionary<string,int>(StringComparer.Ordinal);
        var extra=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        using var achievementSource=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir,
            "backend","achievements-source78.json")));
        var groups=achievementSource.RootElement.GetProperty("installedAchievements").EnumerateArray()
            .Select(row=>row.GetProperty("config")).Where(config=>config.GetProperty("kind").GetString()=="achievement-group")
            .Select(config=>(Identity:config.GetProperty("kuid").Clone(),Name:config.GetProperty("username").GetString()!))
            .OrderBy(group=>group.Identity.GetProperty("kuid").GetString(),StringComparer.Ordinal).ToArray();
        using var provider=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir,
            "catalog","quickdrive_consists.json")));
        var catalogue=provider.RootElement;
        if(catalogue.GetProperty("schema").GetString()!="original-quickdrive-consists/1")
            throw new InvalidDataException("Foreign original consist list provider.");
        string installedList=catalogue.GetProperty("listName").GetString()!;
        var byKuid=catalogue.GetProperty("consists").EnumerateArray()
            .ToDictionary(consist=>consist.GetProperty("kuid").GetString()!,StringComparer.Ordinal);
        var installedConsists=catalogue.GetProperty("nativeSurveyorQuery").GetProperty("resultKuids").EnumerateArray()
            .Select(kuid=>byKuid[kuid.GetString()!]).Select(consist=>
            (Name:consist.GetProperty("name").GetString()!,
             Preview:consist.GetProperty("vehicles").EnumerateArray().Take(4)
                .Select(vehicle=>new QuickDriveSavedVehicle(vehicle.GetProperty("kuid").GetString()!,
                    vehicle.GetProperty("facing").GetBoolean())).ToArray())).ToArray();
        EnsureSurveyorRuleImage98("profile-rules/checkbox-on.png");
        EnsureSurveyorRuleImage98("profile-rules/checkbox-off.png");
        page.Cancel=restore;
        page.Ok=()=>
        {
            try
            {
                foreach(var (key,value) in changed)
                {
                    if(SurveyorAuthoring93.QuickDriveClock98.ContainsKey(key))draft.SetQuickDriveClock98(rule.SourceKey,key,value);
                    else draft.SetRuleProperty(rule.SourceKey,key,JsonSerializer.SerializeToElement(value));
                }
                foreach(var (key,value) in extra)
                {
                    if(key=="consistlist")draft.SetRuleProperty(rule.SourceKey,key,value);
                    else draft.SetQuickDriveExtra98(rule.SourceKey,key,value);
                }
            }
            finally { restore(); }
        };

        int Read(string key)
        {
            if(changed.TryGetValue(key,out int value))return value;
            if(rule.Instance.TryGetProperty(key,out _))return ReadRuleProperty98(rule,key);
            return SurveyorAuthoring93.QuickDriveClock98[key].Default;
        }
        JsonElement ReadExtra(string key) => extra.TryGetValue(key,out var value)?value:
            rule.Instance.TryGetProperty(key,out value)?value:default;
        string ReadExtraText(string key) => ReadExtra(key) is { ValueKind:JsonValueKind.String } value
            ?value.GetString()!:"";
        void UpdateExtra(string key,JsonElement value)
        {
            extra[key]=value;
            Describe();
        }
        void Update(string key,int value)
        {
            changed[key]=value;
            Describe();
        }
        RuleText98 Link(string id,string caption,Action action,bool? on=null,int? radio=null,bool checkbox=false)
        {
            page.Commands[id]=action;
            return new(caption,new(id,caption,0),on,radio,checkbox);
        }
        RuleText98 Check(string id,string key,string text,bool invert=false) => Link(id,strings[text],
            ()=>Update(key,Read(key)==0?1:0),(Read(key)!=0)^invert,checkbox:true);
        RuleText98 Radio(string id,string key,int value,string text) => Link(id,strings[text],
            ()=>Update(key,value),Read(key)==value,value);

        void EditClock(string field,string key)
        {
            int current=Read(key),maximum=SurveyorAuthoring93.QuickDriveClock98[key].Maximum;
            string caption=strings["propname-"+field];
            if(key=="startup-timerate")
            {
                string[] rates=Enumerable.Range(0,16).Select(i=>strings.GetValueOrDefault("time-rate-"+i,"")).ToArray();
                choose(caption,rates,value=>Update(key,RuleInteger98(value,maximum)),Describe,current);
                return;
            }
            var editor=NewSurveyorDialog96("PropEditValue",title);
            editor.RuleBehind98=page;
            editor.Dynamic["NAME"]=()=>caption;
            // qdHTMLhandler.GetPropertyValue applies boolean inversion before
            // converting its current hour/minute value to the edit-box string.
            SetText96(editor,"EDIT",current==0?"1":"0");
            int ReadValue()=>int.TryParse(Text96(editor,"EDIT"),NumberStyles.Integer,CultureInfo.InvariantCulture,out int value)?value:0;
            void Step(int delta)=>SetText96(editor,"EDIT",Math.Clamp((long)ReadValue()+delta,0,maximum).ToString(CultureInfo.InvariantCulture));
            editor.Commands["DECV"]=()=>Step(-1);
            editor.Commands["INCV"]=()=>Step(1);
            editor.Cancel=Describe;
            editor.Ok=()=>Update(key,RuleInteger98(ReadValue(),maximum));
            ShowSurveyorDialog96(editor);
        }

        void EditCabName()
        {
            const string key="cab-requirement-name";
            var editor=NewSurveyorDialog96("PropEditString",title);
            editor.RuleBehind98=page;
            SetText96(editor,"NAME",strings.GetValueOrDefault("propname-requirement-name",""));
            SetText96(editor,"EDIT",ReadExtraText(key));
            editor.Cancel=Describe;
            editor.Ok=()=>UpdateExtra(key,JsonSerializer.SerializeToElement(Text96(editor,"EDIT")));
            ShowSurveyorDialog96(editor);
        }

        void Describe()
        {
            RuleText98[] clock=
            [
                Link("time-hour",Read("startup-timehour").ToString(CultureInfo.InvariantCulture),()=>EditClock("time-hour","startup-timehour")),
                Link("time-mins",Read("startup-timemins").ToString("00",CultureInfo.InvariantCulture),()=>EditClock("time-mins","startup-timemins")),
                Link("time-rate",strings.GetValueOrDefault("time-rate-"+Read("startup-timerate"),""),()=>EditClock("time-rate","startup-timerate"))
            ];
            var time=System.Text.RegularExpressions.Regex.Split(strings["qdhdl-timerateparams"],@"(\$[0-2])")
                .Where(part=>part.Length>0).Select(part=>part.Length==2&&part[0]=='$'?clock[part[1]-'0']:new RuleText98(part)).ToArray();
            string savedConsist=ReadExtraText("consistlist");
            if(savedConsist.Length==0)savedConsist=installedList;
            string cabName=ReadExtraText("cab-requirement-name");
            var cabKuid=ReadExtra("cab-requirement-kuid");
            int cabGroup=cabKuid.ValueKind==JsonValueKind.Object&&cabKuid.TryGetProperty("kuid",out var id)
                ?Array.FindIndex(groups,group=>group.Identity.GetProperty("kuid").GetString()==id.GetString()):-1;
            string none=strings["qdhdl-cabrequirement-none"];
            RuleText98[] requirements=
            [
                Link("cab-requirement-name",cabName.Length==0||cabName=="\u001f"?none:cabName,EditCabName),
                Link("cab-requirement-kuid",cabGroup<0?none:groups[cabGroup].Name,()=>choose(
                    strings.GetValueOrDefault("propname-requirement-kuid",""),
                    groups.Select(group=>group.Name).ToArray(),
                    index=>UpdateExtra("cab-requirement-kuid",groups[index].Identity),Describe,cabGroup))
            ];
            var requirementLine=System.Text.RegularExpressions.Regex.Split(strings["qdhdl-cabrequirement-string"],@"(\$[01])")
                .Where(part=>part.Length>0).Select(part=>part.Length==2&&part[0]=='$'?requirements[part[1]-'0']:new RuleText98(part)).ToArray();
            bool globalList=Read("consistmode")!=0;
            RuleText98[][] pageRows=
            [
                [new(strings["qdhdl-generalparms"])],
                [Check("dspatstartup","dspatinit","qdhdl-dspatstartup",true)],
                time,
                [Check("preplannedsession","ispreplannedsession","qdhdl-preplannedsession")],
                [new(strings["preplannedsession-blurb"])],
                [Check("onscreenhelpdefault","showonscreenhelp","qdhdl-onscreenhelpdefault")],
                [new(strings["qdhdl-controlmethoddefault"])],
                [Radio("controlmethod-dcc","defaultodcc",1,"dccmode")],
                [Radio("controlmethod-cab","defaultodcc",0,"cabmode")],
                [Check("controlmethod-lock","lockcontrolmode","qdhdl-lock")],
                [new(strings["qdhdl-cabrequirement-label"]),..requirementLine],
                [new(strings["qdhdl-derailmentrealismdefault"])],
                [Radio("derailmentrealism-none","defaultderailmentrealism",0,"derailnone")],
                [Radio("derailmentrealism-arcade","defaultderailmentrealism",1,"derailarcade")],
                [Radio("derailmentrealism-realistic","defaultderailmentrealism",2,"derailrealistic")],
                [Check("derailmentrealism-lock","lockderailmentrealism","qdhdl-lock")],
                [new(strings["qdhdl-unitsindriverdefault"])],
                [Radio("units-imperial","defaultdriverunits",0,"imperialmode")],
                [Radio("units-metric","defaultdriverunits",1,"metricmode")],
                [Radio("units-default","defaultdriverunits",2,"qdhdl-default")],
                [new(strings["qdhdl-consistparms"])],
                globalList
                    ?[new(strings["qdhdl-consistlistname"]),Link("consistlistname",savedConsist,
                        ()=>choose("consist list name",[installedList],_=>
                        {
                            changed["consistmode"]=1;
                            UpdateExtra("consistlist",JsonSerializer.SerializeToElement(installedList));
                        },Describe,savedConsist==installedList?0:-1))]
                    :[new(strings["qdhdl-consistsurveyorlist"])]
            ];
            var consists=globalList&&savedConsist==installedList
                ?installedConsists: Array.Empty<(string Name,QuickDriveSavedVehicle[] Preview)>();
            page.RuleParagraphs98=consists.Length==0?[..pageRows,[new(strings["qdhdl-noconsistlist"])]]:
                [..pageRows,..consists.SelectMany((consist,index)=>new RuleText98[][]
                {
                    [new(index.ToString(CultureInfo.InvariantCulture)+"   "+consist.Name)],
                    [new("",Consist:consist.Preview)]
                })];
            ShowSurveyorDialog96(page);
        }
        Describe();
    }

    private int QuickDriveRuleScrollMaximum98(SvDialog96 dialog,Vector4 rect)
    {
        var paragraphs=dialog.RuleParagraphs98!;
        float k=dialog.K, width=rect.Z-36*k, remaining=rect.W-12*k;
        for(int index=paragraphs.Length-1;index>=0;index--)
        {
            var paragraph=paragraphs[index];
            float height=RuleDocumentLineHeight98(paragraph,k);
            if(paragraph is [{ Consist: not null }]) height=24*k;
            else if(paragraph is [{ Field: null, Checked: null } prose]&&_ui!.AndroidTextWidth(prose.Text,.85f*k)>width)
                height*=MaintenanceStatusLayout93.Wrap(prose.Text,width,4096,text=>_ui.AndroidTextWidth(text,.85f*k)).Length;
            else
            {
                float used=0;
                foreach(var part in paragraph)
                {
                    float advance=RuleDocumentAdvance98(part,k);
                    if(used>0&&used+advance>width) { height+=RuleDocumentLineHeight98(paragraph,k); used=0; }
                    used+=advance;
                }
            }
            if(index<paragraphs.Length-1) height+=7*k;
            remaining-=height;
            if(remaining<0)return Math.Min(index+1,paragraphs.Length-1);
        }
        return 0;
    }

    private void LayoutQuickDriveRuleScroll98(SvDialog96 dialog,Vector4 rect,Action<string,Vector4,Action> hit)
    {
        float k=dialog.K,rail=rect.X+rect.Z-18*k;
        int last=QuickDriveRuleScrollMaximum98(dialog,rect);
        dialog.ListScroll=Math.Clamp(dialog.ListScroll,0,last);
        if(last==0||rect.W<52*k)return;
        string key="list-scroll:rule-document";
        hit("rule-document-up",new(rail,rect.Y+k,16*k,16*k),()=>dialog.ListScroll=Math.Max(0,dialog.ListScroll-1));
        hit("rule-document-down",new(rail,rect.Y+rect.W-17*k,16*k,16*k),()=>dialog.ListScroll=Math.Min(last,dialog.ListScroll+1));
        hit(key,new(rail,rect.Y+18*k,16*k,rect.W-36*k),()=>{});
        _svDialogScroll97f12[key]=(rect,last);
    }

    private void DrawQuickDriveRuleScroll98(SvDialog96 dialog,Vector4 rect)
    {
        float k=dialog.K,rail=rect.X+rect.Z-18*k;
        int last=QuickDriveRuleScrollMaximum98(dialog,rect);
        if(last==0||rect.W<52*k)return;
        DriverImage(dialog.ListScroll>0?"hud_sv93_arrowup_on.png":"hud_sv93_arrowup_off.png",rail,rect.Y+k,16*k,16*k);
        DriverImage(dialog.ListScroll<last?"hud_sv93_arrowdown_on.png":"hud_sv93_arrowdown_off.png",rail,rect.Y+rect.W-17*k,16*k,16*k);
        DriverImage("hud_sv93_scrollbar.png",rail,rect.Y+18*k+(rect.W-52*k)*dialog.ListScroll/last,16*k,16*k);
    }
}
#endif
