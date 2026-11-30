#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    internal sealed class SurveyorStationVisit98(JsonElement original)
    {
        internal int Mode { get; set; } = StationVisitRule98.Mode(original);
        internal List<string> Industries { get; } = StationVisitRule98.Industries(original).ToList();
    }

    public sealed partial class SurveyorAuthoring93
    {
        internal void SetStationVisit98(SurveyorRule93 rule, SurveyorStationVisit98 station, SurveyorTrainFilter98 filter)
        {
            var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
            var industry = data[StationVisitRule98.Industry]!.AsObject();
            WriteRuleNames98(industry, StationVisitRule98.Names, station.Industries);
            industry["mode"] = new JsonArray(station.Mode);
            WriteTrainFilter98(data, filter);
            SetTypedRuleInstance98(rule.SourceKey, StationVisitRule98.Asset, JsonSerializer.SerializeToElement(data));
        }

        private static void ValidateStationVisit98(JsonElement original, JsonElement edited)
        {
            ValidateTriggerCheckGroup98(TrainFilterGroup98, original.GetProperty(TrainFilterGroup98), edited.GetProperty(TrainFilterGroup98));
            if (!edited.GetProperty(StationVisitRule98.Industry).GetProperty("mode")[0].TryGetInt32(out int mode) || mode is < 0 or > 5)
                throw new InvalidDataException("Unknown original station-visit mode.");
            var before = SurveyorSetHtmlPages98.Parse(original);
            var after = SurveyorSetHtmlPages98.Parse(edited);
            WriteRuleNames98(before[StationVisitRule98.Industry]!.AsObject(), StationVisitRule98.Names,
                ReadRuleNames98(edited.GetProperty(StationVisitRule98.Industry).GetProperty(StationVisitRule98.Names)));
            before.Remove(TrainFilterGroup98);
            after.Remove(TrainFilterGroup98);
            ValidatePropertyShape(JsonSerializer.SerializeToElement(before), JsonSerializer.SerializeToElement(after));
        }
    }
}

namespace TrainzLab.Engine
{
    public sealed partial class TrainzLabWindow
    {
        private void AddStationVisitRows98(SvDialog96 page, SurveyorStationVisit98 station, List<RuleText98[]> rows,
            Action<string,IReadOnlyList<string>,Action<int>,Action,int> choose, Action changed, Action restore)
        {
            var text = StationVisitRule98.Labels;
            string[] modes = Enumerable.Range(0, 6).Select(index => text["mode-desc-" + index]).ToArray();
            string modeCaption = text["interface-helper-mode-desc"];
            page.Commands["station/mode"] = () => choose(modeCaption, modes[..5], index =>
            {
                station.Mode = index;
                changed();
            }, restore, Math.Min(4, station.Mode));
            rows.Add([new(text["interface-helper-industry"], White: true)]);
            rows.Add([new(text["mode-desc"].Replace("$0", "", StringComparison.Ordinal), White: true),
                new(modes[Math.Clamp(station.Mode,0,5)], new("station/mode",modeCaption,0))]);

            for (int i = 0; i < station.Industries.Count; i++)
            {
                int index = i;
                string link = "station/delete/" + index;
                page.Commands[link] = () => { station.Industries.RemoveAt(index); changed(); };
                string delete = text["interface-helper-industry-del-desc"];
                rows.Add([new(station.Industries[index], White: true), new(delete, new(link,delete,0))]);
            }

            string add = text["interface-helper-industry-add-desc"];
            page.Commands["station/add"] = () =>
            {
                var assets = _scene!.Assets;
                var catalogue = _surveyorEditor90!.ResourceCatalogue98(assets.AssetsDir,assets.MapId);
                var choices = catalogue.Targets.Where(target => target.Industry && target.Name.Length != 0 &&
                    !station.Industries.Contains(target.Name, StringComparer.Ordinal)).Select(target => target.Name).ToArray();
                choose(text["interface-helper-add-industry"],choices,index => { station.Industries.Add(choices[index]); changed(); },restore,0);
            };
            rows.Add([new(add, new("station/add",add,0))]);
        }
    }
}
#endif
