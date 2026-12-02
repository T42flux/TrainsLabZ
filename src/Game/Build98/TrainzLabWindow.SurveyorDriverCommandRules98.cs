#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private DriverRuleAsset98[] ReadDriverRuleAssets98() => JsonSerializer.Deserialize<DriverRuleAsset98[]>(
        File.ReadAllBytes(Path.Combine(_options.AssetsDir, "ui", "profile-rules", "driver-commands.json"))) ??
        throw new InvalidDataException("The original Driver Command registry is unavailable.");

    private void EditDriverCommandCheck98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        SvDialog96 profile, Action restore, Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
        var driverGroup = data[DriverCommandRules98.Driver]!.AsObject();
        var onceGroup = data[DriverCommandRules98.Once]!.AsObject();
        var commands = data[DriverCommandRules98.DriverCommands]!.AsObject();
        var commandItems = commands[DriverCommandRules98.Items]!.AsObject();
        var available = ReadDriverRuleAssets98().OrderBy(item => item.Title, StringComparer.Ordinal).ToArray();
        var drivers = TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter
            .ReadChoices(_options.AssetsDir, _options.StateDir).OrderBy(item => item.Name, StringComparer.Ordinal).ToArray();
        var page = HudOptionsPage98(title, profile, restore);
        page.RuleScroll98 = true;
        EnsureSurveyorRuleImage98("profile-rules/checkbox-on.png");
        EnsureSurveyorRuleImage98("profile-rules/checkbox-off.png");
        page.Ok = () =>
        {
            try { draft.SetDriverCommandRule98(rule.SourceKey, DriverCommandRules98.CheckAsset, data, null); }
            finally { restore(); }
        };
        Describe();

        RuleText98 Link(string key, string caption, Action action, bool? check = null)
        {
            page.Commands[key] = action;
            return new(caption, new(key, caption, 0), Checked: check, SourceCheckbox: check.HasValue);
        }

        void ChooseCommand(Action<DriverRuleAsset98> accept) =>
            choose("Driver Commands", available.Select(item => item.Title).ToArray(),
                index => { accept(available[index]); Describe(); }, Describe, 0);

        void Append(DriverRuleAsset98 command) =>
            commandItems.Add(DriverCommandRules98.NextPrefix(commands), DriverCommandRules98.WriteCommand(command.Key, command.Version));

        void Describe()
        {
            page.Commands.Clear();
            bool once = onceGroup[DriverCommandRules98.Bool]![0]!.GetValue<int>() != 0;
            var selected = driverGroup[DriverCommandRules98.SelectedAsset];
            string? current = selected?["kuid"]?.GetValue<string>();
            int version = selected?["version"]?.GetValue<int>() ?? 0;
            int index = Array.FindIndex(drivers, item => item.BaseKey == current && item.Version == version);
            if (index < 0) index = Array.FindIndex(drivers, item => item.BaseKey == current && item.Source is null);
            string label = index >= 0 ? drivers[index].Name : "click to select";
            List<RuleText98[]> rows =
            [
                [Link("runOnce/boolValue", "Trigger rule once", () =>
                    { onceGroup[DriverCommandRules98.Bool] = new JsonArray(once ? 0 : 1); Describe(); }, once)],
                [new("Driver character to watch the commands list of: "),
                    Link("driverName/assetName", label, () =>
                        choose("Drivers", drivers.Select(item => item.Name).ToArray(),
                            choice => { driverGroup[DriverCommandRules98.SelectedAsset] =
                                DriverCommandRules98.WriteKuid(drivers[choice].BaseKey, drivers[choice].Version); Describe(); },
                            Describe, Math.Max(0, index)))],
                [new("Wait for a driver character to have a command list that matches this:")],
                [new("Driver Command")]
            ];
            foreach (var row in commandItems)
            {
                string prefix = row.Key;
                var item = row.Value!;
                string commandId = item[DriverCommandRules98.SelectedAsset]!["kuid"]!.GetValue<string>();
                string caption = available.Single(command => command.Key == commandId).Title;
                rows.Add([Link("driverCommands/" + prefix + "/assetName", caption, () => ChooseCommand(command =>
                    item[DriverCommandRules98.SelectedAsset] = DriverCommandRules98.WriteKuid(command.Key, command.Version))),
                    Link("driverCommands/" + prefix + "/delete", "Remove", () => { commandItems.Remove(prefix); Describe(); })]);
            }
            rows.Add([Link("driverCommands/add", "Add Driver Command", () => ChooseCommand(Append)),
                Link("driverCommands/addAll", "Add All", () => { foreach (var command in available) Append(command); Describe(); }),
                Link("driverCommands/deleteAll", "Delete All", () => { commandItems.Clear(); Describe(); })]);
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }

    private void AddDriverCommandFilterRows98(SvDialog96 page, JsonObject data, DriverRuleAsset98[] available,
        List<RuleText98[]> rows, Action changed)
    {
        var mode = data[DriverCommandRules98.Mode]!.AsObject();
        var checklist = data[DriverCommandRules98.Checklist]![DriverCommandRules98.CheckedAssets]!.AsObject();
        bool enable = mode[DriverCommandRules98.Bool]![0]!.GetValue<int>() != 0;
        var selected = checklist.Select(row => row.Value!["kuid"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        var label = enable ? "Enable" : "Disable";
        const string modeKey = "enableDisableMode/boolValue";
        page.Commands[modeKey] = () => { mode[DriverCommandRules98.Bool] = new JsonArray(enable ? 0 : 1); changed(); };
        rows.Add([new(label, new(modeKey, label, 0)), new(" the following driver commands for all driver characters on trains that match the criteria further below:")]);
        for (int i = 0; i < available.Length; i++)
        {
            var asset = available[i];
            bool active = selected.Contains(asset.Key);
            string slot = i.ToString(CultureInfo.InvariantCulture);
            string link = "driverCharacter/itemSetting/" + slot;
            page.Commands[link] = () =>
            {
                if (!selected.Remove(asset.Key)) selected.Add(asset.Key);
                checklist.Clear();
                for (int index = 0; index < available.Length; index++)
                    if (selected.Contains(available[index].Key))
                        checklist.Add(index.ToString(CultureInfo.InvariantCulture),
                            DriverCommandRules98.WriteKuid(available[index].Key, available[index].Version));
                changed();
            };
            rows.Add([new(asset.Title, new(link, asset.Title, 0), Checked: active, SourceCheckbox: true)]);
        }
    }
}
#endif
