using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine;

internal sealed record MultiResourceObject98(string Name, string Queue);

internal static partial class MultiResourceRule98
{
    private const string Defaults = "{\"resourcecheck/\":{\"configassethandler.configprefix\":\"resource-check\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1256\",\"version\":127},\"resourcecheckhandler.queueexceed\":[1],\"resourcecheckhandler.amount\":[0]},\"objectlist/\":{\"configassetgrouphandler.configprefix\":\"object-list\",\"configassetgrouphandler.assetkuid\":{\"kuid\":\"-18:1256\",\"version\":127},\"genericlisthandler.tabletitles\":{\"0\":\"<font color=#000000><i>Object</i></font>&nbsp;&nbsp;&nbsp;\",\"1\":\"<font color=#000000><i>Queue</i></font>&nbsp;&nbsp;&nbsp;\"},\"genericlisthandler.listitems\":{}},\"configassetgrouphandler.configprefix\":\"multi-rule\",\"configassetgrouphandler.assetkuid\":{\"kuid\":\"-18:1256\",\"version\":127},\"scenariobehavior.stateflags\":[1]}";
    internal static readonly Dictionary<string,string> Labels = new(StringComparer.Ordinal)
    {
        ["description"] = "Multiple resource check rule.",
        ["description_html"] = "Multiple resource check rule.",
        ["multi-rule-html-prefix"] = "<table cellpadding=0 cellspacing=0><tr height=1></tr><tr><td width=4></td><td>",
        ["multi-rule-html-sufix"] = "</td></tr></table>",
        ["resource-check-html-display-string"] = "Wait for the designated queues from the listed vehicles/industries to collectively $1 having $2 units of $0 products.",
        ["resource-check-blank-product"] = "<i>click to select</i>",
        ["resource-check-queueexceed-true"] = "reach/exceed",
        ["resource-check-queueexceed-false"] = "fall below",
        ["resource-check-name-producttype"] = "Product Type",
        ["resource-check-desc-producttype"] = "Select a product type from the list",
        ["resource-check-name-amount"] = "Amount",
        ["resource-check-desc-amount"] = "Amount of product units",
        ["resource-check-html-prefix"] = "<font color=#000000>",
        ["resource-check-html-sufix"] = "</font>",
        ["object-list-display-name"] = "<br>",
        ["object-list-html-prefix"] = "<font color=#000000>",
        ["object-list-html-sufix"] = "</font>",
        ["object-list-html-table-row-even"] = "bgcolor=#CCCCAA22",
        ["object-list-html-table-row-odd"] = "bgcolor=#CCCCAA44",
        ["object-list-column0"] = "<font color=#000000><i>Object</i></font>&nbsp;&nbsp;&nbsp;",
        ["object-list-column1"] = "<font color=#000000><i>Queue</i></font>&nbsp;&nbsp;&nbsp;",
        ["object-list-delete"] = "<font color=#000000>Remove</font>",
        ["object-list-add"] = "Add Object",
        ["object-list-name-add"] = "Object",
        ["object-list-desc-add"] = "Select a target object from the list",
        ["object-item-name-targetqueue"] = "Queues",
        ["object-item-desc-targetqueue"] = "Select a queue from the list",
        ["object-item-blank-targetqueue"] = "<i>click to select</i>",
        ["object-item-no-queues"] = "No queues!",
        ["object-item-html-prefix"] = "<td bgcolor=#00000011>",
        ["object-item-html-sufix"] = "</td>",
    };
    internal const string Asset = "-18:1256:0";
    internal const string Class = "MultiResourceCheckRule";
    internal const string Resource = "resourcecheck/", Objects = "objectlist/", Items = "genericlisthandler.listitems";
    internal const string Amount = "resourcecheckhandler.amount", Above = "resourcecheckhandler.queueexceed";
    internal const string Product = "resourcecheckhandler.producttype", ObjectName = "objectlistitem.objectname", Queue = "objectlistitem.targetqueue";

    internal static JsonElement Fresh() => JsonSerializer.Deserialize<JsonElement>(Defaults);

