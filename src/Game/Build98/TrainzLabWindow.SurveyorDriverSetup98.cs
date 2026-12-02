#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record DriverSetupPortrait98(string Key, int Version, string Name, string Image);
    private void EditSurveyorDriverSetup98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var editor = _surveyorEditor90 ?? throw new InvalidOperationException("Surveyor is not open.");
        var (vehicles, leadVehicles) = editor.DriverSetupVehicles98();
        var portraits = TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.ReadChoices(_options.AssetsDir, _options.StateDir)
            .Select(row => new DriverSetupPortrait98(row.BaseKey, row.Version, row.Name, row.Image)).ToArray();
        string[] portraitNames = portraits.Select(portrait => portrait.Name).ToArray();
        string[] owners = Enumerable.Range(-1, 4).Select(index =>
            strings["html_description_owner_" + index.ToString(CultureInfo.InvariantCulture)]).ToArray();
        var rows = new List<JsonObject>();
        if (rule.Instance.TryGetProperty("drivers", out var authored))
        {
            foreach (var row in authored.EnumerateObject().Where(row => !row.Name.StartsWith("__", StringComparison.Ordinal))
                .OrderBy(row => int.Parse(row.Name, CultureInfo.InvariantCulture)))
                rows.Add(JsonNode.Parse(row.Value.GetRawText())!.AsObject());
        }
        if (rows.Count == 0 && ReadRuleProperty98(rule, "driversetuprule.modified") == 0 && portraits.Length > 0)
        {
            for (int i = 0; i < leadVehicles.Length; i++)
            {
                var portrait = portraits[i % portraits.Length];
                int reuse = i / portraits.Length + 1;
                string name = reuse > 1 ? portrait.Name + " " + reuse.ToString(CultureInfo.InvariantCulture) : portrait.Name;
                rows.Add(MakeDriver(leadVehicles[i], portrait, name));
            }
        }

        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleScroll98 = true;
        page.RuleBlackText98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        bool changed = false;
        page.Cancel = restore;
        page.Ok = () =>
        {
            try { if (changed) draft.SetDriverSetupRows98(rule.SourceKey, rows); }
            finally { restore(); }
        };
        foreach (var portrait in portraits) EnsureSurveyorRuleImage98(portrait.Image);

        static JsonObject Identity(DriverSetupPortrait98 portrait) =>
            new() { ["kuid"] = portrait.Key, ["version"] = portrait.Version };
        static JsonObject MakeDriver(string vehicle, DriverSetupPortrait98 portrait, string name) =>
            new()
            {
                ["vehicle"] = vehicle,
                ["driver"] = Identity(portrait),
                ["name"] = name,
                ["driver-commands"] = new JsonObject { ["drivercommands.repeat"] = new JsonArray(0) },
                ["owner"] = new JsonArray(-1)
            };

        void Changed()
        {
            changed = true;
            Describe();
        }

        RuleText98 Link(string key, string text, Action action, string? image = null)
        {
            page.Commands[key] = action;
            return new(text, new(key, text, 0), Picture: image);
        }

        void EditName(JsonObject row)
        {
            var entry = NewSurveyorDialog96("PropEditString", title);
            entry.RuleBehind98 = page;
            SetText96(entry, "NAME", strings["str_property_name4"]);
            SetText96(entry, "EDIT", row["name"]?.GetValue<string>() ?? "");
            entry.Cancel = Describe;
            entry.Ok = () => { row["name"] = Text96(entry, "EDIT"); Changed(); };
            ShowSurveyorDialog96(entry);
        }

        void EditVehicle(JsonObject row)
        {
            var assigned = rows.Select(driver => driver["vehicle"]?.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
            string[] available = vehicles.Where(name => !assigned.Contains(name)).ToArray();
            choose(strings["str_property_name3"], available, index =>
            {
                row["vehicle"] = available[index];
                Changed();
            }, Describe, -1);
        }

        void Describe()
        {
            page.Commands.Clear();
            var body = new List<RuleText98[]>();
            body.Add([new(strings["html_description"])]);
            if (rows.Count != 0) body.Add([new(strings["html_description_1"])]);
            if (vehicles.Length == 0) body.Add([new(strings["html_no_vehicles_warning"])]);
            for (int index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                string vehicle = row["vehicle"]?.GetValue<string>() ?? "";
                string name = row["name"]?.GetValue<string>() ?? "";
                string suffix = "/" + index.ToString(CultureInfo.InvariantCulture);
                string? identity = row["driver"]?["kuid"]?.GetValue<string>();
                int version = row["driver"]?["version"]?.GetValue<int>() ?? 0;
                int driver = Array.FindIndex(portraits, portrait => portrait.Key == identity && portrait.Version == version);
                if (driver < 0 && version == 0)
                    driver = Array.FindIndex(portraits, portrait => portrait.Key == identity);
                int owner = (row["owner"] as JsonArray)?[0]?.GetValue<int>() ?? -1;
                body.Add(
                [
                    Link("driver" + suffix, driver < 0 ? strings["html_description_missing_asset"] : "", () =>
                        choose(strings["str_property_name2"], portraitNames, selected =>
                        {
                            row["driver"] = Identity(portraits[selected]);
                            row["name"] = portraits[selected].Name;
                            Changed();
                        }, Describe, driver), driver < 0 ? null : portraits[driver].Image),
                    Link("vehicle" + suffix, vehicle, () => EditVehicle(row)),
                    Link("name" + suffix, name.Length > 0 ? name : strings["html_description_not_named"], () => EditName(row)),
                    Link("owner" + suffix, owners[owner + 1], () =>
                        choose(strings["str_property_name5"], owners, selected =>
                        {
                            row["owner"] = new JsonArray(selected - 1);
                            Changed();
                        }, Describe, owner + 1)),
                    Link("remove" + suffix, strings["html_description_vehicle_remove"], () => { rows.Remove(row); Changed(); })
                ]);
                AppendSurveyorDriverQueue98(page, draft, body, row["driver-commands"]!.AsObject(), suffix,
                    Link, choose, Describe, Changed);
            }
            if (portraitNames.Length > 0)
                body.Add([Link("add-object", strings["html_description_add_driver"], () =>
                    choose(strings["str_property_name1"], portraitNames, index =>
                    {
                        var portrait = portraits[index];
                        rows.Add(MakeDriver("vehicle", portrait, portrait.Name));
                        Changed();
                    }, Describe, -1))]);
            page.RuleParagraphs98 = body.ToArray();
            ShowSurveyorDialog96(page);
        }

        Describe();
    }

    private void AppendSurveyorDriverQueue98(SvDialog96 page, SurveyorAuthoring93 draft, List<RuleText98[]> body,
        JsonObject queue, string suffix, Func<string, string, Action, string?, RuleText98> link,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose, Action describe, Action changed)
    {
        var assets = _driverSetupCommandArt98 ??= JsonSerializer.Deserialize<DriverRuleAsset98[]>(
            File.ReadAllBytes(Path.Combine(_options.AssetsDir, "ui", "profile-rules", "driver-commands.json")))!;
        var commands = queue.Where(entry => int.TryParse(entry.Key, NumberStyles.None,
            CultureInfo.InvariantCulture, out _)).OrderBy(entry => int.Parse(entry.Key, CultureInfo.InvariantCulture))
            .Select(entry => entry.Value!.AsObject()).ToList();
        var parts = new List<RuleText98>();
        int insertAt = commands.Count;
        void Insert(int index)
        {
            insertAt = index;
            AddCommand();
        }
        if (!page.OrderMotion98.TryGetValue(queue, out var motion))
            page.OrderMotion98.Add(queue, motion = new());
        const string repeatKey = "drivercommands.repeat";
        bool repeat = (queue[repeatKey] as JsonArray)?[0]?.GetValue<int>() == 1;
        for (int index = 0; index < commands.Count; index++)
        {
            int slot = index;
            string key = commands[index]["command"]?["kuid"]?.GetValue<string>() ?? "";
            var asset = assets.SingleOrDefault(entry => entry.Key == key);
            if (asset is not null) EnsureSurveyorRuleImage98(asset.Icon);
            var part = link("command" + suffix + "/" + index.ToString(CultureInfo.InvariantCulture),
                asset?.Title ?? key, () => EditCommand(slot, asset?.Title ?? key), asset?.Icon);
            parts.Add(part);
        }
        body.Add([new("", Orders: new(suffix, parts.ToArray(), Insert, MoveCommand, repeat, motion))]);
        EnsureSurveyorRuleImage98("profile-rules/checkbox-off.png");
        EnsureSurveyorRuleImage98("profile-rules/checkbox-on.png");
        body.Add([link("command-repeat" + suffix, "Repeat", () =>
        {
            queue[repeatKey] = new JsonArray(repeat ? 0 : 1);
            changed();
        }, null) with { Checked = repeat, SourceCheckbox = true }]);

        void MoveCommand(int index, int? insertion)
        {
            if (insertion == index || insertion == index + 1) return;
            var command = commands[index];
            commands.RemoveAt(index);
            if (insertion is int position) commands.Insert(position > index ? position - 1 : position, command);
            Store();
        }

        void Store()
        {
            string[] numbers = queue.Select(entry => entry.Key)
                .Where(key => int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out _)).ToArray();
            // Insert rows ahead of repeat and keep all other source tags in order.
            var tail = queue.Where(entry => !numbers.Contains(entry.Key)).ToArray();
            queue.Clear();
            for (int index = 0; index < commands.Count; index++)
                queue[index.ToString(CultureInfo.InvariantCulture)] = commands[index].DeepClone();
            foreach (var entry in tail) queue[entry.Key] = entry.Value?.DeepClone();
            changed();
        }

        void EditCommand(int index, string title)
        {
            var actions = new List<(string Text, Action Run)>();
            if (index > 0) actions.Add(("Move left", () =>
            {
                (commands[index - 1], commands[index]) = (commands[index], commands[index - 1]);
                Store();
            }));
            if (index + 1 < commands.Count) actions.Add(("Move right", () =>
            {
                (commands[index + 1], commands[index]) = (commands[index], commands[index + 1]);
                Store();
            }));
            actions.Add(("Remove", () => { commands.RemoveAt(index); Store(); }));
            choose(title, actions.Select(action => action.Text).ToArray(), selected => actions[selected].Run(), describe, 0);
        }

        void AddCommand()
        {
            var sourceRules = draft.Snapshot().Rules;
            var switches = sourceRules.FirstOrDefault(item => item.Kuid == "-3:10057")?.Instance;
            var allowed = DriverCommandAssetAvailability.OriginalDefaults.AsEnumerable();
            if (switches is { } rule && rule.TryGetProperty("commands", out var listed) &&
                (listed.EnumerateObject().Any(row => int.TryParse(row.Name, out _)) ||
                 rule.TryGetProperty("drivercommandrule.modified", out var modified) && modified[0].GetInt32() != 0))
                allowed = SurveyorAuthoring93.DecodeDriverCommands98(listed).Select(command => command.Key);
            var editor = _surveyorEditor90!;
            var trackMarks = editor.DriverSetupTrackMarks98();
            var scene = _scene?.Assets ?? throw new InvalidOperationException("Surveyor scene is unavailable.");
            var industries = editor.DriverSetupIndustries98(scene.AssetsDir, scene.MapId);
            var coupling = editor.DriverSetupCouplingTargets98();
            var triggers = editor.TriggerCheckTargets98();
            var originalMenu = assets.Where(asset => asset.SupportsNullDriver && allowed.Contains(asset.Key, StringComparer.Ordinal) &&
                (asset.Key switch
                {
                    "-3:10058" or "-3:11058" => industries.Length != 0,
                    "-3:10081" => coupling.Length != 0,
                    "57344:80001" => triggers.Length != 0,
                    _ => !IsTrackMarkCommand98(asset.Key) || trackMarks.Length != 0
                })).ToArray();
            choose("", originalMenu.Select(OrderTitle).ToArray(), selected =>
            {
                var asset = originalMenu[selected];
                switch (asset.Key)
                {
                    case "-3:10149" or "-3:10209" or "-3:11149" or "-3:11209":
                        ChooseTrackMark(asset, trackMarks);
                        return;
                    case "-3:10058" or "-3:11058":
                        ChooseIndustry(asset, industries);
                        return;
                    case "-3:10081":
                        ChooseMenu(asset.Title, SourceMenuSubdivision98.Apply(coupling.Select(name =>
                            new SourceMenuItem98<Action<Action>>(name,
                                _ => Append(asset, new JsonObject { ["vehiclename"] = name }))).ToArray()), AddCommand);
                        return;
                    case "66277:80005":
                        choose(OrderTitle(asset), Enumerable.Range(0, 21).Select(index => index.ToString(CultureInfo.InvariantCulture)).ToArray(),
                            index => Append(asset, new JsonObject { ["timetowait"] = new JsonArray(index) }), AddCommand, 0);
                        return;
                    case "57344:80001":
                        ChooseTrigger(asset, triggers, editor.DriverSetupVehicles98().LeadVehicles);
                        return;
                    case "131986:1091":
                        ChooseUntilTime(asset, SourceDriverSchedule98.ReadInputTableTimes(
                            sourceRules.Where(rule => rule.Kuid == "131986:1012").Select(rule => rule.Instance)).ToArray());
                        return;
                    case "-3:10090":
                        int[] seconds = [5, 10, 20, 30, 60, 120, 300, 600, 1800, 3600];
                        string[] labels = ["5 seconds", "10 seconds", "20 seconds", "30 seconds", "1 minute",
                            "2 minutes", "5 minutes", "10 minutes", "30 minutes", "1 hour"];
                        choose(asset.Title, labels, time =>
                            Append(asset, new JsonObject { ["timetowait"] = new JsonArray((float)seconds[time]) }), describe, 0);
                        return;
                }
                var properties = asset.Key switch
                {
                    "-3:10083" => new JsonObject { ["runaroundschedulecommand.state"] = new JsonArray(0) },
                    "-3:10078" => new JsonObject { ["vehiclename"] = "Notify" },
                    "-3:10076" or "-3:10077" => new JsonObject { ["industryname"] = "" },
                    "-3:10186" => new JsonObject { ["driveschedulecommand.commandstate"] = new JsonArray(0),
                        ["driveschedulecommand.commandkuid"] = null, ["driveschedulecommand.lastvisitedindustry"] = "" },
                    _ => new JsonObject()
                };
                Append(asset, properties);
            }, describe, 0);
        }

        static bool IsTrackMarkCommand98(string key) => key is "-3:10149" or "-3:10209" or "-3:11149" or "-3:11209";

        static string OrderTitle(DriverRuleAsset98 asset) => asset.Key switch
        {
            "-3:10081" => "Couple >",
            "66277:80005" => "UnCouplez From >",
            "57344:80001" => "Wait for Trigger >",
            "131986:1091" => "WaitUntilTime>",
            _ => asset.Title
        };

        void ChooseMenu(string title, SourceMenuItem98<Action<Action>>[] entries, Action back)
        {
            void Open() => choose(title, entries.Select(row => row.Text).ToArray(), selected =>
            {
                var row = entries[selected];
                if (row.Group is { } group) ChooseMenu(row.Text, group, Open);
                else row.Value(Open);
            }, back, 0);
            Open();
        }

        void ChooseTrigger(DriverRuleAsset98 asset, string[] triggers, string[] locomotives)
        {
            var entries = triggers.Where(name => name.Length != 0).Select(name =>
                new SourceMenuItem98<Action<Action>>(name + " >", reopen =>
            {
                choose(name, ["Any Train", ..locomotives], train => Append(asset, new JsonObject
                {
                    ["triggerid"] = name, ["trainid"] = train == 0 ? "" : locomotives[train - 1]
                }), reopen, 0);
            }, true)).ToArray();
            ChooseMenu(OrderTitle(asset), SourceMenuSubdivision98.Apply(entries), AddCommand);
        }

        void ChooseUntilTime(DriverRuleAsset98 asset, (string Hour, string Minute)[] times)
        {
            void OpenTimes() => choose(OrderTitle(asset), times.Select(time => time.Hour + ":" + time.Minute + ", continue>").ToArray(), index =>
            {
                var time = times[index];
                choose(time.Hour + ":" + time.Minute, ["if late", "on time"], option => Append(asset, new JsonObject
                {
                    ["timehour"] = time.Hour, ["timeminute"] = time.Minute, ["flexibility"] = option == 0 ? "GREATER" : "EQUALS"
                }), OpenTimes, 0);
            }, AddCommand, 0);
            OpenTimes();
        }

        void ChooseIndustry(DriverRuleAsset98 asset, IReadOnlyList<SurveyorDriverIndustry98> industries)
        {
            var entries = industries.Select(industry =>
            {
                if (industry.Destinations.Length == 0)
                    return new SourceMenuItem98<Action<Action>>(industry.Name, _ => AppendIndustry(industry.Name, ""));
                return new SourceMenuItem98<Action<Action>>(industry.Name + " >", reopen =>
                    choose(industry.Name, industry.Destinations.Select(destination => destination.Label).ToArray(),
                        selected => AppendIndustry(industry.Name, industry.Destinations[selected].Track), reopen, 0), true);
            }).ToArray();

            void AppendIndustry(string name, string track) => Append(asset,
                new JsonObject { ["industryname"] = name, ["trackname"] = track });

            ChooseMenu(asset.Title, SourceMenuSubdivision98.Apply(entries), AddCommand);
        }

        void ChooseTrackMark(DriverRuleAsset98 asset, IReadOnlyList<string> trackMarks)
        {
            var targets = trackMarks.Select(name => (Name: name, Separator: name.IndexOf('~'))).ToArray();
            var ungrouped = targets.Where(target => target.Separator < 1).Select(target =>
                new SourceMenuItem98<Action<Action>>(target.Name, _ => AppendTrackMark(target.Name))).ToArray();
            var keyed = targets.Where(target => target.Separator > 0)
                .GroupBy(target => target.Name[..target.Separator], StringComparer.Ordinal)
                .Select(group =>
            {
                var children = group.ToArray();
                return new SourceMenuItem98<Action<Action>>(group.Key + " >", reopen => choose(group.Key,
                    children.Select(target => target.Name[(target.Separator + 1)..]).ToArray(),
                    selected => AppendTrackMark(children[selected].Name), reopen, 0), true);
            }).ToArray();
            // The original scripts subdivide the ungrouped rows before appending '~' submenus.
            ChooseMenu(asset.Title, [.. SourceMenuSubdivision98.Apply(ungrouped), .. keyed], describe);

            void AppendTrackMark(string name) => Append(asset, new JsonObject { ["trackmarkname"] = name });
        }

        void Append(DriverRuleAsset98 asset, JsonObject properties)
        {
            commands.Insert(insertAt, new JsonObject
            {
                ["command"] = new JsonObject { ["kuid"] = asset.Key, ["version"] = asset.Version },
                ["properties"] = properties
            });
            Store();
        }
    }

    private DriverRuleAsset98[]? _driverSetupCommandArt98;
}
#endif
