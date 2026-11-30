#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorAuthoring93
    {
        private static void ValidateLoadSession98(JsonElement original, JsonElement edited)
        {
            var previous = SurveyorSetHtmlPages98.Parse(original);
            var next = SurveyorSetHtmlPages98.Parse(edited);
            previous.Remove(LoadSessionRule98.Session);
            if (next.Remove(LoadSessionRule98.Session, out var asset) && asset is not null)
            {
                var key = asset["kuid"]?.GetValue<string>()?.Split(':');
                if (asset.AsObject().Count != 2 || key is not { Length: 2 } || !int.TryParse(key[0],out _) ||
                    !uint.TryParse(key[1],out _) || asset["version"]?.GetValue<int>() is not (>= 0 and <= 127))
                    throw new InvalidDataException("A session target must have a valid asset identity.");
            }
            if (!JsonNode.DeepEquals(previous,next)) throw new InvalidDataException("The session target edit changed unrelated properties.");
        }
    }
}

namespace TrainzLab.Engine
{
    public sealed partial class TrainzLabWindow
    {
        private void EditLoadSession98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title, SvDialog96 profile,
            Action restore, Action<string,IReadOnlyList<string>,Action<int>,Action,int> choose)
        {
            const string caption = "Session";
            var values = SurveyorSetHtmlPages98.Parse(rule.Instance);
            var page = HudOptionsPage98(title,profile,restore);
            page.Ok = () =>
            {
                try
                {
                    if (!JsonNode.DeepEquals(values,SurveyorSetHtmlPages98.Parse(rule.Instance)))
                        draft.SetTypedRuleInstance98(rule.SourceKey,LoadSessionRule98.Asset,JsonSerializer.SerializeToElement(values));
                }
                finally { restore(); }
            };
            Describe();

            void Describe()
            {
                string? key = values[LoadSessionRule98.Session]?["kuid"]?.GetValue<string>();
                var sessions = RuleSessionTargets98().ToArray();
                var current = sessions.FirstOrDefault(row => row.SourceIdentity == key);
                var choices = current is null ? sessions : new[] { current }.Concat(
                    sessions.Where(row => row.SourceIdentity != current.SourceIdentity)).ToArray();
                var sameNames = sessions.GroupBy(row=>row.Name,StringComparer.Ordinal)
                    .Where(group=>group.Count()>1).Select(group=>group.Key).ToHashSet(StringComparer.Ordinal);
                string Label(ShellSession row)
                {
                    if (!sameNames.Contains(row.Name)) return row.Name;
                    var route = _shellMenu?.Routes.FirstOrDefault(route=>route.Id==row.RouteId);
                    return row.Name + " (" + (route?.Name ?? row.RouteId) + ")";
                }
                page.Commands["session"] = () => choose(caption,choices.Select(Label).ToArray(),index =>
                {
                    // Installed profile KUIDs have no authored version suffix.
                    values[LoadSessionRule98.Session] = DriverCommandRules98.WriteKuid(choices[index].SourceIdentity,0);
                    Describe();
                },Describe,0);
                page.RuleParagraphs98 = [[new("Session to load "),
                    new(current is null ? key ?? "Select a session" : Label(current),new("session",caption,0))]];
                ShowSurveyorDialog96(page);
            }
        }
    }
}
#endif
