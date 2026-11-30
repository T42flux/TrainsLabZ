#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorPlayWave98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> labels, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
        var assets = ReadSurveyorRuleHtmlAssets98();
        string[] names = assets.Select(asset => asset.Name).ToArray();
        string wave = PlayWaveRule98.WaveName(data[PlayWaveRule98.Wave]?.GetValue<string>());
        var playbackFlag = data[PlayWaveRule98.Sleep]?.DeepClone() ?? new JsonArray(1);
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleBlackText98 = true;
        page.RuleScroll98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Cancel = restore;
        bool changed = false;
        page.Ok = () =>
        {
            try
            {
                if (!changed || data[PlayWaveRule98.Asset] is null) return;
                data[PlayWaveRule98.Wave] = wave;
                data[PlayWaveRule98.Sleep] = playbackFlag;
                draft.SetPlayWave98(rule.SourceKey, JsonSerializer.SerializeToElement(data));
            }
            finally { restore(); }
        };
        Describe();

        void EditName()
        {
            string heading = labels["display-name-wavefile"];
            var entry = NewSurveyorDialog96("PropEditString", heading);
            entry.RuleBehind98 = page;
            SetText96(entry, "NAME", heading);
            SetText96(entry, "EDIT", wave);
            entry.Cancel = Describe;
            entry.Ok = () =>
            {
                wave = PlayWaveRule98.WaveName(Text96(entry, "EDIT"));
                changed = true;
                Describe();
            };
            ShowSurveyorDialog96(entry);
        }

        void Describe()
        {
            int selected = Array.FindIndex(assets, asset => JsonNode.DeepEquals(asset.Identity, data[PlayWaveRule98.Asset]));
            string currentAsset = selected < 0 ? Regex.Replace(labels["click_to_select"], "<[^>]+>", "") : names[selected];
            const string assetLink = "play-wave/asset", waveLink = "play-wave/wavefile";
            page.Commands[assetLink] = () => choose(labels["display-name-asset"], names, index =>
            {
                data[PlayWaveRule98.Asset] = assets[index].Identity.DeepClone();
                changed = true;
                Describe();
            }, Describe, Math.Max(0, selected));
            page.Commands[waveLink] = EditName;
            var sentence = Regex.Split(Regex.Replace(labels["html_description"], "<[^>]+>", ""), @"(\$[01])")
                .Where(part => part.Length != 0).Select(part => part switch
                {
                    "$0" => new RuleText98(wave + ".wav", new(waveLink, labels["display-name-wavefile"], 0)),
                    "$1" => new RuleText98(currentAsset, new(assetLink, labels["display-name-asset"], 0)),
                    _ => new RuleText98(part)
                }).ToArray();
            page.RuleParagraphs98 = [sentence, [new(labels[playbackFlag[0]!.GetValue<int>() != 0 ? "sleep_mode_false" : "sleep_mode_true"])]];
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
