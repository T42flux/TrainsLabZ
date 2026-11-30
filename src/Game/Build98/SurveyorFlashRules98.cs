#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed record SurveyorFlashChoice98(int Panel, int Icon, int Value);
internal sealed record SurveyorFlashSettings98(int Mode, SurveyorFlashChoice98 Timed, SurveyorFlashChoice98 Toggle);

public sealed partial class SurveyorAuthoring93
{
    internal void SetFlashRule98(string sourceKey, bool icons, SurveyorFlashSettings98 settings)
    {
        var (rule, index) = HudOptionRule98(sourceKey, icons ? "-18:1213:0" : "-18:1214:0");
        CommitHudOption98(rule, index, WriteFlashRule98(rule.Instance, icons, settings),
            icons ? "Edit Flash HUD Icon" : "Edit Flash HUD Panel");
    }

    internal static SurveyorFlashSettings98 ReadFlashRule98(JsonElement instance, bool icons)
    {
        int mode = Word(instance, "radiobuttongrouphandler.currentselection", 0);
        return new(mode, Read(true), Read(false));

        SurveyorFlashChoice98 Read(bool timed)
        {
            string key = FlashGroup98(timed);
            var handlers = CompiledSessionProperties83.Find(instance, "checklistgrouphandler.subhandlers");
            var row = (handlers is { } group ? CompiledSessionProperties83.Find(group, key) : null) ??
                CompiledSessionProperties83.Find(instance, key) ?? default;
            return new(Word(row, "enumeratedpropertyhandler.itemindex", -1),
                icons ? Word(row, "enumeratedmultipropertyhandler.subitemindex", -1) : -1,
                Word(row, FlashValueKey98(icons, timed), 0));
        }

        static int Word(JsonElement group, string field, int fallback) => checked((int)CompiledSessionProperties83.Number(group, field, fallback));
    }

    internal static string FlashGroup98(bool timed) => timed ? "time/item/" : "onoff/item/";

    private static string FlashValueKey98(bool icons, bool timed) => (icons, timed) switch
    {
        (true, true) => "flashhudicontimehandler.duration",
        (false, true) => "flashhudpanelrule.duration",
        (true, false) => "flashhudiconrule.startstop",
        _ => "flashhudpanelonoffhandler.startstop"
    };

    private static void ValidateFlashRule98(JsonElement original, JsonElement edited, bool icons)
    {
        var after = SurveyorSetHtmlPages98.Parse(edited);
        if (JsonNode.DeepEquals(SurveyorSetHtmlPages98.Parse(original), after)) return;
        var expected = WriteFlashRule98(original, icons, ReadFlashRule98(edited, icons));
        if (!JsonNode.DeepEquals(SurveyorSetHtmlPages98.Parse(expected), after))
            throw new InvalidDataException("HUD flash changed a field outside its original property handlers.");
    }

    private static JsonElement WriteFlashRule98(JsonElement original, bool icons, SurveyorFlashSettings98 edited)
    {
        var before = ReadFlashRule98(original, icons);
        if (edited.Mode is not (0 or 1)) throw new InvalidDataException("Invalid original HUD flash mode.");
        var saved = SurveyorSetHtmlPages98.Parse(original);
        if (edited.Mode != before.Mode)
        {
            saved["radiobuttongrouphandler.currentselection"] = new JsonArray(edited.Mode);
            var checks = saved["checklistgrouphandler.items"]!;
            checks["0"] = edited.Mode == 0 ? "1/time" : "0/time";
            checks["1"] = edited.Mode == 0 ? "0/onOff" : "1/onOff";
        }
        Write(true, before.Timed, edited.Timed);
        Write(false, before.Toggle, edited.Toggle);
        return JsonSerializer.SerializeToElement(saved);

        void Write(bool timed, SurveyorFlashChoice98 old, SurveyorFlashChoice98 next)
        {
            if (old == next) return;
            if (next.Panel < -1 || next.Panel >= (icons ? 4 : 6) || next.Icon < -1 ||
                next.Icon >= (next.Panel is 1 or 2 ? 4 : 7) ||
                (!icons || next.Panel < 0) && next.Icon != -1 ||
                old.Value != next.Value && (timed ? next.Value < 1 : next.Value is < 0 or > 1))
                throw new InvalidDataException("Invalid original HUD flash selection.");
            string key = FlashGroup98(timed);
            var inherited = saved[key]?.AsObject();
            var explicitGroup = saved["checklistgrouphandler.subhandlers"]?[key]?.AsObject();
            if (explicitGroup is not null) WriteGroup(explicitGroup);
            if (inherited is not null) WriteGroup(inherited);
            if (explicitGroup is null && inherited is null) throw new InvalidDataException("HUD flash property handler is absent.");

            void WriteGroup(JsonObject fields)
            {
                fields["enumeratedpropertyhandler.itemindex"] = new JsonArray(next.Panel);
                if (icons) fields["enumeratedmultipropertyhandler.subitemindex"] = new JsonArray(next.Icon);
                fields[FlashValueKey98(icons, timed)] = new JsonArray(next.Value);
            }
        }
    }
}
#endif
