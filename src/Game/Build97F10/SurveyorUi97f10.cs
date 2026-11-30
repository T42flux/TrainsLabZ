#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    /// <summary>build97-fix10 Surveyor UI vs the original screenshots (Surveyor-reference/*):
    ///  - asset lists show names with spaces ("Track 1t No gravel", "Animal Horse"; the port showed "Track_1t_No_gravel");
    ///  - Trains - Add train lists every installed vehicle TYPE once, by its asset name ("ATSF Baggage Car", "ATSF Chair Car",
    ///    ... Trains-and-Search 20-09-48), on every route; the port listed session instances ("BR Class 37 blue 2") and only
    ///    the open route's on built-in routes;
    ///  - the panel title reads "Objects - Add spline" in spline mode (Objects-and-Splines 20-16-11), "Tools" with no tool.</summary>
    public sealed partial class SurveyorEditorSession
    {
        private (int Count, IReadOnlyList<(NativeTrainStock93 Stock, string Name)> Types)? _stockTypes97f10;
        /// <summary>One entry per installed vehicle asset (the first native record of it), named by its asset.</summary>
        public IReadOnlyList<(NativeTrainStock93 Stock, string Name)> NativeStockTypes97f10()
        {
            var palette = NativeStockPalette93;
            if (_stockTypes97f10 is { } cached && cached.Count == palette.Count) return cached.Types;
            var seen = new HashSet<string>(StringComparer.Ordinal); var list = new List<(NativeTrainStock93, string)>();
            foreach (var s in palette)
            {
                string key = $"{s.Vehicle.Resource.User}:{s.Vehicle.Resource.Content}";
                if (!seen.Add(key)) continue;
                string name = _trainModels93 is not null && _trainModels93.TryGetValue(key, out var model) && model.Name.Trim().Length > 0 ? model.Name.Trim() : s.Vehicle.Name;
                list.Add((s, SurveyorEditorDesktop.DisplayName97f10(name)));
            }
            var types = list.OrderBy(t => t.Item2, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.Item1.Key.ToString(), StringComparer.Ordinal).ToArray();
            _stockTypes97f10 = (palette.Count, types);
            return types;
        }
    }

    public sealed partial class SurveyorEditorDesktop
    {
        /// <summary>Asset names as the original lists show them: underscores as spaces.</summary>
        internal static string DisplayName97f10(string name) => name.Replace('_', ' ').Trim();
        /// <summary>Original track advanced options: the spline group (section 1) in track mode, the marker group (section 2,
        /// trigger radius) in the trackside / track-mark modes - not both at once.</summary>
        private bool TrackSectionHidden97f10(SurveyorOriginalElement93 e)
            => ActiveGroup93?.Com == "M_TK" && (e.Section == 1 && TrackMode96 != 0 || e.Section == 2 && TrackMode96 == 0);
    }
}
#endif