    internal static MultiResourceObject98[] ReadObjects(JsonElement data) =>
        data.GetProperty(Objects).GetProperty(Items).EnumerateObject().Select(item =>
            new MultiResourceObject98(CompiledSessionProperties83.Text(item.Value, ObjectName),
                CompiledSessionProperties83.Text(item.Value, Queue))).ToArray();

    internal static string ObjectPrefix(string name) =>
        name.Replace(' ', '-').Replace('\'', '-').ToLowerInvariant() + "/";

    internal static bool Condition(JsonElement data, Func<string, string, SourceAuthoredProductQueueInput83?> queue,
        Func<string, string?> productName)
    {
        var settings = data.GetProperty(Resource);
        if (!settings.TryGetProperty(Product, out var asset) || DriverAssignment.Scalar(asset) is not { Length: > 0 } product ||
            productName(product) is null)
            return true;
        int total = 0;
        foreach (var row in ReadObjects(data))
        {
            if (row.Name.Length == 0 || row.Queue.Length == 0 || queue(row.Name, row.Queue) is not { } owner) continue;
            total = unchecked(total + owner.Products.GetValueOrDefault(product));
        }
        int amount = checked((int)CompiledSessionProperties83.Number(settings, Amount));
        return CompiledSessionProperties83.Flag(settings, Above) ? total >= amount : total < amount || (total == 0 && amount == 0);
    }

    internal static JsonObject WriteObjects(JsonObject baseline, IEnumerable<MultiResourceObject98> objects)
    {
        var result = new JsonObject();
        var items = new JsonObject();
        foreach (var row in objects)
        {
            string key = ObjectPrefix(row.Name);
            var data = new JsonObject
            {
                ["configassethandler.configprefix"] = "object-item",
                ["configassethandler.assetkuid"] = DriverCommandRules98.WriteKuid("-18:1256",127),
                [ObjectName] = row.Name
            };
            if (row.Queue.Length != 0) data[Queue] = row.Queue;
            result.Add(Objects + key, data);
            items.Add(key, data.DeepClone());
        }
        foreach (var field in baseline)
            if (!field.Key.StartsWith(Objects, StringComparison.Ordinal) && field.Key != Items)
                result.Add(field.Key, field.Value?.DeepClone());
        result.Add(Items, items);
        return result;
    }
}

public sealed partial class TrainzLabWindow
{
#if TRAINZLAB_SURVEYOR_90S1
    private void EditMultiResourceRule98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title, SvDialog96 profile,
        Action restore, Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var assets = _scene?.Assets ?? throw new InvalidOperationException("Surveyor scene is unavailable.");
        var catalogue = _surveyorEditor90!.ResourceCatalogue98(assets.AssetsDir, assets.MapId);
        var values = SurveyorSetHtmlPages98.Parse(rule.Instance);
        var conditions = values[MultiResourceRule98.Resource]!.AsObject();
        var objects = MultiResourceRule98.ReadObjects(rule.Instance).ToList();
        var strings = MultiResourceRule98.Labels;
        var page = HudOptionsPage98(title, profile, restore);
        page.RuleScroll98 = true;
        page.Ok = () =>
        {
            try
            {
                values[MultiResourceRule98.Objects] = MultiResourceRule98.WriteObjects(values[MultiResourceRule98.Objects]!.AsObject(), objects);
                var result = JsonSerializer.SerializeToElement(values);
                if (!JsonNode.DeepEquals(values, SurveyorSetHtmlPages98.Parse(rule.Instance)))
                    draft.SetTypedRuleInstance98(rule.SourceKey, MultiResourceRule98.Asset, result);
            }
            finally { restore(); }
        };
        Describe();

        RuleText98 Link(string id, string value, string caption, Action click)
        {
            page.Commands[id] = click;
            return new(value, new(id, caption, 0));
        }

