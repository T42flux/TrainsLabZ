namespace TrainzLab.Engine
{
    using System.IO;
    using System.Text.Json;
    public sealed partial class GslHost
    {
        internal JsonElement PrepareLegacyDetailsPages83(string exactOriginalSnapshotJson)
        {
            string backend=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..","backend"));
            return LegacyDetailsPageAdapter83.Prepare(exactOriginalSnapshotJson,File.ReadAllBytes(Path.Combine(backend,"vehicle-details-source78.json")),File.ReadAllBytes(Path.Combine(backend,"vehicle-details-products78.json")));
        }
    }
}
