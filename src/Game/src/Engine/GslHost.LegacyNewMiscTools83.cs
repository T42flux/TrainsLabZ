namespace TrainzLab.Engine
{
    using System.IO;
    using System.Text.Json;
    public sealed partial class GslHost
    {
        internal JsonElement PrepareLegacyNewMiscTools83(string original,LegacyNewMiscTools83.Ui83 actualCandidateUi)
        {
            // Load immutable source strings/icons/capabilities only; no Capture,
            // menu open, source activation or live camera query supplies data.
            EnsureInProcessMiscTools83();
            string path=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..","backend","script-assets-v1.json"));
            var state=LegacyNewMiscTools83.Prepare(original,File.ReadAllBytes(path),actualCandidateUi);
            if(state.GetProperty("sourceSha256").GetString()!=directMiscSourceSha83)throw new InvalidDataException("Actual MiscTools metadata binding differs.");
            return state;
        }
    }
}
