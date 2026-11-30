using System.Text.Json;
using System.Text.Json.Nodes;
#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine
{
    internal static class HelperIconScaleRule98
    {
        internal const string Asset = "-18:1264:0", Class = "SetHelperIconSizeRule";
        internal const string Group = "size-ratio/";
        internal static JsonElement Fresh() => JsonSerializer.SerializeToElement(new JsonObject
        {
            [Group] = new JsonObject { ["number"] = new JsonArray(100f) },
            ["configassetgrouphandler.configprefix"] = "group-handler",
            ["configassetgrouphandler.assetkuid"] = new JsonObject { ["kuid"] = "-18:1264", ["version"] = 127 },
            ["scenariobehavior.stateflags"] = new JsonArray(1)
        });
        internal static float Percent(JsonElement properties) =>
            (float)CompiledSessionProperties83.Number(properties.GetProperty(Group),"number",0);
    }

#if TRAINZLAB_SURVEYOR_90S1
    public sealed partial class TrainzLabWindow
    {
        private void EditHelperIconScale98(SurveyorAuthoring93 draft,SurveyorRule93 rule,string title,SvDialog96 profile,Action restore)
        {
            var page = HudOptionsPage98(title,profile,restore);
            float original = HelperIconScaleRule98.Percent(rule.Instance), value = original;
            const string key = "size-ratio/value";
            string Format(float number) => number.ToString("R",CultureInfo.InvariantCulture);
            page.Commands[key] = () =>
            {
                var entry = NewSurveyorDialog96("PropEditValue","Helper icon size");
                entry.RuleBehind98 = page;
                SetText96(entry,"EDIT",Format(value));
                SetText96(entry,"NAME","Helper icon size");
                float Read() => float.TryParse(Text96(entry,"EDIT"),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)
                    && float.IsFinite(n) ? n : value;
                void Step(int direction) => SetText96(entry,"EDIT",Format(Math.Clamp(Read()+direction,50f,100f)));
                entry.Commands["DECV"] = () => Step(-1);
                entry.Commands["INCV"] = () => Step(1);
                entry.Cancel = Describe;
                entry.Ok = () => { value=Math.Clamp(Read(),50f,100f); Describe(); };
                ShowSurveyorDialog96(entry);
            };
            page.Ok = () =>
            {
                try { if(value!=original) draft.SetHelperPercent98(rule.SourceKey,value); }
                finally { restore(); }
            };
            Describe();
            void Describe()
            {
                page.RuleParagraphs98 = [[new("Helper icon size  "),new(Format(value)+"%",new(key,title,0))]];
                ShowSurveyorDialog96(page);
            }
        }
    }
#endif
}

#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorAuthoring93
    {
        private static void ValidateHelperPercent98(JsonElement original,JsonElement changed)
        {
            if (!float.IsFinite(HelperIconScaleRule98.Percent(changed)))
                throw new InvalidDataException("Invalid stored helper icon size.");
            var prior=SurveyorSetHtmlPages98.Parse(original);
            var next=SurveyorSetHtmlPages98.Parse(changed);
            var changedGroup=next[HelperIconScaleRule98.Group]!.AsObject();
            if (changedGroup["number"] is not JsonArray { Count:1 } numeric ||
                numeric[0]?.GetValueKind()!=JsonValueKind.Number) throw new InvalidDataException("Invalid stored helper icon size.");
            changedGroup["number"]=prior[HelperIconScaleRule98.Group]!["number"]!.DeepClone();
            if(!JsonNode.DeepEquals(prior,next)) throw new InvalidDataException("Unexpected helper icon rule field.");
        }
        internal void SetHelperPercent98(string sourceKey,float value)
        {
            Permit(SurveyorScope93.Session);
            var graph=RequireRuleAdmission93();
            var node=graph.Nodes.Single(n=>n.SourceKey==sourceKey);
            if (SurveyorRuleStructure93.DescribeTemplate98(graph,node).GetProperty("resolvedScriptAsset").GetString()!=HelperIconScaleRule98.Asset ||
                !float.IsFinite(value)) throw new InvalidDataException("Invalid helper icon scale edit.");
            var rules=_document.Rules.ToArray();
            var rule=rules[node.RuntimeIndex];
            var edited=SurveyorSetHtmlPages98.Parse(rule.Instance);
            edited[HelperIconScaleRule98.Group]!.AsObject()["number"]=new JsonArray(value);
            rules[node.RuntimeIndex]=rule with { Instance=JsonSerializer.SerializeToElement(edited) };
            Commit(_document with { Rules=rules },"Edit helper icon size");
        }
    }
}
#endif
