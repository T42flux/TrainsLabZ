using OpenTK.Mathematics;
#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private const string ObjectiveButtonImage98 = "profile-rules/message-popup-icon-n3_10208_0.png";

    private void LayoutObjectiveButton98()
    {
        if (_gslHost is not {ObjectiveButtonAvailable98:true} host || !DriverHudVisible) return;
        float d = DriverDp;
        AddControl(new UiControl { Id="objective-list-toggle98",Text="Objectives",HitOnly=true,
            X=100*d,Y=100*d,W=32*d,H=32*d,OnClick=host.ToggleObjectives98 });
    }

    private void DrawObjectiveButton98()
    {
        if (_gslHost?.ObjectiveButtonAvailable98!=true || !DriverHudVisible || _shellSettingsOpen ||
            DriverConfirmOpen || _driverSaveNameOpen) return;
        float d = DriverDp;
        _ui!.Rect(100*d,100*d,32*d,32*d,new Vector4(0,0,0,64f/255f));
        if (ProfileRuleBrowserImage98(ObjectiveButtonImage98) is { } icon)
            _ui.Image(icon,100*d,100*d,32*d,32*d,Vector4.One);
    }

#if TRAINZLAB_SURVEYOR_90S1
    private void EditSurveyorObjective98(SurveyorAuthoring93 draft,SurveyorRule93 rule,string asset,string title,
        SvDialog96 profile,Action restore,Action<string,IReadOnlyList<string>,Action<int>,Action,int> choose)
    {
        var page = HudOptionsPage98(title,profile,restore);
        if (asset == ObjectiveRules98.ClearAsset)
        {
            page.RuleParagraphs98 = [[new("Clears all objectives in this session.")]];
            ShowSurveyorDialog96(page);
            return;
        }
        bool add = asset == ObjectiveRules98.NewAsset;
        string idField = add ? ObjectiveRules98.NewId : ObjectiveRules98.RemoveId;
        var original = JsonNode.Parse(rule.Instance.GetRawText())!.AsObject();
        var edits = original.DeepClone().AsObject();
        var icons = add ? MessagePopupIcon98.Load(_options.AssetsDir) : [];
        page.Ok = () =>
        {
            try { if (!JsonNode.DeepEquals(original,edits)) draft.SetObjective98(rule.SourceKey,edits); }
            finally { restore(); }
        };

        RuleText98[] TextRow(string label,string command,string field)
        {
            string value = edits[field]?.GetValue<string>() ?? "";
            page.Commands[command] = () =>
            {
                var entry = NewSurveyorDialog96("PropEditString",label);
                entry.RuleBehind98 = page;
                SetText96(entry,"NAME",label);
                SetText96(entry,"EDIT",value);
                entry.Cancel = Describe;
                entry.Ok = () => { edits[field] = Text96(entry,"EDIT"); Describe(); };
                ShowSurveyorDialog96(entry);
            };
            return [new(label+"  "),new(value.Length==0?"Choose":value,new(command,label,0))];
        }

        void Describe()
        {
            var rows = new List<RuleText98[]>();
            if (add) rows.Add(TextRow("Objective name","objectiveName",ObjectiveRules98.NameField));
            rows.Add(TextRow("Objective ID","objectiveUID",idField));
            if (add)
            {
                int index = Array.FindIndex(icons,icon => JsonNode.DeepEquals(icon.Identity,edits[ObjectiveRules98.IconField]));
                const string command = "objectiveAsset";
                page.Commands[command] = () => choose("Objective asset",icons.Select(icon=>icon.Name).ToArray(),i =>
                {
                    edits[ObjectiveRules98.IconField] = icons[i].Identity.DeepClone();
                    Describe();
                },Describe,Math.Max(index,0));
                RuleText98 link = new(index<0?"Choose":icons[index].Name,new(command,"Objective asset",0));
                if (index>=0)
                {
                    EnsureSurveyorRuleImage98(icons[index].Image);
                    link = link with { Picture=icons[index].Image,PictureWidth=32,PictureHeight=32 };
                }
                rows.Add([new("Objective asset  "),link]);
            }
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
        Describe();
    }
#endif
}
