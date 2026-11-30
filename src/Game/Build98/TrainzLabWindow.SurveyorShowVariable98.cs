#if TRAINZLAB_SURVEYOR_90S1
using System.Text.RegularExpressions;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorShowVariable98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore)
    {
        string name = ShowVariableRule98.Name(rule.Instance);
        string label = SurveyorAuthoring93.ReadShowVariableLabel98(rule, draft.Snapshot().RuleGraph?.RuntimeSessionId);
        bool show = ShowVariableRule98.Visible(rule.Instance), dirty = false;
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleBlackText98 = true;
        page.RuleScroll98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Cancel = restore;
        page.Ok = () =>
        {
            try { if (dirty) draft.SetShowVariable98(rule.SourceKey, name, label, show); }
            finally { restore(); }
        };
        EnsureSurveyorRuleImage98("profile-rules/checkbox-off.png");
        EnsureSurveyorRuleImage98("profile-rules/checkbox-on.png");
        Describe();

        void Describe()
        {
            RuleText98 Toggle(string key, bool active)
            {
                page.Commands[key] = () => { show = active; dirty = true; Describe(); };
                return new("", new(key, key, 0), Checked: show == active, SourceCheckbox: true);
            }
            RuleText98 TextField(string key, string text, Func<string> read, Action<string> update)
            {
                string caption = strings["property_object_property_name"].Replace("$0", key, StringComparison.Ordinal);
                page.Commands[key] = () => Edit(caption, read(), update);
                return new(text, new(key, caption, 0));
            }
            var variable = TextField("variable", name, () => name, value => name = ShowVariableRule98.Name(value));
            var labelLink = TextField("label", label.Length == 0 ? strings["blank-none"] : "'" + label + "'",
                () => label, value => label = value);
            string[] add = ShowVariablePlain98(strings["html_body_text0"]).Split("$0", 2, StringSplitOptions.None);
            string[] remove = ShowVariablePlain98(strings["html_body_text1"]).Split("$0", 2, StringSplitOptions.None);
            page.RuleParagraphs98 =
            [
                [new(strings["html_rule_title"])],
                [Toggle("show", true), new(add[0]), variable, new(add[1]), labelLink, new(".")],
                [Toggle("hide", false), new(remove[0]), variable, new(remove[1])],
                [new("")],
                [new(ShowVariablePlain98(strings["html_body_text2"]))]
            ];
            ShowSurveyorDialog96(page);
        }

        void Edit(string caption, string current, Action<string> update)
        {
            var entry = NewSurveyorDialog96("PropEditString", caption);
            entry.RuleBehind98 = page;
            SetText96(entry, "NAME", caption);
            SetText96(entry, "EDIT", current);
            entry.Cancel = Describe;
            entry.Ok = () => { update(Text96(entry, "EDIT")); dirty = true; Describe(); };
            ShowSurveyorDialog96(entry);
        }
    }

    private static string ShowVariablePlain98(string html) =>
        System.Net.WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", ""));
}
#endif
