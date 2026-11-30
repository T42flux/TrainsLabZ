#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorWaitHtmlPages98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore)
    {
        const string triggerKey = "genericboolhandler.boolvalue";
        const string selectionKey = "radiobuttongrouphandler.currentselection";
        const string buttonsKey = "checklistgrouphandler.items";
        const string handlersKey = "checklistgrouphandler.subhandlers";
        const string valuesKey = "genericstringhandler.stringlist";
        string[] prefixes = ["wait-page-open", "wait-page-done"];
        string[] actionPaths = ["waitpage/waitpagedone/item/", "waitpage/waitpageopen/item/"];

        var once = JsonNode.Parse(rule.Instance.GetProperty("runonce/").GetRawText())!.AsObject();
        var group = JsonNode.Parse(rule.Instance.GetProperty("waitpage/").GetRawText())!.AsObject();
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleBlackText98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Cancel = restore;
        bool ruleChanged = false, groupChanged = false;
        page.Ok = () =>
        {
            try
            {
                if (ruleChanged) draft.SetRuleProperty(rule.SourceKey, "runonce/", JsonSerializer.SerializeToElement(once));
                if (groupChanged)
                {
                    for (int index = 0; index < actionPaths.Length; index++)
                        group[actionPaths[index]]![valuesKey]!["0"] = PageName(index);
                    draft.SetRuleProperty(rule.SourceKey, "waitpage/", JsonSerializer.SerializeToElement(group));
                }
            }
            finally { restore(); }
        };
        Describe();

        string PageName(int index)
        {
            string path = actionPaths[index];
            var component = group[handlersKey]?[path] ?? group[path]!;
            return component[valuesKey]!["0"]!.GetValue<string>();
        }

        RuleText98 Link(string key, string text, Action action, bool? state = null, int? radio = null, bool checkbox = false)
        {
            page.Commands[key] = action;
            return new(text, new(key, text, 0), Checked: state, RadioValue: radio, SourceCheckbox: checkbox);
        }

        void Select(int index)
        {
            group[selectionKey] = new JsonArray(index);
            for (int item = 0; item < actionPaths.Length; item++)
            {
                string key = item.ToString(CultureInfo.InvariantCulture);
                var button = group[buttonsKey]![key]!.GetValue<string>();
                group[buttonsKey]![key] = (item == index ? "1" : "0") + button[1..];
            }
            groupChanged = true;
            Describe();
        }

        void EditName(int index, string caption)
        {
            var edit = NewSurveyorDialog96("PropEditString", caption);
            edit.RuleBehind98 = page;
            SetText96(edit, "NAME", caption);
            SetText96(edit, "EDIT", PageName(index));
            edit.Cancel = Describe;
            edit.Ok = () =>
            {
                string name = Text96(edit, "EDIT");
                string path = actionPaths[index];
                group[path]![valuesKey]!["0"] = name;
                if (group[handlersKey]?[path] is { } handler) handler[valuesKey]!["0"] = name;
                groupChanged = true;
                Describe();
            };
            ShowSurveyorDialog96(edit);
        }

        void Describe()
        {
            page.Commands.Clear();
            bool triggerOnce = once[triggerKey]![0]!.GetValue<int>() != 0;
            int selected = group[selectionKey]![0]!.GetValue<int>();
            List<RuleText98[]> rows =
            [
                [Link("wait-pages/run-once", strings["wait-pages-html-checkbox"], () =>
                    { once[triggerKey] = new JsonArray(triggerOnce ? 0 : 1); ruleChanged = true; Describe(); },
                    triggerOnce, checkbox: true)],
                [new(strings["page-group-display-name"])]
            ];
            for (int item = 0; item < actionPaths.Length; item++)
            {
                int index = item;
                string prefix = prefixes[index];
                string display = strings[prefix + "-display-1"];
                int token = display.IndexOf("$0", StringComparison.Ordinal);
                string name = PageName(index);
                if (name.Length == 0) name = strings[prefix + "-blank-0"];
                string key = "wait-pages/" + index.ToString(CultureInfo.InvariantCulture);
                rows.Add([Link(key + "/radio", display[..token], () => Select(index), selected == index, radio: index),
                    Link(key + "/page", name + ".html", () => EditName(index, strings[prefix + "-name-string/0"])),
                    new(display[(token + 2)..])]);
            }
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
