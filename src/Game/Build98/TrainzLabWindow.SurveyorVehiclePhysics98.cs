#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void AddVehiclePhysicsRows98(SurveyorVehiclePhysics98 physics, Dictionary<string, string> labels,
        SvDialog96 page, List<RuleText98[]> rows, Action describe, Action markDirty)
    {
        const string filled = "profile-rules/physics-triangle-filled.png";
        const string empty = "profile-rules/physics-triangle-empty.png";
        EnsureSurveyorRuleImage98(filled);
        EnsureSurveyorRuleImage98(empty);
        EnsureSurveyorRuleImage98("profile-rules/checkbox-off.png");
        EnsureSurveyorRuleImage98("profile-rules/checkbox-on.png");
        var fields = VehiclePhysicsRule98.Fields;
        AddSection("coupler-parameters-label", 0, 2);
        const string hud = "couplerHUD/boolValue";
        string checkbox = labels["coupler-breakage-hud-html-checkbox"];
        page.Commands[hud] = () => { physics.ShowHud = !physics.ShowHud; markDirty(); describe(); };
        rows.Add([new(checkbox, new(hud, checkbox, 0), Checked: physics.ShowHud, SourceCheckbox: true)]);
        AddSection("wheelslip-parameters-label", 2, 3);
        AddSection("sway-parameters-label", 5, 1);
        if (fields.Any(field => physics.Value(field) != field.Default))
        {
            string[] warning = labels["notdefault-param-html-sufix"].Split("()", 2, StringSplitOptions.None);
            rows.Add([new(warning[0] + "("), new("", Picture: filled, PictureWidth: 11, PictureHeight: 13),
                new(")" + warning[1])]);
        }

        void AddSection(string heading, int first, int count)
        {
            rows.Add([new("", Divider: true)]);
            rows.Add([new(labels[heading])]);
            for (int i = first; i < first + count; i++)
            {
                var field = fields[i];
                float value = physics.Value(field);
                string key = field.Key + "value";
                string reset = field.Key + "reset-default";
                string title = labels[field.Key + "name"];
                page.Commands[key] = () => EditValue(field, title, value);
                bool isDefault = value == field.Default;
                if (!isDefault) page.Commands[reset] = () => Set(field, field.Default);
                rows.Add([new(labels[field.Key + "html-pre"]),
                    new(Format(value), new(key, labels[field.Key + "description"], 0)),
                    new(labels[field.Key + "html-post"]),
                    new("", isDefault ? null : new(reset, title, 0), Picture: isDefault ? filled : empty,
                        PictureWidth: 11, PictureHeight: 13)]);
            }
        }

        void Set(VehiclePhysicsRule98.Field field, float value)
        {
            physics.Edits[field] = value;
            markDirty();
            describe();
        }

        void EditValue(VehiclePhysicsRule98.Field field, string title, float current)
        {
            var entry = NewSurveyorDialog96("PropEditValue", title);
            entry.RuleBehind98 = page;
            SetText96(entry, "NAME", title);
            SetText96(entry, "EDIT", Format(current));
            entry.Cancel = describe;
            bool TryRead(out float value) => float.TryParse(Text96(entry, "EDIT"), NumberStyles.Float,
                CultureInfo.InvariantCulture, out value) && float.IsFinite(value);
            float Clamp(float value) => Math.Clamp(value, field.Minimum, field.Maximum);
            void Step(float step) => SetText96(entry, "EDIT", Format(Clamp((TryRead(out float value) ? value : current) + step)));
            entry.Commands["DECV"] = () => Step(-field.Step);
            entry.Commands["INCV"] = () => Step(field.Step);
            entry.Ok = () =>
            {
                if (TryRead(out float value)) Set(field, Clamp(value));
                else describe();
            };
            ShowSurveyorDialog96(entry);
        }

        static string Format(float value) => value.ToString("R", CultureInfo.InvariantCulture);
    }
}
#endif
