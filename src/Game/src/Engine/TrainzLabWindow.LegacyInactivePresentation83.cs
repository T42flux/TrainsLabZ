namespace TrainzLab.Engine
{
    using System.IO;
    using System.Text.Json;
    public sealed partial class TrainzLabWindow
    {
        private JsonElement PrepareLegacyInactivePresentation83(string exactOriginalSnapshotJson,SessionSnapshotDoc actualDetachedCandidate)
        {
            var native=actualDetachedCandidate.Native??throw new InvalidDataException("Actual detached native application state required.");
            if(native.PhysicalContacts?.Registry?.Version!=1)throw new InvalidDataException("The actual original presentation recipe retains population1.");
            var router=native.World.SourceScriptRouter??throw new InvalidDataException("Actual admitted/restored native router is required for the NEW presentation clock.");
            return LegacyInactivePresentation83.Prepare(exactOriginalSnapshotJson,router).State;
        }
    }
}
