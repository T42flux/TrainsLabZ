#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    public sealed partial class SurveyorS1Source
    {
        internal void ApplyTrackPriority98(IReadOnlyList<uint> ids, uint value)
        {
            Ready();
            var records = new List<SurveyorNativeRecord>(ids.Count);
            foreach (uint id in ids)
            {
                if (!TryTrackside97(id, out var row, out var layout) ||
                    !TrackPriorityMarkerState98.IsPriorityMarker(row.Asset) ||
                    SurveyorTrackside97.Coordinate(_bytes, layout).Handle < 0)
                    throw new InvalidOperationException("The Priority Marker has no live rail.");
                records.Add(row);
            }
            byte[] next = _bytes;
            // Inserting the original property changes record length. Earlier
            // byte offsets remain valid when replacements run back to front.
            foreach (var row in records.OrderByDescending(row => row.Offset))
            {
                byte[] record = SurveyorTrackside97.RecordBytes(_bytes, row);
                next = NativeBytes.Replace(next, row.Offset, record.Length, TrackPriorityMarkerState98.Set(record, value));
            }
            Apply(next, ids.ToArray(), TrackPriorityMarkerState98.Title);
        }
    }
}
#endif
