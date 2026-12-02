#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record DriverRuleAsset98(string Key,int Version,string Title,string Icon,bool SupportsNullDriver);
    private sealed record DriverRuleDocument98(string Title,string Instructions,string Description,
        DriverRuleAsset98[] Rows,List<SurveyorAuthoring93.DriverCommandKey98> Used);

    private void EditSurveyorDriverCommands98(SurveyorAuthoring93 draft,SurveyorRule93 rule,
        string title,Dictionary<string,string> strings,SvDialog96 profile,Action restore)
    {
        string path=Path.Combine(_options.AssetsDir,"ui","profile-rules","driver-commands.json");
        var rows=JsonSerializer.Deserialize<DriverRuleAsset98[]>(File.ReadAllBytes(path))
            ?? throw new InvalidDataException("The original Driver Command query is missing.");
        if (rule.Kuid == HighlandRetainedDriverCommands98.Asset && HighlandRetainedSessionRules98.Applies(draft.Snapshot()))
        {
            _ = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(Path.Combine(_options.AssetsDir, "ui", HighlandRetainedDriverCommands98.HaltIcon),
                1024 * 1024, HighlandRetainedDriverCommands98.HaltIconSha);
            rows = rows.Where(row => HighlandRetainedDriverCommands98.Contains(row.Key, row.Version))
                .Append(new(HaltTrain98.Asset, 0, HaltTrain98.MenuLabel, HighlandRetainedDriverCommands98.HaltIcon, false))
                .OrderBy(row => row.Title, StringComparer.OrdinalIgnoreCase).ToArray();
            if (rows.Length != HighlandRetainedDriverCommands98.Count ||
                rows.Select(row => row.Key).Distinct(StringComparer.Ordinal).Count() != rows.Length)
                throw new InvalidDataException("The exact Highland Driver Command palette is incomplete.");
        }
        var used=SurveyorAuthoring93.DecodeDriverCommands98(rule.Instance.GetProperty("commands")).ToList();
        var modified=rule.Instance.GetProperty("drivercommandrule.modified");
        if(used.Count==0&&modified[0].GetInt32()==0)
            foreach(string key in DriverCommandAssetAvailability.OriginalDefaults)
            {
                var row=rows.Single(item=>item.Key==key);
                used.Add(new(key,row.Version));
            }
        var page=NewSurveyorDialog96("Properties");
        page.RuleBehind98=profile;
        page.DriverRule98=new(strings["title"],strings["instructions"],strings["no-description"],rows,used);
        page.Hidden.UnionWith(["LYRL","LYRS","EDGS"]);
        SetText96(page,"NAME",title);
        bool changed=false;
        foreach(var row in rows)
        {
            EnsureSurveyorRuleImage98(row.Icon);
            page.Commands[row.Key]=()=>
            {
                int prior=used.FindIndex(command=>command.Key==row.Key);
                if(prior>=0)used.RemoveAt(prior);
                else used.Add(new(row.Key,row.Version));
                changed=true;
            };
        }
        EnsureSurveyorRuleImage98("profile-rules/checkbox-off.png");
        EnsureSurveyorRuleImage98("profile-rules/checkbox-on.png");
        page.Cancel=restore;
        page.Ok=()=>
        {
            try { if(changed)draft.SetDriverRuleCommands98(rule.SourceKey,used); }
            finally { restore(); }
        };
        ShowSurveyorDialog96(page);
    }

    private void EnsureSurveyorRuleImage98(string file)
    {
        if(_ui is not { } ui||_shellArt.ContainsKey(file))return;
        if (file.StartsWith(TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.PortraitPrefix, StringComparison.Ordinal))
        {
            _ = Art(file);
            return;
        }
        string path=Path.Combine(_options.AssetsDir,"ui",file);
        if(File.Exists(path))_shellArt.Add(file,ui.Load(path));
    }

    // The original HTML renders a 24-unit checkbox and a 48-unit command icon
    // in each row. The row height follows that icon, with one cell inset.
    private const float DriverRuleIcon98=48f, DriverRuleRow98=52f;
    private static (Vector4 List,int Visible,int Last) DriverRuleList98(SvDialog96 dialog,Vector4 html)
    {
        float k=dialog.K;
        var list=new Vector4(html.X+8*k,html.Y+50*k,html.Z-16*k,html.W-56*k);
        int visible=Math.Max(1,(int)(list.W/(DriverRuleRow98*k)));
        return (list,visible,Math.Max(0,dialog.DriverRule98!.Rows.Length-visible));
    }

    private void LayoutDriverRule98(SvDialog96 dialog,Vector4 html,Action<string,Vector4,Action> hit)
    {
        float k=dialog.K;
        var (list,visible,last)=DriverRuleList98(dialog,html);
        var rows=dialog.DriverRule98!.Rows;
        dialog.ListScroll=Math.Clamp(dialog.ListScroll,0,last);
        for(int i=0;i<visible&&dialog.ListScroll+i<rows.Length;i++)
        {
            var row=rows[dialog.ListScroll+i];
            float y=list.Y+i*DriverRuleRow98*k;
            hit("driver-command:"+row.Key,new(list.X,y,list.Z-18*k,DriverRuleIcon98*k),dialog.Commands[row.Key]);
        }
        if(last==0)return;
        string scroll="list-scroll:driver-commands";
        _svDialogScroll97f12[scroll]=(list,last);
        float rail=list.X+list.Z-17*k;
        hit("driver-command-up",new(rail,list.Y,16*k,16*k),()=>dialog.ListScroll=Math.Max(0,dialog.ListScroll-1));
        hit("driver-command-down",new(rail,list.Y+list.W-16*k,16*k,16*k),()=>dialog.ListScroll=Math.Min(last,dialog.ListScroll+1));
        if(list.W>50*k)hit(scroll,new(rail,list.Y+17*k,16*k,list.W-34*k),()=>{});
    }

    private void DrawDriverRule98(SvDialog96 dialog,Vector4 html)
    {
        var ui=_ui!;
        float k=dialog.K;
        var doc=dialog.DriverRule98!;
        var (list,visible,last)=DriverRuleList98(dialog,html);
        NativeWell(html.X,html.Y,html.Z,html.W,k);
        ui.BeginClip(html.X,html.Y,html.Z,html.W);
        try
        {
            ui.AndroidText(html.X+8*k,html.Y+7*k,doc.Title,Vector4.One,k);
            ui.AndroidText(html.X+8*k,html.Y+29*k,doc.Instructions,Vector4.One,.85f*k);
            int scroll=Math.Clamp(dialog.ListScroll,0,last);
            for(int i=0;i<visible&&scroll+i<doc.Rows.Length;i++)
            {
                var row=doc.Rows[scroll+i];
                float y=list.Y+i*DriverRuleRow98*k;
                bool enabled=doc.Used.Any(command=>command.Key==row.Key);
                DriverImage("profile-rules/checkbox-"+(enabled?"on":"off")+".png",list.X,y+12*k,RuleRadioSize98*k,RuleRadioSize98*k);
                DriverImage(row.Icon,list.X+28*k,y,DriverRuleIcon98*k,DriverRuleIcon98*k);
                ui.AndroidText(list.X+80*k,y+5*k,row.Title,Vector4.One,.85f*k);
                ui.AndroidText(list.X+80*k,y+26*k,doc.Description,Vector4.One,.67f*k);
            }
            if(last>0)
            {
                float rail=list.X+list.Z-17*k;
                DriverImage(scroll>0?"hud_sv93_arrowup_on.png":"hud_sv93_arrowup_off.png",rail,list.Y,16*k,16*k);
                DriverImage(scroll<last?"hud_sv93_arrowdown_on.png":"hud_sv93_arrowdown_off.png",rail,list.Y+list.W-16*k,16*k,16*k);
                if(list.W>50*k)
                    DriverImage("hud_sv93_scrollbar.png",rail,list.Y+17*k+(list.W-50*k)*scroll/last,16*k,16*k);
            }
        }
        finally { ui.EndClip(); }
    }
}
#endif
