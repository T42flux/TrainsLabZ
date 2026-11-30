namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using TrainzLab.Assets;

    public static class LegacyInactiveRules84
    {
        public static CompiledRuleRuntime83.Checkpoint83 Prepare(string exactOriginalSnapshotJson,
            IReadOnlyDictionary<string,CompiledRuleProgram83> actualInstalledPrograms)
        {
            // Exact old file has no running VM thread/message/sound work. Its
            // nine initialized paused session rules remain in r2's source store
            // and recovered session participant; they are not generic instances.
            var boundary=LegacyInactiveTriggers84.Prepare(exactOriginalSnapshotJson);
            var continuation=new SnapshotContinuationDocument83{ClockSeconds=boundary.Clock,VmClockSeconds=boundary.Clock,
                VmSchema=null,ExecutionOwnership=SnapshotContinuationDocument83.CompiledOwnership};
            foreach(var p in actualInstalledPrograms)
            {
                if(p.Key!=p.Value.ProgramKey||!continuation.LibraryHashes.TryAdd(p.Key,p.Value.ProgramSha256))
                    throw new InvalidDataException("Actual installed generic rule program identity differs.");
            }
            var counters=new SortedDictionary<string,long>(StringComparer.Ordinal);
            foreach(string name in "Steps WaitsRegistered Wakes ConditionPolls EventsObserved PostsIssued Faults InstructionBudgetExceeded Refusals Captures Restores".Split(' '))counters.Add(name,0);
            // NEW generic compiled-runtime storage/counters, not historical
            // zeros, session rule constructors or replayed Init/activation.
            return new(continuation,Array.Empty<CompiledRuleInstance83>(),Array.Empty<CompiledRuleWake83>(),
                Array.Empty<CompiledRuleEvent83>(),0,0,0,counters);
        }
    }
}
