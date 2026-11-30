#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorAuthoring93
    {
        private static void ValidateTimetable98(JsonElement original, JsonElement edited)
        {
            var old = SurveyorSetHtmlPages98.Parse(original);
            var current = SurveyorSetHtmlPages98.Parse(edited);
            var items = TimetableRule98.ReadItems(edited);
            var rows = current[TimetableRule98.Schedule]!.AsObject();
            if (items.Length > 4096 || items.Any(item => item.Mode is not (1 or 2) || item.DestinationName.Length == 0 ||
                item.DestinationName.Contains('\0') || item.TrackName.Contains('\0') ||
                !float.IsFinite(item.ArrivalTime) || !float.IsFinite(item.DepartureTime)))
                throw new InvalidDataException("A timetable row requires a valid destination and times.");
            for (int index = 0; index < items.Length; index++)
            {
                if (rows[index.ToString(CultureInfo.InvariantCulture)] is not JsonObject row)
                    throw new InvalidDataException("Timetable rows must use consecutive indexes.");
                if (row["command"] is JsonObject key && (key["kuid"]?.GetValue<string>() is not { Length: > 0 } ||
                    key["version"]?.GetValue<int>() is not (>= 0 and <= 127)))
                    throw new InvalidDataException("The timetable command has an invalid asset identity.");
            }
            old[TimetableRule98.Schedule] = rows.DeepClone();
            ValidatePropertyShape(JsonSerializer.SerializeToElement(old),edited);
        }
    }
}

