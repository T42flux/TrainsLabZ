namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using TrainzLab.Assets;

    public sealed partial class GslHost
    {
        /// <summary>Source-only dispatcher entry for the real detached candidate.
        /// Root must bind all existing host owners and the real presentation
        /// owner, supply every converted section and one application/native
        /// participant. This prepares all of them before a single commit.</summary>
        internal LegacyVmV2Transaction83.Prepared83 PrepareLegacyWholeCandidate83(
            IReadOnlyDictionary<string,LegacyVmV2Transaction83.Section83> completeHostSections,
            LegacyVmV2Transaction83.Binding83 actualApplicationNative,
            LegacyVmV2Transaction83.Section83 originalApplicationNativeState,
            double originalClock,Action<string> bindDetachedCheckpointContext,Action verifyActualCandidateAndGlobalStore)
        {
            if(_frameInFlight||PendingJunctionCommands!=0||PendingDriverCommandAssetRequests!=0||_controls.Length!=0||_soundQueue.Count!=0)
                throw new InvalidOperationException("Drain/ack the real old host before transactional legacy replacement; pending input cannot be discarded.");
            if(actualApplicationNative.Name!="application-native")throw new InvalidDataException("The actual application/native owner is required.");
            verifyActualCandidateAndGlobalStore();
            using var extraScope=PrepareLegacyAdditionalScope83(completeHostSections,originalClock);
            EnsureInProcessCheckpointOwners83();
            BindLegacyAchievementUpgradeCheckpoint83();
            var checkpoint=inProcessCheckpoint83??throw new InvalidOperationException("Actual host owners are not configured.");
            // Extra legacy source/upgrade participants must be bound before this
            // call. CreateLegacyDocument rejects every missing/extra section.
            string converted=checkpoint.CreateLegacyDocument83(completeHostSections,originalClock);
            bindDetachedCheckpointContext(converted); // detached doc only; never writes the original file
            var bindings=checkpoint.ExportLegacyTransactionBindings83().ToList();bindings.Insert(0,actualApplicationNative);
            var sections=new Dictionary<string,LegacyVmV2Transaction83.Section83>(completeHostSections,StringComparer.Ordinal)
            { [actualApplicationNative.Name]=originalApplicationNativeState };
            return LegacyVmV2Transaction83.Prepare(bindings.Select(b=>b.Name).ToArray(),sections,bindings,verifyActualCandidateAndGlobalStore);
        }
        /// <summary>Validate the actual native source import without stepping it.
        /// The candidate comes from the ordinary candidate/NativeNormalSession
        /// path; no recipe is authorized to supply a fabricated native receipt.</summary>
        internal LegacyVmV2HostProjection83.NativeBoundary83 ProveLegacyNativeBoundary83(
            LegacyVmV2Migration83.Prepared83 source,LegacyVmV2HostProjection83.Projection83 projection,
            TrainSim actualCandidate,SceneAssets actualAssets,SnapshotNativeContinuation actualNative)
        {
            NativeContinuation.ValidateForRestore(actualNative,actualCandidate,actualAssets,allowActiveClones:true);
            _=LegacyGraphIdentityAdmission87.Validate(source.OriginalSnapshotJson,actualCandidate,actualAssets,actualNative,LegacyGraphIdentityDelta87.Stage.SourceOwnersAttached);
            if(actualCandidate.SourceMapTargetRegistryVersion83!=1||actualNative.PhysicalContacts?.Registry?.Version!=1)
                throw new InvalidDataException("Actual legacy native population differs.");
            var router=actualNative.World.SourceScriptRouter??throw new InvalidDataException("Prepare the actual source-router import owner before the host transaction.");
            if(!Signals.Select(s=>s.Index).Order().SequenceEqual(projection.Signals.Select(s=>s.Slot.Index).Order()))
                throw new InvalidDataException("Actual source signal scope differs.");
            foreach(var signal in projection.Signals)
            {
                var actual=Signals.Single(s=>s.Index==signal.Slot.Index);
                if(actual.Kuid!=signal.Slot.Kuid||!actual.RecordIds.SequenceEqual(signal.Slot.Records,StringComparer.Ordinal))
                    throw new InvalidDataException("Actual source signal asset/alias identity differs.");
            }
            if(compiledSignalRuntime83?.Mode!=CompiledSignalMode83.Own)throw new InvalidDataException("Actual source signal owner is not installed.");
            var registry=InProcessRegistry83??throw new InvalidOperationException("Actual immutable source registry is absent.");
            string registrySha=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
                JsonSerializer.Serialize(registry.SourceHashes.OrderBy(p=>p.Key,StringComparer.Ordinal))))).ToLowerInvariant();
            var result=new LegacyVmV2HostProjection83.NativeBoundary83(projection.NativeSha256,1,source.Timeline.Clock,
                projection.OldPostedPrefix,router.Sequence,router.Acknowledged,ReadLegacySignalCandidateSignature83(actualCandidate),Signals.Count,registrySha);
            LegacyVmV2HostProjection83.ValidateBoundary(projection,source,result);return result;
        }
        private static string ReadLegacySignalCandidateSignature83(TrainSim sim)
        {
            // Same dependency-cache projection as CompiledSignalRuntime83's
            // PrimeDirty, without setting dirty bits or advancing any frame.
            var signature=new System.Text.StringBuilder();
            for(int t=0;t<sim.Trains.Count;t++)
            {
                var train=sim.Trains[t];if(train.Consumed)continue;signature.Append(t).Append(':');
                foreach(var vehicle in train.Vehicles)
                {
                    int edge=vehicle.Pose.Edge;float fraction=0;
                    if(edge>=0&&edge<sim.Network.EdgeCount)
                    {float length=sim.Network.Edge(edge).Length;if(length>1e-3f)fraction=Math.Clamp(vehicle.Pose.S,0f,length)/length;}
                    signature.Append('(').Append(edge).Append(',').Append(Math.Round(fraction,3).ToString("R",System.Globalization.CultureInfo.InvariantCulture))
                        .Append(',').Append(BitConverter.SingleToUInt32Bits(NativeSignalApproachPolicy83.VehicleVelocity(vehicle.SourceGeometry?.Motion.HasPhysics==false?null:sim.MotionSample(vehicle)))).Append(')');
                }
                signature.Append(';');
            }
            return signature.ToString();
        }
    }
}
