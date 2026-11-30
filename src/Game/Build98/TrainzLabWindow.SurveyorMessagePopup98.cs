#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using static TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorMessagePopup98;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorMessagePopup98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        const string customField = "message-popup/custom-text";
        string? prior = draft.Snapshot().MessagePopupText98;
        var edit = new SurveyorMessagePopup98(rule.Instance);
        var htmlAssets = ReadSurveyorRuleHtmlAssets98().Select(asset =>
            new MessagePopupIcon98(asset.Name, asset.Identity, "")).ToArray();
        var icons = MessagePopupIcon98.Load(_options.AssetsDir);
        string blank = strings["msg-box-blank-string"];
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleBlackText98 = true;
        page.RuleScroll98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Edit[customField] = new NativeSettingsEditor(false) { AllowLineBreaks = true };
        SetText96(page, customField, prior ?? "");
        page.Cancel = restore;
        bool changed = false;
        page.Ok = () =>
        {
            try
            {
                string text = Text96(page, customField);
                if (changed || text != (prior ?? ""))
                    draft.SetMessagePopup98(rule.SourceKey, edit, text == (prior ?? "") ? prior : text);
            }
            finally { restore(); }
        };
        Describe();

        void Change(Action run)
        {
            run();
            changed = true;
            page.Focus = null;
            Describe();
        }

        RuleText98 Link(string key, string caption, Action run, int? radio = null)
        {
            string id = "message-popup/" + key;
            page.Commands[id] = run;
            return new(caption, new(id, caption, 0), Checked: radio.HasValue ? edit.Mode == radio : null, RadioValue: radio);
        }

        MessagePopupIcon98? Selected(string key, MessagePopupIcon98[] assets)
            => assets.FirstOrDefault(asset => JsonNode.DeepEquals(asset.Identity, edit.Data[key]));

        void SelectAsset(string key, MessagePopupIcon98[] assets, string label)
        {
            var current = Selected(key, assets);
            IEnumerable<string> names = assets.Select(asset => asset.Name).Where(name => name != current?.Name);
            if (current is not null) names = names.Prepend(current.Name);
            string[] ordered = names.ToArray();
            choose(strings[label], ordered, i => Change(() =>
                edit.Data[key] = assets.First(asset => asset.Name == ordered[i]).Identity.DeepClone()), Describe, 0);
        }

        void EditText(string key, string label)
        {
            var entry = NewSurveyorDialog96("PropEditString", strings[label]);
            entry.RuleBehind98 = page;
            SetText96(entry, "NAME", strings[label]);
            SetText96(entry, "EDIT", edit.Data[key]?.GetValue<string>() ?? "");
            entry.Cancel = Describe;
            entry.Ok = () => Change(() =>
            {
                string value = Text96(entry, "EDIT");
                edit.Data[key] = key == PageName ? NormalizePageName(value) : value;
            });
            ShowSurveyorDialog96(entry);
        }

        void Describe()
        {
            page.Commands.Clear();
            List<RuleText98[]> rows =
            [
                [new(strings["mode-label"])],
                [Link("mode/0", strings["mode-session-string"], () => Change(() => edit.Mode = 0), 0)],
                [Link("mode/1", strings["mode-asset-page"], () => Change(() => edit.Mode = 1), 1)],
                [Link("mode/2", strings["mode-asset-string"], () => Change(() => edit.Mode = 2), 2)]
            ];
            if (edit.Mode == 0)
            {
                var icon = Selected(IconAsset, icons);
                string image = icon?.Image ?? "session_direct83_m18_1263_no_icon.png";
                if (icon is not null) EnsureSurveyorRuleImage98(image);
                rows.Add([new(strings["lbl-custom-message-icon"] + "  "), new(strings["lbl-custom-message"])]);
                rows.Add([
                    Link("icon", "", () => SelectAsset(IconAsset, icons, "msg-box-session-name-icon")) with
                        { Picture = image, PictureWidth = 64, PictureHeight = 64 },
                    Link("custom-text", "", () => page.Focus = customField) with { EditKey = customField }
                ]);
                rows.Add(icon is null ? [new(blank)] : [Link("clear-icon", strings["msg-box-clear-icon"],
                    () => Change(() => edit.Data.Remove(IconAsset)))]);
            }
            else if (edit.Mode is 1 or 2)
            {
                bool htmlPage = edit.Mode == 1;
                string asset = htmlPage ? PageAsset : TextAsset;
                string key = htmlPage ? PageName : TextName;
                string prefix = htmlPage ? "msg-box-asset" : "msg-box-text";
                string value = edit.Data[key]?.GetValue<string>() ?? "";
                rows.Add([new(strings["lbl-html-asset"] + "  "), Link("asset", Selected(asset, htmlAssets)?.Name ?? blank,
                    () => SelectAsset(asset, htmlAssets, prefix + "-name-pageasset"))]);
                rows.Add([new(strings[htmlPage ? "lbl-html-page" : "lbl-html-token"] + "  "),
                    Link("name", value.Length == 0 ? blank : value + (htmlPage ? ".html" : ""),
                        () => EditText(key, prefix + "-name-pagename"))]);
            }
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
