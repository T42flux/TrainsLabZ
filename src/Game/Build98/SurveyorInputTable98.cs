#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorAuthoring93
    {
        internal static string[] InputTableRows98(JsonElement properties) => ReadRuleNames98(properties.GetProperty(InputTableRule98.Library));

        internal void SetInputTable98(SurveyorRule93 rule, string identity, IReadOnlyList<string> rows)
        {
            var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
            WriteRuleNames98(data,InputTableRule98.Library,rows);
            SetTypedRuleInstance98(rule.SourceKey,identity,JsonSerializer.SerializeToElement(data));
        }

        private static void ValidateInputTable98(JsonElement original, JsonElement edited)
        {
            var rows = InputTableRows98(edited);
            var before = SurveyorSetHtmlPages98.Parse(original);
            WriteRuleNames98(before,InputTableRule98.Library,rows);
            ValidatePropertyShape(JsonSerializer.SerializeToElement(before),edited);
        }
    }
}

namespace TrainzLab.Engine
{
    public sealed partial class TrainzLabWindow
    {
        private void EditInputTable98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string identity, string title, SvDialog96 profile, Action restore)
        {
            var rows = SurveyorAuthoring93.InputTableRows98(rule.Instance).ToList();
            var page = HudOptionsPage98(title,profile,restore);
            page.RuleScroll98 = true;
            page.Ok = () =>
            {
                try
                {
                    if (!rows.SequenceEqual(SurveyorAuthoring93.InputTableRows98(rule.Instance),StringComparer.Ordinal))
                        draft.SetInputTable98(rule,identity,rows);
                }
                finally { restore(); }
            };
            Describe();

            RuleText98 Link(string key,string text,Action apply)
            {
                page.Commands[key] = apply;
                return new(text,new(key,text,0));
            }

            void Edit(string value,Action<string> apply)
            {
                const string caption = "Short message";
                var entry = NewSurveyorDialog96("PropEditString",caption);
                entry.RuleBehind98 = page;
                SetText96(entry,"NAME",caption);
                SetText96(entry,"EDIT",value);
                entry.Cancel = Describe;
                entry.Ok = () => { apply(Text96(entry,"EDIT")); Describe(); };
                ShowSurveyorDialog96(entry);
            }

            void Swap(int i,int j)
            {
                if (j >= 0 && j < rows.Count) (rows[i],rows[j]) = (rows[j],rows[i]);
                Describe();
            }

            void Describe()
            {
                page.Commands.Clear();
                var text = new List<RuleText98[]>();
                if (rows.Count == 0) text.Add([new("No entries")]);
                for (int i = 0; i < rows.Count; i++)
                {
                    int index = i;
                    string suffix = "/" + i.ToString(CultureInfo.InvariantCulture);
                    text.Add([
                        Link("name" + suffix,rows[i].Length == 0 ? "Empty entry" : rows[i],() => Edit(rows[index],value => rows[index] = value)),
                        Link("copy" + suffix,"Copy",() => { rows.Add(rows[index]); Describe(); }),
                        Link("up" + suffix,"Up",() => Swap(index,index-1)),
                        Link("down" + suffix,"Down",() => Swap(index,index+1)),
                        Link("remove" + suffix,"Remove",() => { rows.RemoveAt(index); Describe(); })
                    ]);
                }
                string next = "message " + (rows.Count + 1).ToString(CultureInfo.InvariantCulture);
                text.Add([Link("add-object","Add entry",() => Edit(next,value => rows.Add(value.Length == 0 ? next : value)))]);
                page.RuleParagraphs98 = text.ToArray();
                ShowSurveyorDialog96(page);
            }
        }
    }
}
#endif
