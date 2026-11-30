using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>SETTINGS-1 / SETTINGS-REF-2 shell acceptance.
///
/// Launcher surface: the "Trainz Settings" dialog measured against the
/// user-supplied original frames (`Settings\General\...13-17-53-358`,
/// `Settings\Sound\...19-36-45-881`, `Settings\Video\...19-36-47-836`). The
/// checks below name what the frames show: four category rows with separate
/// icon plates, the General Planet Auran block with exactly two message lines,
/// the Sound tick slider ending `max` and the green 3-D check, the Video
/// `Resolution Scaling:` slider ending `Faster` and the restart note, the
/// source alternating row colours, and no port-invented display rows or engine
/// addresses.
/// Driver surface: the separate original driver settings page
/// (<c>$drvr_settings_btn_lbl</c> "Settings"): units Default/Metric/Imperial,
/// de-rail level None/Arcade/Realistic and Saved Settings Load/Save/Delete, with
/// no launcher login block. It stays reachable through the browser's
/// "Driver Settings..." entry; the driver's "Options..." opens the frame-
/// faithful Trainz Settings dialog (the split is flagged for user confirmation
/// in the receipt).
///
/// Process 1 (<c>settings</c>) drives the pages through the same controls a
/// player uses and checks the real consumers and settings.json. Process 2
/// (<c>settings-restore</c>) is a new process on the same state directory and
/// proves the preferences and the saved settings file persisted.
///
/// The scenario never writes the settings file directly: clicks run the product
/// handlers and persistence is read back from disk.</summary>
public sealed partial class TrainzLabWindow
{
    private void QueueSettingsAcceptance(
        Action<string, Action?, Func<bool>?, int> step,
        Action<string> Capture,
        Action<string, Func<bool>, Func<string>?> check)
    {
        int waitStart = -1;
        void Step(string label, Action? run = null, Func<bool>? done = null, int max = 900)
            => step(label, run, done, max);
        void WaitFrames(int frames, string what)
            => Step($"wait {frames}f {what}", () => waitStart = _shellFrame,
                () => waitStart >= 0 && _shellFrame - waitStart >= frames);
        void Click(string id) => Step($"click {id}", () => ShellSyntheticClick(id), () => true);
        void OpenLauncherSettings()
        {
            Click("browser-menu");
            Click("main-settings");
            WaitFrames(2, "Trainz Settings dialog");
        }
        void OpenDriverSettings()
        {
            Click("browser-menu");
            Click("main-driver-settings");
            WaitFrames(2, "driver settings page");
        }
        UiControl? Find(string id) => _shellControls.FirstOrDefault(c => c.Id == id);
        string ControlText(string id) => Find(id)?.Text ?? "";
        bool ControlSelected(string id) => Find(id)?.Selected == true;
        bool TextHas(string text) => SettingsTextDrawn.Any(drawn => drawn == text);
        bool DriverTextHas(string text) => DriverSettingsTextDrawn.Any(drawn => drawn == text);
        bool TextContains(string part) => SettingsTextDrawn.Any(drawn =>
            drawn.Contains(part, StringComparison.Ordinal));
        // Original133ce8 HTML and repeated real draw packets: selection is by
        // UID, other rows alternate by index. Read the actual painter ledger,
        // including both alpha passes, rather than the old invented history.
        bool CategoryPaintMatches(int selected) =>
            SettingsCategoryPaintDrawn.Count == 4 && SettingsCategoryPaintDrawn.All(p =>
            {
                Vector4 expected = p.Row == selected
                    ? new(85/255f,85/255f,238/255f,204/255f)
                    : (p.Row & 1) == 0
                        ? new(238/255f,238/255f,187/255f,128/255f)
                        : new(221/255f,221/255f,221/255f,128/255f);
                return p.Selected == (p.Row == selected) && p.Rgba == expected && p.Passes == 2;
            });
        bool DriverTextContains(string part) => DriverSettingsTextDrawn.Any(drawn =>
            drawn.Contains(part, StringComparison.Ordinal));
        static bool EngineAddress(string text) =>
            text.Contains("0x", StringComparison.Ordinal) ||
            text.Contains("world+", StringComparison.Ordinal);
        string SettingsJson()
        {
            try
            {
                string path = ShellSettings.PathFor(_options.StateDir);
                return File.Exists(path) ? File.ReadAllText(path) : "";
            }
            catch (IOException) { return ""; }
        }
        bool JsonString(string key, string value)
        {
            try
            {
                using var document = JsonDocument.Parse(SettingsJson());
                return document.RootElement.ValueKind == JsonValueKind.Object &&
                    document.RootElement.TryGetProperty(key, out var property) &&
                    property.ValueKind == JsonValueKind.String &&
                    property.GetString() == value;
            }
            catch (JsonException) { return false; }
        }
        double? JsonNumber(string key)
        {
            try
            {
                using var document = JsonDocument.Parse(SettingsJson());
                if (document.RootElement.ValueKind != JsonValueKind.Object ||
                    !document.RootElement.TryGetProperty(key, out var property) ||
                    property.ValueKind != JsonValueKind.Number)
                    return null;
                return property.GetDouble();
            }
            catch (JsonException) { return null; }
        }
        string LibraryDirectory() => ShellSettingsLibrary.DirectoryFor(_options.StateDir);
        int LibraryCount() => Directory.Exists(LibraryDirectory())
            ? Directory.EnumerateFiles(LibraryDirectory(), "*.json").Count() : 0;
        string LibraryNames() => Directory.Exists(LibraryDirectory())
            ? string.Join(",", Directory.EnumerateFiles(LibraryDirectory(), "*.json")
                .Select(Path.GetFileNameWithoutExtension).OrderBy(name => name)) : "(missing)";

        // Read the rendered PNG, independently of the geometry/colour constants.
        // Original matched-aspect mask: 149 green pixels in a 21x21 bbox.
        (int N, int W, int H, int R, int G, int B)? SoundTickPixels()
        {
            var frame = R10Capture("settings-launcher-sound");
            if (frame is null) return null;
            float k = frame.Width/1600f;
            float dy = .11f*(frame.Height - 763f*k);
            int minX=frame.Width,minY=frame.Height,maxX=-1,maxY=-1,n=0;
            var reds=new List<int>();var greens=new List<int>();var blues=new List<int>();
            for(int y=(int)MathF.Round(175*k+dy);y<(int)MathF.Round(215*k+dy);y++)
            for(int x=(int)MathF.Round(745*k);x<(int)MathF.Round(790*k);x++)
            {
                var (r,g,b)=frame.At(x,y);
                if(g<=120 || g<=1.5f*r || g<=1.4f*b)continue;
                n++;minX=Math.Min(minX,x);minY=Math.Min(minY,y);
                maxX=Math.Max(maxX,x);maxY=Math.Max(maxY,y);
                reds.Add(r);greens.Add(g);blues.Add(b);
            }
            return n==0 ? (0,0,0,0,0,0) :
                (n,maxX-minX+1,maxY-minY+1,R10Median(reds),R10Median(greens),R10Median(blues));
        }

        // (a) Launcher surface: frame-verified Trainz Settings dialog.
        Capture("settings-main-menu");
        OpenLauncherSettings();
        check("SETTINGS-REF-2 launcher dialog opens with the original title",
            () => _shellSettingsOpen && !_driverSettingsOpen && TextHas("Trainz Settings"),
            () => $"open={_shellSettingsOpen} title={TextContains("Trainz Settings")}");
        check("SETTINGS-REF-2 launcher has the four frame-verified category rows",
            () => Enumerable.Range(0, 4).All(index => Find("settings-tab-" + index) is not null) &&
                Find("settings-tab-4") is null &&
                CategoryPaintMatches(0),
            () => "tabs=" + string.Join(",", _shellControls
                .Where(control => control.Id.StartsWith("settings-tab-", StringComparison.Ordinal))
                .Select(control => control.Text)));
        check("SETTINGS-REF-2 launcher tab labels and descriptions match the original frame",
            () => ControlText("settings-tab-0") == "General Settings" &&
                ControlText("settings-tab-1") == "Surveyor Settings" &&
                ControlText("settings-tab-2") == "Sound Settings" &&
                ControlText("settings-tab-3") == "Video Settings" &&
                TextHas("General Trainz settings") &&
                TextHas("Settings for the Surveyor module.") &&
                TextHas("Sound settings for Trainz") &&
                TextHas("Graphical detail settings."),
            () => string.Join(" | ", SettingsTextDrawn));

        // Independent original-frame targets; do not derive these values from
        // the product constants (that would let the old tiny controls pass).
        check("CODEX-UI-1 settings footer matches reference size and centres", () =>
        {
            var ok = Find("settings-close"); var cancel = Find("settings-cancel");
            float k = ShellUiW / 1600f;
            return ok is not null && cancel is not null &&
                MathF.Abs(ok.W - 35.57f*k) <= 1f &&
                MathF.Abs(ok.H - 35.57f*k) <= 1f &&
                MathF.Abs(cancel.W - 35f*k) <= 1f &&
                MathF.Abs(ok.X + ok.W/2 - 1072f*k) <= 1.5f &&
                MathF.Abs(cancel.X + cancel.W/2 - 1120.6f*k) <= 1.5f &&
                MathF.Abs(ok.Y + ok.H/2 - (ShellUiH*.11f + 608.8f*k)) <= 1.5f;
        }, () => $"ok={Find("settings-close")?.W:F2}px " +
            $"centre={Find("settings-close")?.X + Find("settings-close")?.W/2:F2}," +
            $"{Find("settings-close")?.Y + Find("settings-close")?.H/2:F2}");

        // General page: the frame's Planet Auran block and its two exact lines.
        check("SETTINGS-REF-2 General has the Planet Auran heading and both fields",
            () => TextHas("Planet Auran login details") && TextHas("Username:") &&
                TextHas("Password:") && Find("settings-username") is not null &&
                Find("settings-password") is not null,
            () => string.Join(" | ", SettingsTextDrawn));
        check("SETTINGS-REF-2 General shows exactly the frame's two message lines",
            () => TextHas("No Planet Auran login details set.") &&
                TextHas("To create an account please visit the Auran website by tapping here.") &&
                !TextHas("To create an account please visit the Auran website by") &&
                !TextHas("tapping here."),
            () => string.Join(" | ", SettingsTextDrawn));
        check("SETTINGS-REF-2 General exposes no engine addresses",
            () => SettingsTextDrawn.All(drawn => !EngineAddress(drawn)),
            () => string.Join(" | ", SettingsTextDrawn.Where(EngineAddress)));
        Capture("settings-launcher-general");
        Click("settings-username");
        check("SETTINGS-REF-2 tapping a login field reports unavailable account services",
            () => TextHas("Account services are unavailable in this build."),
            () => string.Join(" | ", SettingsTextDrawn.Where(drawn =>
                drawn.Contains("Account", StringComparison.Ordinal))));
        Capture("settings-launcher-general-notice");

        // Sound page: frame-faithful slider and 3-D check; no invented port rows.
        Click("settings-tab-2");
        WaitFrames(1, "launcher sound page");
        check("SETTINGS-REF-2 Sound keeps the frame labels and controls",
            () => ControlText("settings-tab-2") == "Sound Settings" &&
                TextHas("Sound Volume:") && TextHas("max") &&
                TextHas("Enable 3D sound effects:") &&
                Find("set-volume") is not null && Find("set-3d") is not null,
            () => string.Join(" | ", SettingsTextDrawn));
        check("SETTINGS-REF-2 Sound has no invented port rows",
            () => !TextContains("Port volume control") &&
                !TextContains("Sound volume: ") &&
                Find("set-fov") is null,
            () => string.Join(" | ", SettingsTextDrawn));
        check("SETTINGS-SOURCE-70 Sound selects blue; other rows keep source index colours",
            () => CategoryPaintMatches(2) && _settingsTab == 2,
            () => $"paint={string.Join(";",SettingsCategoryPaintDrawn)} tab={_settingsTab}");
        check("SETTINGS-REF-2 the 3-D check is a real ticked control",
            () => Find("set-3d") is UiControl check3d && check3d.Enabled &&
                check3d.Text == "Enable 3D sound effects:",
            () => $"control={Find("set-3d")?.Id ?? "(missing)"} " +
                $"enabled={Find("set-3d")?.Enabled}");
        Capture("settings-launcher-sound");
        check("CODEX-UI-1 rendered Sound tick is 149 +/-15 green pixels in 21x21", () =>
        {
            var m=SoundTickPixels();float k=ShellUiW/1600f;
            return m is { } v && MathF.Abs(v.N-149*k*k)<=15*k*k &&
                MathF.Abs(v.W-21*k)<=1 && MathF.Abs(v.H-21*k)<=1 &&
                Math.Abs(v.R-73)<=3 && Math.Abs(v.G-191)<=3 && Math.Abs(v.B-34)<=3;
        }, () => SoundTickPixels() is { } v
            ? $"green={v.N} bbox={v.W}x{v.H} median={v.R},{v.G},{v.B}"
            : "settings-launcher-sound capture missing");
        Click("set-volume");
        check("SETTINGS-REF-2 the tick slider writes a snapped real sound volume",
            () => Math.Abs(_shellSettings.SoundVolume - .5f) < .01f &&
                JsonNumber("SoundVolume") is { } volume && Math.Abs(volume - .5) < .01,
            () => $"volume={_shellSettings.SoundVolume:F2} json={JsonNumber("SoundVolume")}");
        Capture("settings-launcher-sound-half");
        Click("set-3d");
        check("the 3-D checkbox switches the persisted sound preference off",
            () => !_shellSettings.Sound3D && !TextHas("3D sound effects are always enabled in this build."),
            () => string.Join(" | ", SettingsTextDrawn.Where(drawn =>
                drawn.Contains("3D sound", StringComparison.Ordinal))));
        Capture("settings-launcher-sound-3d-notice");

        // Video page: only the frame's slider and restart note.
        Click("settings-tab-3");
        WaitFrames(1, "launcher video page");
        check("SETTINGS-REF-2 Video keeps the frame's Resolution Scaling slider",
            () => ControlText("settings-tab-3") == "Video Settings" &&
                TextHas("Resolution Scaling:") && TextHas("Faster") &&
                Find("set-res-scaling") is not null,
            () => string.Join(" | ", SettingsTextDrawn));
        check("SETTINGS-REF-2 Video shows the exact restart note",
            () => TextHas("Please note that changing the resolution scaling will " +
                "require a restart before taking effect."),
            () => string.Join(" | ", SettingsTextDrawn));
        check("SETTINGS-REF-2 Video has none of the six invented display rows",
            () => new[] { "set-fov", "set-hudscale", "set-vsync", "set-freemouse",
                    "set-freefly", "set-autopause" }
                    .All(id => Find(id) is null) &&
                !TextContains("Camera field of view") &&
                !TextContains("Interface size") &&
                !TextContains("Vertical sync") &&
                !TextContains("Free camera button") &&
                !TextContains("Free camera movement") &&
                !TextContains("Pause when the window loses focus"),
            () => "leftover=" + string.Join(",", _shellControls
                .Where(control => control.Id.StartsWith("set-", StringComparison.Ordinal))
                .Select(control => control.Id)));
        check("SETTINGS-SOURCE-70 Video selects blue; both even rows stay yellow by index",
            () => CategoryPaintMatches(3) && _settingsTab == 3,
            () => $"paint={string.Join(";",SettingsCategoryPaintDrawn)} tab={_settingsTab}");
        Capture("settings-launcher-video");
        Click("set-res-scaling");
        check("SETTINGS-REF-2 the resolution slider writes the restart-time preference",
            () => JsonNumber("ResolutionScaling") is { } scaling &&
                Math.Abs(scaling - .5) < .01,
            () => $"json={JsonNumber("ResolutionScaling")}");

        // Surveyor stays an honest placeholder by instruction; it is not built.
        Click("settings-tab-1");
        WaitFrames(1, "launcher surveyor placeholder");
        check("SETTINGS-REF-2 Surveyor is an honest deferred placeholder",
            () => TextHas("Surveyor Settings") &&
                TextContains("deferred in this port at the user's request") &&
                TextContains("placeholder") &&
                !TextContains("recovered") &&
                !TextContains("0x") &&
                Find("settings-tab-1") is not null,
            () => string.Join(" | ", SettingsTextDrawn));
        Capture("settings-launcher-surveyor");

        // Cancel must restore both sliders exactly; the old scenario only had audio.
        Click("settings-cancel");
        WaitFrames(1, "launcher settings closed");
        check("SETTINGS-REF-2 the launcher closes without touching driver settings",
            () => !_shellSettingsOpen && !_driverSettingsOpen,
            () => $"launcher={_shellSettingsOpen} driver={_driverSettingsOpen}");
        check("SETTINGS-REF-2 Cancel restores the opened sound and resolution values",
            () => Math.Abs(_shellSettings.SoundVolume - 1f) < .01f &&
                JsonNumber("SoundVolume") is { } restoredVolume &&
                Math.Abs(restoredVolume - 1) < .01 &&
                JsonNumber("ResolutionScaling") is { } restoredScaling &&
                Math.Abs(restoredScaling - 1) < .01,
            () => $"volume={_shellSettings.SoundVolume:F2} " +
                $"jsonScaling={JsonNumber("ResolutionScaling")}");

        // Apply the new values for the restore process.
        OpenLauncherSettings();
        Click("settings-tab-2");
        Click("set-volume");
        Click("settings-tab-3");
        Click("set-res-scaling");
        Click("settings-close");
        WaitFrames(1, "launcher settings applied");
        check("SETTINGS-REF-2 Apply persists both sliders for the fresh process",
            () => !_shellSettingsOpen &&
                JsonNumber("SoundVolume") is { } appliedVolume &&
                Math.Abs(appliedVolume - .5) < .01 &&
                JsonNumber("ResolutionScaling") is { } appliedScaling &&
                Math.Abs(appliedScaling - .5) < .01,
            () => $"volume={JsonNumber("SoundVolume")} scaling={JsonNumber("ResolutionScaling")}");

        // (b) Driver surface: original driver settings strings, no launcher block,
        // no engine addresses and no lost notes.
        OpenDriverSettings();
        check("SETTINGS-REF-2 driver settings page opens with the original page title",
            () => _driverSettingsOpen && !_shellSettingsOpen && DriverTextHas("SETTINGS"),
            () => $"open={_driverSettingsOpen}");
        check("SETTINGS-REF-2 driver settings has no launcher login block",
            () => !DriverTextContains("Planet Auran") && !DriverTextContains("Username") &&
                !DriverTextContains("Password") &&
                Find("settings-tab-0") is null,
            () => string.Join(" | ", DriverSettingsTextDrawn.Where(drawn =>
                drawn.Contains("Planet", StringComparison.Ordinal) ||
                drawn.Contains("Username", StringComparison.Ordinal) ||
                drawn.Contains("Password", StringComparison.Ordinal))));
        check("SETTINGS-REF-2 driver page shows the original units row",
            () => ControlText("driver-set-units-default") == "Default" &&
                ControlText("driver-set-units-metric") == "Metric" &&
                ControlText("driver-set-units-imperial") == "Imperial" &&
                DriverTextHas("units") && DriverTextHas("Set the measurement of speed"),
            () => $"values={ControlText("driver-set-units-default")}/" +
                $"{ControlText("driver-set-units-metric")}/{ControlText("driver-set-units-imperial")}");
        check("SETTINGS-REF-2 driver page shows the original de-rail level row",
            () => ControlText("driver-set-derail-none") == "None" &&
                ControlText("driver-set-derail-arcade") == "Arcade" &&
                ControlText("driver-set-derail-realistic") == "Realistic" &&
                DriverTextHas("de-rail level") &&
                DriverTextHas("Defines the realism of a derailment"),
            () => $"values={ControlText("driver-set-derail-none")}/" +
                $"{ControlText("driver-set-derail-arcade")}/" +
                $"{ControlText("driver-set-derail-realistic")}");
        check("SETTINGS-REF-2 driver page has no obsolete missing-producer notice or engine addresses",
            () => !DriverTextContains("no derail-warning producer") &&
                DriverSettingsTextDrawn.All(drawn => !EngineAddress(drawn)),
            () => string.Join(" | ", DriverSettingsTextDrawn.Where(EngineAddress)));
        Capture("settings-driver-page");

        Click("driver-set-units-default");
        check("SETTINGS-REF-2 Default selects the original Default unit value",
            () => ControlSelected("driver-set-units-default") && _shellSettings.MetricUnits &&
                JsonString("UnitMode", "Default"),
            () => $"selected={ControlSelected("driver-set-units-default")} " +
                $"metric={_shellSettings.MetricUnits}");
        Click("driver-set-units-metric");
        check("SETTINGS-REF-2 Metric selects metric and the real speed unit is kph",
            () => ControlSelected("driver-set-units-metric") && _shellSettings.MetricUnits &&
                JsonString("UnitMode", "Metric") && DriverTelemetryUnit == "kph" &&
                DriverDistanceText(1000f).EndsWith("km", StringComparison.Ordinal),
            () => $"unit={DriverTelemetryUnit} distance={DriverDistanceText(1000f)}");
        Capture("settings-driver-metric");
        Click("driver-set-units-imperial");
        check("SETTINGS-REF-2 Imperial selects imperial and the real speed unit is mph",
            () => ControlSelected("driver-set-units-imperial") && !_shellSettings.MetricUnits &&
                JsonString("UnitMode", "Imperial") && DriverTelemetryUnit == "mph" &&
                DriverDistanceText(1000f).EndsWith("mi.", StringComparison.Ordinal),
            () => $"unit={DriverTelemetryUnit} distance={DriverDistanceText(1000f)}");
        Capture("settings-driver-imperial");
        Click("driver-settings-close");
        WaitFrames(1, "driver settings closed");
        check("SETTINGS-REF-2 Apply writes the unit preference to settings.json",
            () => !_driverSettingsOpen &&
                ShellSettings.Load(_options.StateDir).EffectiveUnitMode ==
                    ShellSettings.UnitsImperial &&
                JsonString("UnitMode", "Imperial"),
            () => $"disk={ShellSettings.Load(_options.StateDir).EffectiveUnitMode}");

        OpenDriverSettings();
        check("SETTINGS-REF-2 the unit preference survives close and reopen",
            () => ControlSelected("driver-set-units-imperial") && !_shellSettings.MetricUnits,
            () => $"selected={ControlSelected("driver-set-units-imperial")}");
        Click("driver-set-units-metric");
        Click("driver-settings-cancel");
        WaitFrames(1, "driver settings cancelled");
        check("SETTINGS-REF-2 Cancel restores the opened unit state",
            () => !_driverSettingsOpen && !_shellSettings.MetricUnits &&
                ShellSettings.Load(_options.StateDir).EffectiveUnitMode ==
                    ShellSettings.UnitsImperial,
            () => $"live={_shellSettings.MetricUnits} " +
                $"disk={ShellSettings.Load(_options.StateDir).EffectiveUnitMode}");

        OpenDriverSettings();
        Click("driver-set-derail-arcade");
        check("SETTINGS-REF-2 Arcade stores the original de-rail preference",
            () => ControlSelected("driver-set-derail-arcade") &&
                _shellSettings.DerailMode == ShellSettings.DerailArcade &&
                JsonString("DerailMode", "Arcade"),
            () => $"mode={_shellSettings.DerailMode}");
        Capture("settings-driver-derail-arcade");
        Click("driver-set-derail-realistic");
        check("SETTINGS-REF-2 Realistic stores the original de-rail preference",
            () => ControlSelected("driver-set-derail-realistic") &&
                _shellSettings.DerailMode == ShellSettings.DerailRealistic &&
                JsonString("DerailMode", "Realistic"),
            () => $"mode={_shellSettings.DerailMode}");

        check("SETTINGS-REF-2 saved settings has the original labels and buttons",
            () => DriverTextHas("Saved Settings") &&
                ControlText("driver-settings-load") == "Load" &&
                ControlText("driver-settings-save") == "Save" &&
                ControlText("driver-settings-delete") == "Delete",
            () => $"heading={DriverTextHas("Saved Settings")} " +
                $"buttons={ControlText("driver-settings-load")}/" +
                $"{ControlText("driver-settings-save")}/{ControlText("driver-settings-delete")}");
        check("SETTINGS-REF-2 the empty saved settings list is named",
            () => LibraryCount() == 0 && DriverTextHas("No saved settings."),
            () => $"files={LibraryNames()}");
        Click("driver-settings-save");
        WaitFrames(2, "settings saved");
        check("SETTINGS-REF-2 Save writes a named settings file",
            () => LibraryCount() == 1 && Find("driver-profile-0") is { } row &&
                row.Text == "Settings 1",
            () => $"files={LibraryNames()} row={ControlText("driver-profile-0")}");
        Capture("settings-driver-saved");
        Click("driver-set-units-metric");
        Click("driver-set-derail-none");
        Click("driver-profile-0");
        Click("driver-settings-load");
        WaitFrames(1, "settings loaded");
        check("SETTINGS-REF-2 Load restores the saved units and de-rail values",
            () => _shellSettings.EffectiveUnitMode == ShellSettings.UnitsImperial &&
                _shellSettings.DerailMode == ShellSettings.DerailRealistic &&
                JsonString("UnitMode", "Imperial") && JsonString("DerailMode", "Realistic"),
            () => $"unit={_shellSettings.EffectiveUnitMode} derail={_shellSettings.DerailMode}");
        check("SETTINGS-REF-2 Loaded values reach the visible controls",
            () => ControlSelected("driver-set-units-imperial") &&
                ControlSelected("driver-set-derail-realistic"),
            () => $"units={ControlSelected("driver-set-units-imperial")} " +
                $"derail={ControlSelected("driver-set-derail-realistic")}");
        Capture("settings-driver-loaded");

        Click("driver-settings-delete");
        WaitFrames(1, "delete confirmation");
        check("SETTINGS-REF-2 Delete asks the original settings question",
            () => Find("driver-settings-delete-confirm") is not null &&
                Find("driver-settings-delete-cancel") is not null &&
                DriverTextHas("Are you sure you want to delete these settings?") &&
                LibraryCount() == 1,
            () => $"prompt={DriverTextHas("Are you sure you want to delete these settings?")} " +
                $"files={LibraryNames()}");
        Capture("settings-driver-delete-confirm");
        Click("driver-settings-delete-cancel");
        WaitFrames(1, "delete cancelled");
        check("SETTINGS-REF-2 cancelling the delete keeps the settings file",
            () => Find("driver-settings-delete-confirm") is null && LibraryCount() == 1,
            () => $"files={LibraryNames()}");
        Click("driver-settings-delete");
        Click("driver-settings-delete-confirm");
        WaitFrames(2, "settings deleted");
        check("SETTINGS-REF-2 confirming the delete removes the settings file",
            () => LibraryCount() == 0 && DriverTextHas("No saved settings."),
            () => $"files={LibraryNames()}");
        Capture("settings-driver-empty");

        Step("small settings window", () => { ClientSize = new Vector2i(960, 540); ShellResize(960, 540); });
        WaitFrames(3, "small settings");
        check("SETTINGS-REF-2 small window keeps every settings control on screen",
            () => _shellControls.All(control => control.X >= 0 && control.Y >= 0 &&
                control.X + control.W <= ShellUiW && control.Y + control.H <= ShellUiH),
            () => $"{ClientSize.X}x{ClientSize.Y}");
        Capture("settings-small");
        Step("restore window", () => { ClientSize = new Vector2i(1600, 900); ShellResize(1600, 900); });
        WaitFrames(3, "restored window");

        Click("driver-set-units-imperial");
        Click("driver-set-derail-realistic");
        Click("driver-settings-save");
        WaitFrames(1, "final settings saved");
        Click("driver-settings-close");
        WaitFrames(1, "driver settings closed");
        check("SETTINGS-REF-2 final preferences and profile are persisted",
            () => !_driverSettingsOpen && JsonString("UnitMode", "Imperial") &&
                JsonString("DerailMode", "Realistic") && LibraryCount() == 1 &&
                JsonNumber("SoundVolume") is { } volume && Math.Abs(volume - .5) < .01 &&
                JsonNumber("ResolutionScaling") is { } scaling && Math.Abs(scaling - .5) < .01,
            () => $"unit={ShellSettings.Load(_options.StateDir).EffectiveUnitMode} " +
                $"derail={ShellSettings.Load(_options.StateDir).DerailMode} " +
                $"files={LibraryNames()}");
        Capture("settings-closed");
    }

