namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    /// <summary>NEW compiled signal-query consumer at a detached-candidate
    /// admission boundary. It does not invent a native journal, registry, graph,
    /// Permit, world or recipe receipt, and never acknowledges pending events.</summary>
    public static class LegacyQueryReceiptAdapter83
    {
        public static ulong NewConsumerAppliedPrefix(NativeSignalQueryPublications83.Snapshot actualJournal)
        {
            NativeSignalQueryPublications83.Validate(actualJournal);
            return actualJournal.Acknowledged;
        }
        public static NativeInProcessSignalQueryReceipt83.State Prepare(
            string actualMap,string actualTrackSha,string actualBindingsSha,
            IReadOnlyList<NativeInProcessSignalQueryReceipt83.Signal> actualSignalSlots,
            NativeSignalQueryPublications83.Snapshot? actualJournal,
            NativeSignalQueryRegistry83.Snapshot? actualRegistry,
            int actualNativeRegistryPopulation)
        {
            if(actualNativeRegistryPopulation is not(1 or 2 or 3 or 4 or 5))
                throw new InvalidDataException("Unknown actual native registry population at query-consumer admission.");
            if((actualJournal is null)!=(actualRegistry is null))
                throw new InvalidDataException("Actual detached query journal/registry lifetime differs.");
            if(actualRegistry is not null&&(actualRegistry.Schema!="source-signal-query-registry83/1"||actualRegistry.Map!=actualMap||actualRegistry.PopulationVersion!=actualNativeRegistryPopulation||
                actualRegistry.Registry is null||actualRegistry.Registry.Version!=actualNativeRegistryPopulation))
                throw new InvalidDataException("Query registry belongs to another actual map/population owner.");
            if(actualSignalSlots.Any(s=>s is null||s.Records is null)||actualSignalSlots.Select(s=>s.Index).Distinct().Count()!=actualSignalSlots.Count)
                throw new InvalidDataException("Actual signal slot inventory is duplicated or incomplete.");
            // Sequence can be ahead of Acknowledged. Those exact pending
            // publications still need the actual compiled consumer. Starting at
            // Sequence would falsely claim their application and drop a suffix.
            ulong applied=actualJournal is null?0:NewConsumerAppliedPrefix(actualJournal);
            var slots=actualSignalSlots.Select(s=>new NativeInProcessSignalQueryReceipt83.Signal(s.Index,s.Kuid,s.Records.ToArray())).ToArray();
            var receipt=new NativeInProcessSignalQueryReceipt83.State(actualJournal is not null,actualMap,actualTrackSha,actualBindingsSha,
                actualRegistry?.SourceContent,applied,slots);
            NativeInProcessSignalQueryReceipt83.Validate(receipt,actualMap,actualTrackSha,actualBindingsSha,actualSignalSlots,
                actualJournal,actualRegistry?.Map,actualRegistry?.SourceContent);
            return receipt;
        }
        public static NativeInProcessSignalQueryReceipt83.State PrepareActualDetachedDocument(
            SessionSnapshotDoc actualCandidate,string actualMap,string actualTrackSha,string actualBindingsSha,
            IReadOnlyList<NativeInProcessSignalQueryReceipt83.Signal> actualSignalSlots)
        {
            var physical=actualCandidate.Native?.PhysicalContacts?.Registry??
                throw new InvalidDataException("The actual detached native/application candidate is required; no query-world fixture is substituted.");
            if(actualCandidate.Identity.MapId!=actualMap)throw new InvalidDataException("Query source registry map differs from the actual detached document.");
            return Prepare(actualMap,actualTrackSha,actualBindingsSha,actualSignalSlots,
                actualCandidate.SignalQueryTransport83,actualCandidate.SignalQueryRegistry83,physical.Version);
        }
    }
}
