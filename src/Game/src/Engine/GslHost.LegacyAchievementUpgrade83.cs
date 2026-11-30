namespace TrainzLab.Engine
{
    using System;
    using System.IO;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;

    public sealed partial class GslHost
    {
        private LegacyAchievementUpgrade83? legacyAchievementUpgrade83;
        private LegacyAchievementUpgrade83.State83? legacyAchievementPreparing83;
        private LegacyVmV2SeedRecipe83.State83? legacyInitializedPreparing83;
        public LegacyAchievementUpgrade83.State83? LegacyAchievementUpgradeState83=>legacyAchievementUpgrade83?.State;
        private sealed class LegacyUpgradeScope83(Action end):IDisposable {public void Dispose()=>end();}
        private IDisposable PrepareLegacyAchievementUpgradeScope83(string checkpoint,double clock)
        {
            var doc=InProcessCheckpoint83.ReadVerifiedDocument(checkpoint);
            return PrepareLegacyAdditionalScope83(doc.Sections.ToDictionary(p=>p.Key,p=>new LegacyVmV2Transaction83.Section83(p.Value.Schema,p.Value.State,"verified incoming checkpoint"),StringComparer.Ordinal),clock);
        }
        private IDisposable PrepareLegacyAdditionalScope83(IReadOnlyDictionary<string,LegacyVmV2Transaction83.Section83> sections,double clock)
        {
            var before=legacyAchievementPreparing83;
            var beforeInitialized=legacyInitializedPreparing83;
            LegacyVmV2SeedRecipe83.State83? initialized=null;
            if(sections.TryGetValue("legacy-initialized-source",out var original))
            {
                if(original.Schema!="legacy-initialized-source83/1")throw new InvalidDataException("Unknown legacy initialized-source schema.");
                initialized=original.State.Deserialize<LegacyVmV2SeedRecipe83.State83>(CompiledCheckpointValues83.Json)??throw new InvalidDataException("Missing original legacy initialized-source recipe.");
                LegacyVmV2SeedRecipe83.Validate(initialized);
            }
            LegacyAchievementUpgrade83.State83? achievement=null;
            if(sections.TryGetValue("legacy-achievement-upgrade",out var section))
            {
                if(section.Schema!="legacy-achievement-upgrade83/1")throw new InvalidDataException("Unknown legacy achievement upgrade schema.");
                var state=section.State.Deserialize<LegacyAchievementUpgrade83.State83>(CompiledCheckpointValues83.Json)??throw new InvalidDataException("Missing explicit legacy achievement upgrade contract.");
                _=new LegacyAchievementUpgrade83(state);
                if(state.BornAtClock>clock||state.LastInputClock>clock||achievementStorePath83 is null||
                    Path.GetFullPath(achievementStorePath83)!=state.ExternalStorePath)
                    throw new InvalidDataException("Legacy new-participant clock or authoritative progress-store path differs.");
                achievement=state;
            }
            if((initialized is null)!=(achievement is null))throw new InvalidDataException("Legacy initialized-source and explicit NEW achievement epoch must travel together.");
            if(initialized is not null&&achievement is not null)
            {
                using var originalSnapshot=JsonDocument.Parse(initialized.OriginalSnapshotJson);
                string nativeSha=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(originalSnapshot.RootElement.GetProperty("native").GetRawText()))).ToLowerInvariant();
                if(achievement.OriginalSnapshotSha256!=LegacyVmV2HostProjection83.SupportedSnapshotSha256||achievement.OriginalNativeSha256!=nativeSha||achievement.BornAtClock!=originalSnapshot.RootElement.GetProperty("simClock").GetDouble())
                    throw new InvalidDataException("NEW participant epoch is not anchored to this original historical boundary.");
                if(!sections.TryGetValue("achievements",out var sourceAchievement))throw new InvalidDataException("Missing actual source achievement participant.");
                var state=sourceAchievement.State;
                // Both persisted clocks are source f32 fields (the actual typed
                // achievement DTO/runtime use float). Decode that same domain;
                // JSON's shortest f32 decimal is not its promoted f64 value.
                // The original f64 acceptance/birth clock remains unchanged.
                float sourceBirthClock89=(float)achievement.BornAtClock;
                float pollClock89=state.GetProperty("pollClock").GetSingle();
                float drivingClock89=state.GetProperty("runtime").GetProperty("drivingClock").GetSingle();
                if(!float.IsFinite(sourceBirthClock89)||!float.IsFinite(pollClock89)||!float.IsFinite(drivingClock89)||
                    pollClock89<sourceBirthClock89||drivingClock89<sourceBirthClock89||
                    !achievement.DccObserved&&state.GetProperty("dccActivity").GetDouble()!=0||!achievement.CabObserved&&state.GetProperty("cabActivity").GetDouble()!=0||
                    state.GetProperty("postedObserved").GetUInt64()<achievement.NativeObservedPrefix)
                    throw new InvalidDataException("NEW observation baseline would replay or invent pre-upgrade activity.");
            }
            legacyAchievementPreparing83=achievement;legacyInitializedPreparing83=initialized;
            return new LegacyUpgradeScope83(()=>{legacyAchievementPreparing83=before;legacyInitializedPreparing83=beforeInitialized;});
        }
        private void BindLegacyAchievementUpgradeCheckpoint83()
        {
            if(legacyInitializedPreparing83 is not null||legacyInitializedOwners83 is not null)
                BindCheckpointOwner83<LegacyVmV2SeedRecipe83.State83,LegacyVmV2HostProjection83.InitializedStore83?>(
                    "legacy-initialized-source","legacy-initialized-source83/1",
                    ()=>LegacyVmV2SeedRecipe83.Capture(legacyInitializedOwners83??throw new InvalidOperationException("No adopted initialized-source owner.")),
                    saved=>LegacyVmV2SeedRecipe83.Rehydrate(saved,compiledSessions83?.Catalog??throw new InvalidOperationException("Actual source catalogue is absent.")),
                    ()=>legacyInitializedOwners83,saved=>legacyInitializedOwners83=saved,
                    retired=>retired?.Source.Dispose());
            if(legacyAchievementPreparing83 is null&&legacyAchievementUpgrade83 is null)return;
            BindCheckpointOwner83<LegacyAchievementUpgrade83.State83,LegacyAchievementUpgrade83?>(
                "legacy-achievement-upgrade","legacy-achievement-upgrade83/1",
                ()=>legacyAchievementUpgrade83?.State??throw new InvalidOperationException("No adopted legacy upgrade owner."),
                saved=>new LegacyAchievementUpgrade83(saved),()=>legacyAchievementUpgrade83,saved=>legacyAchievementUpgrade83=saved);
        }
        private void RegisterLegacyNewAchievementVariables83(DirectAchievementRuntime83 candidate)
        {
            // The actual source RegisterVariable refuses to replace an existing
            // committed value. Only newly introduced absent variables get the
            // source constructor's explicit initial value in the deferred store.
            var token=candidate.IssueSourceToken83(this,"-16:10240",DirectAchievementRuntime83.DriverSha83);
            foreach(string name in new[]{"driving-experience-dcc","driving-experience-cab","driving-experience-steam","switching-moves"})
                candidate.RegisterNewParticipantVariable83(token,this,name,0);
        }
    }
}