    private void QueueSettingsRestoreAcceptance(
        Action<string, Action?, Func<bool>?, int> step,
        Action<string> Capture,
        Action<string, Func<bool>, Func<string>?> check)
    {
        int waitStart = -1;
        void Step(string label, Action? run = null, Func<bool>? done = null, int max = 900)
            => step(label, run, done, max);
        void WaitFrames(int frames, string what)
            => Step($"wait {frames}f {what}", () => waitStart = _shellFrame,
                () => waitStart >= 0 && _shellFrame - waitStart >= frames);
        void Click(string id) => Step($"click {id}", () => ShellSyntheticClick(id), () => true);
        UiControl? Find(string id) => _shellControls.FirstOrDefault(c => c.Id == id);
        bool ControlSelected(string id) => Find(id)?.Selected == true;
        bool TextHas(string text) => SettingsTextDrawn.Any(drawn => drawn == text);
        bool DriverTextHas(string text) => DriverSettingsTextDrawn.Any(drawn => drawn == text);
        bool DriverTextContains(string part) => DriverSettingsTextDrawn.Any(drawn =>
            drawn.Contains(part, StringComparison.Ordinal));
        static bool EngineAddress(string text) =>
            text.Contains("0x", StringComparison.Ordinal) ||
            text.Contains("world+", StringComparison.Ordinal);
        string LibraryDirectory() => ShellSettingsLibrary.DirectoryFor(_options.StateDir);
        int LibraryCount() => Directory.Exists(LibraryDirectory())
            ? Directory.EnumerateFiles(LibraryDirectory(), "*.json").Count() : 0;
        double? JsonNumber(string key)
        {
            try
            {
                using var document = JsonDocument.Parse(
                    File.ReadAllText(ShellSettings.PathFor(_options.StateDir)));
                if (document.RootElement.ValueKind != JsonValueKind.Object ||
                    !document.RootElement.TryGetProperty(key, out var property) ||
                    property.ValueKind != JsonValueKind.Number)
                    return null;
                return property.GetDouble();
            }
            catch (Exception exception) when (exception is IOException or JsonException)
            {
                return null;
            }
        }

        Capture("settings-restore-menu");
        var disk = ShellSettings.Load(_options.StateDir);
        check("SETTINGS-REF-2 fresh process loads the persisted unit preference",
            () => disk.EffectiveUnitMode == ShellSettings.UnitsImperial && !disk.MetricUnits,
            () => $"unit={disk.EffectiveUnitMode} metric={disk.MetricUnits}");
        check("SETTINGS-REF-2 fresh process loads the persisted de-rail preference",
            () => disk.DerailMode == ShellSettings.DerailRealistic,
            () => $"derail={disk.DerailMode}");
        check("SETTINGS-REF-2 fresh process loads the persisted sliders",
            () => Math.Abs(disk.SoundVolume - .5f) < .01f &&
                JsonNumber("ResolutionScaling") is { } diskScaling &&
                Math.Abs(diskScaling - .5) < .01,
            () => $"volume={disk.SoundVolume:F2} " +
                $"scaling={JsonNumber("ResolutionScaling")}");
        check("SETTINGS-REF-2 fresh process sees the saved settings file",
            () => LibraryCount() == 1,
            () => "files=" + string.Join(",", ShellSettingsLibrary.List(_options.StateDir)));

        Click("browser-menu");
        Click("main-settings");
        WaitFrames(2, "Trainz Settings dialog");
        check("SETTINGS-REF-2 fresh process keeps the launcher General page exact",
            () => _shellSettingsOpen &&
                TextHas("Planet Auran login details") &&
                TextHas("No Planet Auran login details set.") &&
                TextHas("To create an account please visit the Auran website by tapping here.") &&
                SettingsTextDrawn.All(drawn => !EngineAddress(drawn)),
            () => "open=" + _shellSettingsOpen);
        check("SETTINGS-REF-2 fresh process restores the sound state on the Sound page",
            () => Math.Abs(_shellSettings.SoundVolume - .5f) < .01f,
            () => $"volume={_shellSettings.SoundVolume:F2}");
        Capture("settings-restore-launcher");
        Click("settings-tab-2");
        WaitFrames(1, "restored sound page");
        check("SETTINGS-REF-2 fresh Sound page keeps the frame labels",
            () => TextHas("Sound Volume:") && TextHas("max") &&
                TextHas("Enable 3D sound effects:"),
            () => string.Join(" | ", SettingsTextDrawn));
        Click("settings-tab-3");
        WaitFrames(1, "restored video page");
        check("SETTINGS-REF-2 fresh Video page keeps the frame labels and note",
            () => TextHas("Resolution Scaling:") && TextHas("Faster") &&
                TextHas("Please note that changing the resolution scaling will " +
                    "require a restart before taking effect.") &&
                JsonNumber("ResolutionScaling") is { } scaling &&
                Math.Abs(scaling - .5) < .01,
            () => string.Join(" | ", SettingsTextDrawn));
        Capture("settings-restore-video");
        Click("settings-cancel");
        WaitFrames(1, "launcher closed");

        Click("browser-menu");
        Click("main-driver-settings");
        WaitFrames(2, "driver settings page");
        check("SETTINGS-REF-2 fresh process reopens the persisted unit selection",
            () => _driverSettingsOpen && DriverTextHas("SETTINGS") &&
                ControlSelected("driver-set-units-imperial") &&
                !ControlSelected("driver-set-units-metric"),
            () => $"open={_driverSettingsOpen}");
        check("SETTINGS-REF-2 fresh process restores the de-rail selection",
            () => ControlSelected("driver-set-derail-realistic"),
            () => $"derailSelected={ControlSelected("driver-set-derail-realistic")}");
        check("SETTINGS-REF-2 fresh driver page lists the persisted settings file",
            () => Find("driver-profile-0")?.Text == "Settings 1",
            () => "row=" + (Find("driver-profile-0")?.Text ?? "(none)"));
        check("SETTINGS-REF-2 fresh driver page has no engine addresses",
            () => DriverSettingsTextDrawn.All(drawn => !EngineAddress(drawn)) &&
                !DriverTextContains("no derail-warning producer"),
            () => "addresses=" + string.Join(",",
                DriverSettingsTextDrawn.Where(EngineAddress)));
        Capture("settings-restore-driver");
        Click("driver-profile-0");
        Click("driver-settings-load");
        WaitFrames(1, "settings loaded");
        check("SETTINGS-REF-2 Load in a fresh process reapplies the file",
            () => DriverTextHas("Loaded 'Settings 1'.") &&
                _shellSettings.EffectiveUnitMode == ShellSettings.UnitsImperial &&
                _shellSettings.DerailMode == ShellSettings.DerailRealistic,
            () => $"unit={_shellSettings.EffectiveUnitMode} derail={_shellSettings.DerailMode}");
        Capture("settings-restore-loaded");
        Click("driver-settings-delete");
        Click("driver-settings-delete-confirm");
        WaitFrames(2, "settings deleted");
        check("SETTINGS-REF-2 the restore-process delete leaves no settings file",
            () => LibraryCount() == 0,
            () => "files=" + LibraryCount());
        Click("driver-settings-close");
        WaitFrames(1, "driver settings closed");
        var final = ShellSettings.Load(_options.StateDir);
        check("SETTINGS-REF-2 preferences remain after the restore-process cleanup",
            () => final.EffectiveUnitMode == ShellSettings.UnitsImperial &&
                final.DerailMode == ShellSettings.DerailRealistic,
            () => $"unit={final.EffectiveUnitMode} derail={final.DerailMode}");
        Capture("settings-restore-clean");
    }
}
