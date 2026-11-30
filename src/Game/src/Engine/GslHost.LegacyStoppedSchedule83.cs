namespace TrainzLab.Engine
{
    using System.IO;
    using System.Text.Json;

    public sealed partial class GslHost
    {
        internal JsonElement PrepareLegacyStoppedTrainSchedules83(string exactOriginalSnapshotJson)
        {
            string source=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..","backend","direct-schedule-source83.json"));
            return LegacyStoppedScheduleAdapter83.Prepare(exactOriginalSnapshotJson,File.ReadAllBytes(source)).State;
        }
    }
}