namespace TrainzLab.Engine
{
    public sealed partial class TrainzLabWindow
    {
        private void EditTimetable98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title, SvDialog96 profile,
            Action restore, Action<string,IReadOnlyList<string>,Action<int>,Action,int> choose)
        {
            var scene = _scene!.Assets;
            var editor = _surveyorEditor90!;
            var industries = editor.DriverSetupIndustries98(scene.AssetsDir,scene.MapId);
            var tracks = editor.DriverSetupTrackMarks98().ToArray();
            var commands = ReadDriverRuleAssets98();
            var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
            var stored = data[TimetableRule98.Schedule]!.AsObject();
            var items = stored.Where(row => !row.Key.StartsWith("__",StringComparison.Ordinal))
                .Select(row => row.Value!.DeepClone().AsObject()).ToList();
            string train = data[TimetableRule98.Train]!.GetValue<string>();
            var page = HudOptionsPage98(title,profile,restore);
            page.RuleScroll98 = true;
            page.Ok = () =>
            {
                try
                {
                    var entries = new JsonObject();
                    for (int i = 0; i < items.Count; i++) entries[i.ToString(CultureInfo.InvariantCulture)] = items[i].DeepClone();
                    foreach (var row in stored.Where(row => row.Key.StartsWith("__",StringComparison.Ordinal)))
                        entries[row.Key] = row.Value?.DeepClone();
                    data[TimetableRule98.Schedule] = entries;
                    data[TimetableRule98.Train] = train;
                    if (!JsonNode.DeepEquals(data,SurveyorSetHtmlPages98.Parse(rule.Instance)))
                        draft.SetTypedRuleInstance98(rule.SourceKey,TimetableRule98.Asset,JsonSerializer.SerializeToElement(data));
                }
                finally { restore(); }
            };
            Describe();

            RuleText98 Link(string id,string title,string value,Action click)
            {
                page.Commands[id] = click;
                return new(value,new(id,title,0));
            }

            RuleText98 Pick(string id,string caption,string value,string[] options,Action<int> select) =>
                Link(id,caption,value,() => choose(caption,options,index => { select(index); Describe(); },Describe,
                    Math.Max(0,Array.IndexOf(options,value))));

            void AddRow(List<RuleText98[]> text,int index)
            {
                string[] names = industries.Select(row => row.Name).ToArray();
                text.Add([Pick("add-destination/" + index,"Select industry","Add industry",names,
                    selected => items.Insert(index,TimetableRule98.NewRow(1,names[selected]))),
                    Pick("add-destination-tm/" + index,"Select trackmark","Add trackmark",tracks,
                        selected => items.Insert(index,TimetableRule98.NewRow(2,tracks[selected])))]);
            }

            void Describe()
            {
                page.Commands.Clear();
                string[] names = editor.TrainControlLocomotives98().ToArray();
                List<RuleText98[]> text = [[new("Locomotive "),Pick("select-train","Select locomotive",
                    train.Length == 0 ? "Select" : train,names,index => train = names[index])]];
                AddRow(text,0);
                for (int i = 0; i < items.Count; i++)
                {
                    int index = i;
                    var row = items[i];
                    string destination = row["destinationname"]!.GetValue<string>();
                    bool trackmark = row["mode"]![0]!.GetValue<int>() == 2;
                    string[] destinations = trackmark ? tracks : industries.Select(industry => industry.Name).ToArray();
                    text.Add([Pick("destinationName/" + index,"Select destination",destination,destinations,selected =>
                    {
                        row["destinationname"] = destinations[selected];
                        row["trackname"] = "None";
                    }), Link("remove/" + index,"Remove destination","Remove",() => { items.RemoveAt(index); Describe(); })]);
                    if (!trackmark)
                    {
                        var options = industries.FirstOrDefault(industry => industry.Name == destination)?.Destinations ?? [];
                        string key = row["trackname"]!.GetValue<string>();
                        string[] labels = ["None",.. options.Select(option => option.Label)];
                        text.Add([Pick("trackName/" + index,"Select industry track",
                            options.FirstOrDefault(option => option.Track == key).Label ?? key,labels,
                            selected => row["trackname"] = selected == 0 ? "None" : options[selected-1].Track)]);
                    }
                    string? command = row["command"] is JsonObject asset ? asset["kuid"]?.GetValue<string>() : null;
                    string[] commandNames = ["None",.. commands.Select(option => option.Title)];
                    text.Add([Pick("command/" + index,"Select command",commands.FirstOrDefault(option => option.Key == command)?.Title ?? "None",
                        commandNames, selected => row["command"] = selected == 0 ? null :
                            DriverCommandRules98.WriteKuid(commands[selected-1].Key,commands[selected-1].Version))]);
                    text.Add([Time(row,index,"arrivaltime","Arrival"),Time(row,index,"departuretime","Departure")]);
                    AddRow(text,index+1);
                }
                page.RuleParagraphs98 = text.ToArray();
                ShowSurveyorDialog96(page);
            }

            RuleText98 Time(JsonObject row,int index,string key,string title)
            {
                float fraction = (float)CompiledSessionProperties83.Number(JsonSerializer.SerializeToElement(row),key);
                string value = GslHost.ScheduleTime83(fraction);
                return Link(key + "/" + index,title,title + " " + value,() =>
                {
                    var entry = NewSurveyorDialog96("PropEditString",title);
                    entry.RuleBehind98 = page;
                    SetText96(entry,"NAME",title);
                    SetText96(entry,"EDIT",value);
                    entry.Cancel = Describe;
                    entry.Ok = () =>
                    {
                        string input = Text96(entry,"EDIT").Trim();
                        if (input.Length is 3 or 4 && int.TryParse(input,NumberStyles.None,CultureInfo.InvariantCulture,out int digits))
                            input = $"{digits / 100:00}:{digits % 100:00}";
                        if (TimeOnly.TryParseExact(input,["H:mm","HH:mm","H:mm:ss","HH:mm:ss"],CultureInfo.InvariantCulture,
                            DateTimeStyles.None,out var time))
                        {
                            float normalized = time.Hour / 24f + time.Minute / 1440f + time.Second / 86400f - .5f;
                            row[key] = new JsonArray(JsonValue.Create(normalized < 0 ? normalized+1 : normalized));
                        }
                        Describe();
                    };
                    ShowSurveyorDialog96(entry);
                });
            }
        }
    }
}
#endif
