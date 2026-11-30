#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private UiImage? OriginalSurveyorDialAsset97f11(string name)
    {
        if (!name.StartsWith("sv97dial:", StringComparison.Ordinal)) return null;
        if (name == "sv97dial:compass-needle")
            return _ui?.Load(Path.Combine(_options.AssetsDir, "effects", "surveyor-environment", "dial", "compass-needle.png"));
        var dial = EnvironmentAssets97f11.Load(_options.AssetsDir).LightingDial;
        var texture = name["sv97dial:".Length..] switch
        {
            "surround" => dial?.Surround,
            "knob" => dial?.Knob,
            "shine" => dial?.Shine,
            "notch" => dial?.Notch,
            "mark-off" => dial?.MarkOff,
            "mark-on" => dial?.MarkOn,
            _ => null,
        };
        return texture is null ? null : _ui?.Load(EnvironmentAssets97f11.PathOf(_options.AssetsDir, texture));
    }

    private void DrawOriginalLightingDial97f11(string key, float x, float y, float width, float height, float value)
    {
        var ui = _ui!;
        var art = EnvironmentAssets97f11.Load(_options.AssetsDir).LightingDial ??
            throw new InvalidDataException("Missing original lighting dial texture group -1:6210.");
        UiImage Slot(EnvironmentAssets97f11.Source source) => ui.Load(EnvironmentAssets97f11.PathOf(_options.AssetsDir, source));
        // IDial::Draw at 0x68bcd0, slots and order from the pinned texture group.
        float dial = .1f + value * (.9f - .1f);
        float radians = MathF.PI + dial * 6.28f;
        var color = key switch
        {
            "FRED" => new Vector4(dial, 0, 0, 1),
            "FGRE" => new Vector4(0, dial, 0, 1),
            _ => new Vector4(0, 0, dial, 1),
        };
        ui.Image(Slot(art.Surround), x, y, width, height, Vector4.One);
        ui.Image(Slot(art.Swatch), x, y, width, height, color);
        ui.ImageRotated(Slot(art.Knob), x, y, width, height, radians, Vector4.One);
        ui.Image(Slot(art.Shine), x, y, width, height, Vector4.One);
        ui.ImageRotated(Slot(art.Notch), x, y, width, height, radians, Vector4.One);
    }

    private sealed class EnvironmentChoice97f11
    {
        internal string? Sky;
        internal string? Water;
        internal int WeatherKind;
        internal int WeatherMode;
    }

    private void BindEnvironmentChoices97f11(SvDialog96 dialog, EnvironmentChoice97f11 draft,
        SurveyorEnvironment93 value, string? sourceWater, Action preview, Action changeWeatherPreset)
    {
        var catalogue = EnvironmentAssets97f11.Load(_options.AssetsDir);
        draft.Sky = value.SkyAsset97f11;
        draft.Water = value.WaterAsset97f11;
        draft.WeatherKind = value.WeatherKind;
        draft.WeatherMode = value.WeatherMode;
        Bind("ENVI", "SKYF", "Sky", catalogue.Skies.Select(s => (s.Id, s.Name)),
            value.SkyAsset97f11 ?? _renderer?.DefaultSkyId97f11(), id => draft.Sky = id);
        Bind("WTER", "WATF", "Water", catalogue.Waters.Select(w => (w.Id, w.Name)),
            value.WaterAsset97f11 ?? EnvironmentAssets97f11.WaterReplacement(sourceWater), id => draft.Water = id);
        dialog.Commands["PWEA"] = () =>
        {
            var weather = NewSurveyorDialog96("EnvironmentWeather97f11");
            weather.Options["WEAT"] = EnvironmentDraft92.WeatherNames.ToArray();
            weather.Options["MODE"] = EnvironmentDraft92.ModeNames.ToArray();
            weather.Choice["WEAT"] = draft.WeatherKind;
            weather.Choice["MODE"] = draft.WeatherMode;
            weather.Cancel = () => ShowSurveyorDialog96(dialog);
            weather.Ok = () =>
            {
                draft.WeatherKind = weather.Choice["WEAT"];
                draft.WeatherMode = weather.Choice["MODE"];
                changeWeatherPreset();
                ShowSurveyorDialog96(dialog);
            };
            ShowSurveyorDialog96(weather);
        };
        void Bind(string key, string filterKey, string title, IEnumerable<(string Id, string Name)> assets,
            string? selected, Action<string> set)
        {
            var rows = assets.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            dialog.Options[key] = rows.Select(row => row.Name).ToArray();
            dialog.Choice[key] = Math.Max(0, Array.FindIndex(rows, row => row.Id == selected));
            dialog.Commands[key + ":select"] = () => set(rows[dialog.Choice[key]].Id);
            void OpenFilter()
            {
                var list = NewSurveyorDialog96("EnvironmentAssetSearch97f11", title);
                var results = Array.Empty<int>();
                void RefreshResults()
                {
                    var search = Text96(list, "KEYW").Trim();
                    results = Enumerable.Range(0, rows.Length)
                        .Where(i => rows[i].Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                                    rows[i].Id.Contains(search, StringComparison.OrdinalIgnoreCase)).ToArray();
                    list.Options["ASST"] = results.Select(i => rows[i].Name).ToArray();
                    list.ListScroll = 0;
                    list.Choice["ASST"] = Array.IndexOf(results, dialog.Choice[key]);
                    list.OkEnabled = list.Choice["ASST"] >= 0;
                }
                list.Commands["KEYW:change"] = RefreshResults;
                list.Commands["CLER"] = () => { SetText96(list, "KEYW", ""); RefreshResults(); };
                list.Commands["ASST:select"] = () => list.OkEnabled = true;
                list.Commands["ASST:double"] = () => CloseSurveyorDialog96(true);
                list.Cancel = () => ShowSurveyorDialog96(dialog);
                list.Ok = () =>
                {
                    if ((uint)list.Choice["ASST"] < (uint)results.Length)
                    {
                        dialog.Choice[key] = results[list.Choice["ASST"]];
                        dialog.Commands[key + ":select"]();
                        preview();
                    }
                    ShowSurveyorDialog96(dialog);
                };
                RefreshResults();
                ShowSurveyorDialog96(list);
            }
            dialog.Commands[filterKey] = () =>
            {
                dialog.OpenEnvironmentDrop350 = null;
                OpenFilter();
            };
        }
    }
}
#endif
