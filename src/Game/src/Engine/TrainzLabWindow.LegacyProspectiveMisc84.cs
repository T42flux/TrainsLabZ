namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    public sealed partial class TrainzLabWindow
    {
        private LegacyNewMiscTools83.Ui83 PrepareLegacyProspectiveMiscUi84(
            NormalSessionCandidateService.Result actualState,SessionSnapshotDoc actualDoc,
            IReadOnlyDictionary<string,bool> actualPreparedTriggerBells,SourceMiscToolsUiContext83 authoritativeWindowSettings)
        {
            var candidate=actualState.Candidate;
            var world=candidate.NativeWorld??throw new InvalidDataException("Compose the actual detached native candidate before MiscTools preparation.");
            var cars=world.Managers.SelectMany(m=>m.Members).Distinct().ToArray();
            string? selected=null;
            if(CameraSaveAdmission137.UnderlyingMode(actualDoc.Ui) is "Internal View" or "Cab interior view"&&actualDoc.Ui.InteriorLook is{}look)
                selected=look.Vehicle;
            else if(candidate.Trains.Count>0)
            {
                int index=actualState.Camera.ConsistIndex;
                if(index<0||index>=candidate.Trains.Count)throw new InvalidDataException("Prospective selection has no validated candidate train.");
                selected=candidate.Trains[index].Vehicles.FirstOrDefault()?.SourceKey;
            }
            var rows=cars.Select(c=>new LegacyProspectiveMiscUi84.Car(c.SourceKey,c.NativeIdentity,candidate.NativeManagerIdentityOf(c),
                _audio?.HornSpecFor(_audio.ResolveHornForTraincar(c.Spec.Traincar)) is not null)).ToArray();
            // No _sim/_activeSelectedVehicleKey/host Capture is consulted.
            // CameraModeOf intentionally retains the authoritative camera-service
            // word for Map view, as the ordinary Window binding does.
            return LegacyProspectiveMiscUi84.Prepare(selected,actualState.Camera.Mode,CameraModeOf(CameraSaveAdmission137.UnderlyingMode(actualDoc.Ui)),
                rows,actualPreparedTriggerBells,authoritativeWindowSettings);
        }
    }
}
