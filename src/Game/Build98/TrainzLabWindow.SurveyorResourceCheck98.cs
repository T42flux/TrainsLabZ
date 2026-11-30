#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorResourceCheck98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var assets = _scene?.Assets ?? throw new InvalidOperationException("Surveyor scene is unavailable.");
        var catalogue = _surveyorEditor90!.ResourceCatalogue98(assets.AssetsDir, assets.MapId);
        const string prefix = SurveyorAuthoring93.ResourceCheckGroup98;
        var original = SurveyorSetHtmlPages98.Parse(rule.Instance)[prefix]!.AsObject();
        var values = original.DeepClone().AsObject();
        var page = HudOptionsPage98(title, profile, restore);
        page.RuleScroll98 = true;
        page.Ok = () =>
        {
            try { if (!JsonNode.DeepEquals(original, values)) draft.SetResourceCheck98(rule.SourceKey, values); }
            finally { restore(); }
        };
        Describe();

        bool Enabled(string key) => values[key]![0]!.GetValue<int>() != 0;
        void Toggle(string key) => values[key] = new JsonArray(Enabled(key) ? 0 : 1);
        string Value(string key) => values[key]?.GetValue<string>() ?? "";
        SurveyorResourceCatalogue98.Target? Target() => catalogue.Targets.FirstOrDefault(target => target.Name == Value("target-object"));
        SurveyorResourceCatalogue98.Queue? Queue() => Target()?.Queues.FirstOrDefault(queue => queue.Name == Value("queue"));
        string Label(int id) => strings["interface-resource-check-html" + id.ToString(CultureInfo.InvariantCulture)];
        string Caption(string key) => strings["load-helper-name-" + key];
        string Blank() => strings["interface-helper-blank-string"];
        string Show(string value) => ShowVariablePlain98(value);

        void ResetProduct()
        {
            values["product"] = new JsonArray(0);
            values["amount"] = new JsonArray(0);
        }

        void ResetQueue()
        {
            values["queue"] = "";
            ResetProduct();
        }

        RuleText98 Link(string key, string label, string caption, Action edit)
        {
            page.Commands[prefix + key] = edit;
            return new(label, new(prefix + key, caption, 0));
        }

        RuleText98 Radio(string key, string label, string word, int selected, bool clearQueue)
        {
            page.Commands[prefix + key] = () =>
            {
                Toggle(word);
                if (clearQueue) ResetQueue();
                Describe();
            };
            return new(label, new(prefix + key, label, 0), Checked: Enabled(word) == (selected == 0), RadioValue: selected);
        }

        void Describe()
        {
            page.Commands.Clear();
            // The original description also writes its blank marker into these two handlers.
            if (Target() is null) values["target-object"] = Blank();
            if (Value("queue").Length == 0) values["queue"] = Blank();
            bool industry = Enabled("watch-type");
            List<RuleText98[]> rows = [[Radio("watch-industry", Label(0), "watch-type", 0, true)]];
            var vehicle = new[] { Radio("watch-vehicle", Label(1), "watch-type", 1, true) };
            if (!industry) rows.Add(vehicle);
            RuleText98 Indent() => new("", CellWidth: 20);
            float labelWidth = new[] { "queue", "product", "amount" }.Max(key => _ui!.AndroidTextWidth(Caption(key), .85f)) + 4;
            RuleText98 Column(string key) => new(Caption(key), CellWidth: labelWidth);
            string? productId = (values["product"] as JsonObject)?["kuid"]?.GetValue<string>();
            string product = productId is null ? Show(Blank()) : catalogue.FindProduct(productId)?.Name ?? productId;
            string amount = values["amount"]![0]!.GetValue<int>().ToString(CultureInfo.InvariantCulture);
            rows.Add([Indent(), new(Label(2)), Link("targetobject", Show(Value("target-object")),
                strings["interface-resource-propname2"], PickTarget)]);
            rows.Add([Indent(), Column("queue"), Link("queue", Show(Value("queue")), Caption("queue"), PickQueue)]);
            rows.Add([Indent(), Column("product"), Link("product", product, Caption("product"), PickProduct)]);
            rows.Add([Indent(), Column("amount"), Link("amount", amount, Caption("amount"), () => EditAmount(amount))]);
            rows.Add([Indent(), Radio("queue-exceed", Label(3), "queue-exceed", 0, false)]);
            rows.Add([Indent(), Radio("queue-below", Label(4), "queue-exceed", 1, false)]);
            if (industry) rows.Add(vehicle);
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }

        void PickTarget()
        {
            var choices = catalogue.Targets.Where(target => target.Industry == Enabled("watch-type") &&
                target.Name != Value("target-object")).Select(target => target.Name).ToArray();
            choose(strings["interface-resource-propname2"], choices, index =>
            {
                values["target-object"] = choices[index];
                ResetQueue();
                Describe();
            }, Describe, 0);
        }

        void PickQueue()
        {
            var choices = Target()?.Queues.Select(queue => queue.Name).ToArray() ?? [];
            choose(Caption("queue"), choices, index =>
            {
                values["queue"] = choices[index];
                ResetProduct();
                Describe();
            }, Describe, 0);
        }

        void PickProduct()
        {
            var choices = Queue()?.Products ?? [];
            choose(Caption("product"), choices.Select(product => product.Name).ToArray(), index =>
            {
                // The original searches its allowed assets from the start by name.
                var product = choices.First(product => product.Name == choices[index].Name);
                values["product"] = new JsonObject { ["kuid"] = product.Kuid, ["version"] = product.Version };
                values["amount"] = new JsonArray(0);
                Describe();
            }, Describe, 0);
        }

        void EditAmount(string shown)
        {
            var entry = NewSurveyorDialog96("PropEditValue", Caption("amount"));
            entry.RuleBehind98 = page;
            SetText96(entry, "NAME", Caption("amount"));
            SetText96(entry, "EDIT", shown);
            int? capacity = Queue()?.Capacity;
            int minimum = capacity is >= 0 ? 1 : 0, maximum = capacity is >= 0 ? capacity.Value : 100000;
            int Input() => RuleIntegerText98(Text96(entry, "EDIT"));
            void Step(int offset)
            {
                long next = (long)Input() + offset;
                SetText96(entry, "EDIT", Math.Min(Math.Max(next, minimum), maximum).ToString(CultureInfo.InvariantCulture));
            }
            entry.Commands["DECV"] = () => Step(-1);
            entry.Commands["INCV"] = () => Step(1);
            entry.Cancel = Describe;
            entry.Ok = () =>
            {
                values["amount"] = new JsonArray(Input());
                Describe();
            };
            ShowSurveyorDialog96(entry);
        }
    }
}
#endif
