#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Linq;
namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>build97-fix5 (Surveyor UI vs the original screenshots, Objects-and-Splines / Track-and-Junctions /
/// Trains-and-Search): the original asset lists are in name order and always have an entry selected - the first one
/// until the player picks another - so the field above the list shows its name in yellow and the preview box shows
/// its 3D model. The port opened with nothing selected ("Filter..." and "no preview available"). The Trains panel
/// opens on "Add train" (title "Trains - Add train"). Selecting here changes no tool and writes no preference.</summary>
public sealed partial class SurveyorEditorDesktop
{
    private bool Preselect97f5(string com, string key)
    {
        switch (com)
        {
            case "OBJS" when SplineMode96:
            case "TRKS" when TrackMode96 == 0:
                foreach (var k in _editor.TrackPalette18)
                    if (k.ToString() == key) { SelectSplinePalette98(k, remember:false); return true; }
                return false;
            case "OBJS":
                foreach (var a in _editor.Palette)
                    if (a.Key.ToString() == key) { Asset = a.Key; return true; }
                return false;
            case "XLST" when !_trainConsistMode93:
                foreach (var s in _editor.NativeStockPalette93)
                    if (s.Key.ToString() == key) { _trainStock93 = s.Key; return true; }
                return false;
            default:
                return false;
        }
    }

    /// <summary>An entry whose only name is its raw KUID ("-1:100966:127") sorts after the named ones.</summary>
    private static bool RawKuidName97f5(string name)
    {
        var parts = name.Split(':');
        return parts.Length is 2 or 3 && parts.All(p => p.Length > 0 && int.TryParse(p, out _));
    }

    /// <summary>The original Trains panel opens with "Add train" active (the first vehicle selected).</summary>
    private void ArmTrainAdd97f5()
    {
        if (!_trainConsistMode93) RestoreTrainPalette98();
        if (_trainConsistMode93 && !HasConsistTemplate98)
        {
            if (_editor.InstalledConsists98.FirstOrDefault() is { } installed) SelectInstalledConsist98(installed.Kuid);
            else if (_editor.NativeTrainTemplates93.FirstOrDefault(t => !Extras96.Names.ContainsKey("tpl-hidden:" + t.Key)) is { } template)
                SelectRetainedConsist98(template.Key);
            else return;
        }
        else if (!_trainConsistMode93 && !_trainStock93.HasValue)
        {
            var palette = _editor.NativeStockTypes97f10(); // build97-fix10: vehicle types by asset name
            if (palette.Count == 0) return;
            _trainStock93 = palette[0].Stock.Key;
        }
        _trainMove93 = false; _trainPlaceStock93 = !_trainConsistMode93; _trainPlacementArmed93 = true;
    }
}
#endif