        void Describe()
        {
            page.Commands.Clear();
            string? asset = conditions[MultiResourceRule98.Product]?["kuid"]?.GetValue<string>();
            string product = asset is null ? ShowVariablePlain98(strings["resource-check-blank-product"])
                : catalogue.FindProduct(asset)?.Name ?? asset;
            string amount = conditions[MultiResourceRule98.Amount]![0]!.GetValue<int>().ToString(CultureInfo.InvariantCulture);
            bool above = conditions[MultiResourceRule98.Above]![0]!.GetValue<int>() != 0;
            var productLink = Link("resourceCheck/productType", product, strings["resource-check-name-producttype"], () =>
            {
                var pool = catalogue.ProductsForRules98();
                choose(strings["resource-check-name-producttype"], pool.Select(row => row.Name).ToArray(), index =>
                {
                    conditions[MultiResourceRule98.Product] = DriverCommandRules98.WriteKuid(pool[index].Kuid,pool[index].Version);
                    Describe();
                }, Describe, Math.Max(0, Array.FindIndex(pool, row => row.Kuid == asset)));
            });
            var amountLink = Link("resourceCheck/amount", amount, strings["resource-check-name-amount"], () => EditAmount(amount));
            var aboveLink = Link("resourceCheck/queueExceed", strings[above ? "resource-check-queueexceed-true" : "resource-check-queueexceed-false"],
                "Comparison", () => { conditions[MultiResourceRule98.Above] = new JsonArray(above ? 0 : 1); Describe(); });
            var tokens = System.Text.RegularExpressions.Regex.Split(strings["resource-check-html-display-string"], "(\\$[012])");
            var parts = tokens.Select(text => text switch
            {
                "$0" => productLink, "$1" => aboveLink, "$2" => amountLink, _ => new RuleText98(text)
            }).ToArray();
            List<RuleText98[]> rows = [parts, [new("Object"), new("Queue")]];
            for (int index = 0; index < objects.Count; index++)
            {
                int current = index;
                var row = objects[index];
                string link = "objectList/" + MultiResourceRule98.ObjectPrefix(row.Name);
                string caption = strings["object-item-name-targetqueue"];
                rows.Add([new(row.Name), Link(link + "targetQueue", row.Queue.Length > 0 ? row.Queue :
                    ShowVariablePlain98(strings["object-item-blank-targetqueue"]), caption, () =>
                {
                    var choices = catalogue.Targets.FirstOrDefault(target => target.Name == row.Name)?.Queues
                        .Select(queue => queue.Name).ToArray() ?? [];
                    var displayed = choices.Length > 0 ? choices : [strings["object-item-no-queues"]];
                    choose(caption, displayed, picked =>
                    {
                        if (choices.Length > 0) objects[current] = row with { Queue = choices[picked] };
                        Describe();
                    }, Describe, Math.Max(0, Array.IndexOf(choices, row.Queue)));
                }), Link("objectList/delete/" + index, "Remove", "Remove", () => { objects.RemoveAt(current); Describe(); })]);
            }
            rows.Add([Link("objectList/add", strings["object-list-add"], strings["object-list-name-add"], () =>
            {
                var choices = catalogue.Targets.OrderBy(target => target.Industry).Select(target => target.Name)
                    .Where(name => !objects.Any(row => row.Name == name)).Distinct(StringComparer.Ordinal).ToArray();
                choose(strings["object-list-name-add"], choices, index => { objects.Add(new(choices[index], "")); Describe(); }, Describe, 0);
            })]);
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }

        void EditAmount(string amount)
        {
            string caption = strings["resource-check-name-amount"];
            var entry = NewSurveyorDialog96("PropEditValue", caption);
            entry.RuleBehind98 = page;
            SetText96(entry, "NAME", caption);
            SetText96(entry, "EDIT", amount);
            int Input() => RuleIntegerText98(Text96(entry, "EDIT"));
            void Step(int delta) => SetText96(entry, "EDIT",
                Math.Clamp((long)Input() + delta, 0, 200000).ToString(CultureInfo.InvariantCulture));
            entry.Commands["DECV"] = () => Step(-1);
            entry.Commands["INCV"] = () => Step(1);
            entry.Cancel = Describe;
            entry.Ok = () => { conditions[MultiResourceRule98.Amount] = new JsonArray(Input()); Describe(); };
            ShowSurveyorDialog96(entry);
        }
    }
#endif
}
