#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorAuthoring93
    {
        internal static string[] TriggerLocomotives98(JsonElement properties) => ReadRuleNames98(properties.GetProperty(TriggerRule98.Vehicles));

        internal void SetLegacyTrigger98(SurveyorRule93 rule, string identity, string targetField, string target, IReadOnlyList<string> vehicles)
        {
            var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
            data[targetField] = target;
            WriteRuleNames98(data, TriggerRule98.Vehicles, vehicles);
            SetTypedRuleInstance98(rule.SourceKey, identity, JsonSerializer.SerializeToElement(data));
        }

        private static void ValidateLegacyTrigger98(JsonElement original, JsonElement edited)
        {
            var before = SurveyorSetHtmlPages98.Parse(original);
            WriteRuleNames98(before, TriggerRule98.Vehicles, TriggerLocomotives98(edited));
            ValidatePropertyShape(JsonSerializer.SerializeToElement(before), edited);
            if (CompiledSessionProperties83.Text(edited,TriggerRule98.Target).Contains('\0') ||
            CompiledSessionProperties83.Number(original,TriggerRule98.Latched) !=
            CompiledSessionProperties83.Number(edited,TriggerRule98.Latched))
                throw new InvalidDataException("The trigger edit changed its continuation state or contains an invalid name.");
        }

        private static void ValidatePowerStationRule98(JsonElement original, JsonElement edited)
        {
            var before = SurveyorSetHtmlPages98.Parse(original);
            WriteRuleNames98(before, PowerStationRule98.Objects, TriggerLocomotives98(edited));
            ValidatePropertyShape(JsonSerializer.SerializeToElement(before), edited);
            if (CompiledSessionProperties83.Text(edited,PowerStationRule98.Station).Contains('\0'))
                throw new InvalidDataException("The station name contains an invalid character.");
        }
    }
}

namespace TrainzLab.Engine
{
    public sealed partial class TrainzLabWindow
    {
        private void EditLegacyTrigger98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title, SvDialog96 profile,
            Action restore, Action<string,IReadOnlyList<string>,Action<int>,Action,int> choose)
        {
            var editor = _surveyorEditor90!;
            bool power = rule.Kuid == "-16:2024";
            string identity = power ? PowerStationRule98.Asset : TriggerRule98.Asset;
            string targetField = power ? PowerStationRule98.Station : TriggerRule98.Target;
            string targetLink = power ? "powerstation" : "trigger";
            string targetCaption = power ? "Power station" : "Trigger Object";
            string addCaption = power ? "Add powered industry" : "Add locomotive";
            string removeCaption = power ? "Remove industry" : "Remove locomotive";
            string target = CompiledSessionProperties83.Text(rule.Instance,targetField);
            var vehicles = SurveyorAuthoring93.TriggerLocomotives98(rule.Instance).ToList();
            var page = HudOptionsPage98(title,profile,restore);
            page.RuleScroll98 = true;
            page.Ok = () =>
            {
                try { draft.SetLegacyTrigger98(rule,identity,targetField,target,vehicles); }
                finally { restore(); }
            };
            Describe();

            void Describe()
            {
                page.Commands.Clear();
                page.Commands[targetLink] = () =>
                {
                    var choices = power ? Industries() : editor.TriggerCheckTargets98();
                    choose(targetCaption, choices,index => { target = choices[index]; Describe(); },Describe,
                        Math.Max(0,Array.IndexOf(choices,target)));
                };
                page.Commands["add-object"] = () =>
                {
                    IEnumerable<string> names = power ? Industries() : editor.TrainControlLocomotives98();
                    var choices = names.Where(name => !vehicles.Contains(name,StringComparer.Ordinal)).ToArray();
                    choose(addCaption,choices,index => { vehicles.Add(choices[index]); Describe(); },Describe,0);
                };
                List<RuleText98[]> rows =
                [
                    [new(power ? "Power station " : "Trigger "), new(target.Length == 0 ? "None selected" : target, new(targetLink,targetCaption,0))],
                    [new(power ? "Powered industries" : "Locomotives")]
                ];
                if (vehicles.Count == 0) rows.Add([new(power ? "No industries selected" : "Any Train")]);
                for (int i = 0; i < vehicles.Count; i++)
                {
                    int index = i;
                    string link = "remove/" + index;
                    page.Commands[link] = () => { vehicles.RemoveAt(index); Describe(); };
                    rows.Add([new(vehicles[index],new(link,removeCaption,0))]);
                }
                rows.Add([new(addCaption,new("add-object",addCaption,0))]);
                page.RuleParagraphs98 = rows.ToArray();
                ShowSurveyorDialog96(page);
            }

            string[] Industries()
            {
                var assets = _scene!.Assets;
                return editor.DriverSetupIndustries98(assets.AssetsDir,assets.MapId).Select(row => row.Name).ToArray();
            }
        }
    }
}
#endif
