#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record TriggerFilterItem98(string Asset, string Name, string? Image);

    private void EditSurveyorTrainFilterRule98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        SvDialog96 profile, Action restore, Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose,
        Dictionary<string, string>? ruleLabels = null)
    {
        var editor = _surveyorEditor90 ?? throw new InvalidOperationException("Surveyor is not open.");
        using var catalogue = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir,
            "ui", "profile-rules", "trigger-filter.json")));
        var strings = catalogue.RootElement.GetProperty("strings").EnumerateObject()
            .ToDictionary(field => field.Name, field => field.Value.GetString()!, StringComparer.Ordinal);
        var types = ReadItems("vehicleTypes");
        var drivers = ReadItems("drivers");
        var vehicles = editor.TriggerFilterVehicles98().Select(item => new TriggerFilterItem98(item.Asset, item.Name,
            Array.Find(types, type => type.Asset == item.Asset)?.Image)).ToArray();
        bool triggerCheck = rule.Kuid == "-18:1206";
        bool consistCheck = rule.Kuid == "-18:1207";
        bool trainStopCheck = rule.Kuid == "-18:1226";
        bool commandFilter = rule.Kuid == "-18:1236";
        bool driverWait = rule.Kuid == "-18:1221";
        var station = rule.Kuid == "60850:89005" ? new SurveyorStationVisit98(rule.Instance) : null;
        var commandData = commandFilter ? SurveyorSetHtmlPages98.Parse(rule.Instance) : null;
        var commandAssets = commandFilter ? ReadDriverRuleAssets98() : [];
        var physics = rule.Kuid == "-16:280742" ? new SurveyorVehiclePhysics98(rule.Instance) : null;
        string[] triggers = triggerCheck ? editor.TriggerCheckTargets98() : [];
        var trigger = triggerCheck ? SurveyorAuthoring93.ReadTriggerCheck98(rule.Instance) : null;
        string filterGroup = physics is not null ? VehiclePhysicsRule98.Filter : consistCheck
            ? SurveyorAuthoring93.ConsistFilterGroup98 : SurveyorAuthoring93.TrainFilterGroup98;
        var filter = trigger?.TrainFilter ?? SurveyorAuthoring93.ReadTrainFilter98(rule.Instance, filterGroup);
        const string boolValue = "genericboolhandler.boolvalue";
        bool once = driverWait ? WaitDriverRules98.RunOnce(rule.Instance)
            : trainStopCheck && CompiledSessionProperties83.Flag(rule.Instance.GetProperty("runonce/"), boolValue);
        bool boarded = driverWait && WaitDriverRules98.WaitForBoarding(rule.Instance);
        bool waitForStop = trainStopCheck && CompiledSessionProperties83.Flag(rule.Instance.GetProperty("startstop/"), boolValue);
        bool strict = consistCheck && CompiledSessionProperties83.Flag(rule.Instance.GetProperty("strictcheck/"), boolValue);
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleScroll98 = true;
        page.RuleBlackText98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Cancel = restore;
        bool dirty = false;
        page.Ok = () =>
        {
            try
            {
                if (!dirty) return;
                if (trigger is { } current) draft.SetTriggerCheck98(rule.SourceKey, current with { TrainFilter = filter });
                else if (consistCheck) draft.SetConsistCheck98(rule.SourceKey, strict, filter);
                else if (physics is not null) draft.SetVehiclePhysics98(rule.SourceKey, physics, filter);
                else if (commandData is not null) draft.SetDriverCommandRule98(rule.SourceKey, DriverCommandRules98.FilterAsset, commandData, filter);
                else if (station is not null) draft.SetStationVisit98(rule,station,filter);
                else if (driverWait) draft.SetWaitDriverOnOff98(rule.SourceKey, once, boarded, filter);
                else draft.SetWaitTrainStopStart98(rule.SourceKey, once, waitForStop, filter);
            }
            finally { restore(); }
        };

        const string plus = "profile-rules/trigger-filter-imgadd.png";
        const string minus = "profile-rules/trigger-filter-imgremove.png";
        EnsureSurveyorRuleImage98(plus);
        EnsureSurveyorRuleImage98(minus);
        Describe();

        string Label(string key) => strings["interface-helper-" + key];

        TriggerFilterItem98[] ReadItems(string kind) => catalogue.RootElement.GetProperty(kind).EnumerateArray()
            .Select(item => new TriggerFilterItem98(item.GetProperty("kuid").GetString()!,
                item.GetProperty("name").GetString()!, item.GetProperty("image").GetString())).ToArray();

        void ChangeTrigger(SurveyorTriggerCheck98 next)
        {
            dirty |= next != trigger;
            trigger = next;
            Describe();
        }

        void ChangeFilter(SurveyorTrainFilter98 next)
        {
            dirty |= next != filter;
            filter = next;
            Describe();
        }

        RuleText98 Link(string key, string text, Action action, bool? checkedValue = null, bool checkbox = false,
            int? radio = null, string? picture = null, string? hint = null)
        {
            page.Commands[key] = action;
            return new(text, new(key, hint ?? text, 0), Checked: checkedValue, RadioValue: radio,
                SourceCheckbox: checkbox, Picture: picture, White: radio.HasValue && !consistCheck);
        }

        void ChooseName(string caption, IEnumerable<string> names, string[] current, Action<string[]> accept)
        {
            string[] options = names.Where(name => !current.Contains(name, StringComparer.Ordinal)).ToArray();
            choose(caption, options, index => accept([..current, options[index]]), Describe, 0);
        }

        void AddFilterTable(List<RuleText98[]> rows, string kind, TriggerFilterItem98[] choices, string[] selected,
            Action<string[]> update, float pictureWidth)
        {
            rows.Add([new(Label(kind), White: true)]);
            rows.Add([new(Label("col1-" + kind), White: true), new("    " + Label("col2-" + kind), White: true)]);
            for (int i = 0; i < selected.Length; i++)
            {
                int index = i;
                var item = Array.Find(choices, candidate => candidate.Name == selected[index]);
                if (item is null) continue;
                string image = item.Image is null ? "" : "profile-rules/" + item.Image;
                if (image.Length > 0) EnsureSurveyorRuleImage98(image);
                rows.Add([new("", Picture: image, PictureWidth: pictureWidth), new(item.Name, White: true),
                    Link("trigger/" + kind + "/delete/" + index.ToString(CultureInfo.InvariantCulture), "",
                        () => update(RemoveAt(selected, index)), picture: minus, hint: Label("generic-name-delete"))]);
            }
            rows.Add([Link("trigger/" + kind + "/add", "", () => ChooseName(Label("generic-name-add"),
                choices.Select(item => item.Name), selected, update), picture: plus, hint: Label("add-" + kind))]);
        }

        void Describe()
        {
            page.Commands.Clear();
            List<RuleText98[]> rows = physics is not null || commandFilter || station is not null ? [] : trigger is { } state ? TriggerRows(state)
                : consistCheck ? ConsistRows(ruleLabels!) : driverWait ? DriverWaitRows(ruleLabels!) : WaitTrainRows(ruleLabels!);
            if (commandData is not null)
                AddDriverCommandFilterRows98(page,commandData,commandAssets,rows,() => { dirty = true; Describe(); });

            if (station is not null)
                AddStationVisitRows98(page, station, rows, choose, () => { dirty = true; Describe(); }, Describe);
            string off = consistCheck ? strings["interface-consist-check-html0"] : Label("train-filter-off");
            string on = consistCheck ? strings["interface-consist-check-html1"] : Label("train-filter-on");
            rows.Add([Link("trigger/filtertrains-off", off, () => ChangeFilter(filter with { Enabled = false }),
                !filter.Enabled, radio: 0)]);
            rows.Add([Link("trigger/filtertrains-on", on, () => ChangeFilter(filter with { Enabled = true }),
                filter.Enabled, radio: 1)]);
            if (filter.Enabled)
            {
                AddFilterTable(rows, "specvehicle", vehicles, filter.Vehicles, names => ChangeFilter(filter with { Vehicles = names }), 32);
                AddFilterTable(rows, "vehicletype", types, filter.VehicleTypes, names => ChangeFilter(filter with { VehicleTypes = names }), 64);
                AddFilterTable(rows, "driver", drivers, filter.Drivers, names => ChangeFilter(filter with { Drivers = names }), 32);
            }
            if (physics is not null)
                AddVehiclePhysicsRows98(physics, ruleLabels!, page, rows, Describe, () => dirty = true);
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }

        List<RuleText98[]> TriggerRows(SurveyorTriggerCheck98 state)
        {
            string direction = Label(state.Forward ? "trigger-direction-true" : "trigger-direction-false");
            int linkStart = direction.IndexOf("'>", StringComparison.Ordinal) + 2;
            int linkEnd = direction.IndexOf("</a>", StringComparison.Ordinal);
            List<RuleText98[]> rows =
            [
                [Link("trigger/runOnlyOnce", Label("trigger-once"), () => ChangeTrigger(state with { RunOnlyOnce = !state.RunOnlyOnce }), state.RunOnlyOnce, checkbox: true)],
                [Link("trigger/childRuleStop", Label("trigger-check-child"), () => ChangeTrigger(state with { WaitForChildren = !state.WaitForChildren }), state.WaitForChildren, checkbox: true)],
                [Link("trigger/directionalMode", direction[..direction.IndexOf("<a", StringComparison.Ordinal)],
                    () => ChangeTrigger(state with { Directional = !state.Directional }), state.Directional, checkbox: true),
                    Link("trigger/trackDirection", direction[linkStart..linkEnd], () => ChangeTrigger(state with { Forward = !state.Forward })),
                    new(direction[(linkEnd + 4)..])],
                [new(Label("trigger"))]
            ];
            string[] selected = state.Triggers;
            for (int i = 0; i < selected.Length; i++)
            {
                int index = i;
                rows.Add([new(selected[index]), Link("trigger/delete/" + index.ToString(CultureInfo.InvariantCulture), Label("delete"),
                    () => ChangeTrigger(state with { Triggers = RemoveAt(selected, index) }))]);
            }
            rows.Add([Link("trigger/add", Label("add-trigger"), () => ChooseName(Label("add-trigger"), triggers, selected,
                names => ChangeTrigger(state with { Triggers = names })))]);
            return rows;
        }

        List<RuleText98[]> WaitTrainRows(Dictionary<string, string> labels)
        {
            string description = labels["wait-start-stop-html-property-" + (waitForStop ? "true" : "false")];
            int start = description.IndexOf("$0", StringComparison.Ordinal);
            int end = description.IndexOf("$1", StringComparison.Ordinal);
            return
            [
                [Link("wait-train/run-once", labels["wait-train-run-once-html-checkbox"],
                    () => { once = !once; dirty = true; Describe(); }, once, checkbox: true)],
                [new(description[..start]), Link("wait-train/start-stop", description[(start + 2)..end],
                    () => { waitForStop = !waitForStop; dirty = true; Describe(); }), new(description[(end + 2)..])]
            ];
        }

        List<RuleText98[]> ConsistRows(Dictionary<string, string> labels)
            => [[Link("consist/strict", labels["strict-check-html-checkbox"],
                () => { strict = !strict; dirty = true; Describe(); }, strict, checkbox: true)]];

        List<RuleText98[]> DriverWaitRows(Dictionary<string, string> labels)
        {
            string description = labels["wait-driver-onoff-html-property-" + (boarded ? "true" : "false")];
            int start = description.IndexOf("$0", StringComparison.Ordinal);
            int end = description.IndexOf("$1", StringComparison.Ordinal);
            return
            [
                [Link("runOnce/boolValue", labels["wait-driver-run-once-html-checkbox"], () =>
                    { once = !once; dirty = true; Describe(); }, once, checkbox: true)],
                [new(description[..start]), Link("driverChar/boolValue", description[(start + 2)..end],
                    () => { boarded = !boarded; dirty = true; Describe(); }), new(description[(end + 2)..])]
            ];
        }

        static string[] RemoveAt(string[] selected, int index) => [..selected.AsSpan(0, index), ..selected.AsSpan(index + 1)];
    }
}
#endif
