namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    public static class LegacyProspectiveMiscUi84
    {
        public sealed record Car(string Key,uint Identity,uint Manager,bool HasBell);
        public static LegacyNewMiscTools83.Ui83 Prepare(string? selectedKey,string cameraMode,int actualCameraWord,
            IReadOnlyList<Car> actualCandidateCars,IReadOnlyDictionary<string,bool> prospectiveBells,
            SourceMiscToolsUiContext83 authoritativeSettings)
        {
            if(actualCandidateCars is null||prospectiveBells is null||authoritativeSettings is null||
                actualCandidateCars.Any(c=>string.IsNullOrWhiteSpace(c.Key)||c.Identity==0||c.Manager==0)||
                actualCandidateCars.Select(c=>c.Key).Distinct(StringComparer.Ordinal).Count()!=actualCandidateCars.Count||
                actualCandidateCars.Select(c=>c.Identity).Distinct().Count()!=actualCandidateCars.Count)
                throw new InvalidDataException("Actual prospective MiscTools roster/settings are incomplete.");
            var selected=selectedKey is null?null:actualCandidateCars.SingleOrDefault(c=>c.Key==selectedKey)
                ??throw new InvalidDataException("Selected MiscTools car is outside the actual detached native candidate.");
            bool interior=cameraMode is "Internal View" or "Cab interior view";
            if(cameraMode is not("Chase view" or "Lineside view" or "Free roaming view" or "Map view" or "Internal View" or "Cab interior view"))
                throw new InvalidDataException("Unknown prospective camera mode.");
            bool hasBell=selected is not null&&actualCandidateCars.Any(c=>c.Manager==selected.Manager&&c.HasBell);
            bool bellOn=selected is not null&&prospectiveBells.GetValueOrDefault("native-train:"+selected.Manager.ToString(System.Globalization.CultureInfo.InvariantCulture));
            // Ordinary load commits ExitDecoupleMode before adopting the new sim.
            // Device3/touch, waybills=false and pantographs0 are the existing
            // desktop BindDirectMiscCameraWindow83 contract, not old history.
            return new(new(selectedKey,actualCameraWord,interior,3,true),authoritativeSettings with{DecoupleMode=false},false,hasBell,bellOn,0);
        }
    }
}
