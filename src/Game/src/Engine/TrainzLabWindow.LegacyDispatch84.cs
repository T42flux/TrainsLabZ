namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using TrainzLab.Assets;
    using S=LegacyVmV2Transaction83.Section83;

    public sealed partial class TrainzLabWindow
    {
        private void BindLegacyR4Candidate84(GslHost actualDetachedHost,LegacyVmV2SeedRecipe83.State83 exactArchive,
            LegacyVmV2Migration83.Prepared83 source,LegacyVmV2HostProjection83.Projection83 projection,
            NormalSessionCandidateService.Result actualState,SessionSnapshotDoc actualDoc,SceneAssets actualAssets,
            IReadOnlyDictionary<string,S> recovered,IReadOnlyDictionary<string,S> authoritativeOther,
            LegacyVmV2Transaction83.Binding83 actualApplicationNative,S originalApplicationNativeState,
            Action<string> bindDetachedCheckpointContext,Action verifyActualCandidateAndGlobalStore,SourceMiscToolsUiContext83 authoritativeWindowSettings)
        {
            if(!ReferenceEquals(actualDetachedHost.NativeServiceWorld,actualState.Candidate))
                throw new InvalidDataException("Legacy dispatcher must bind the actual detached host/candidate pair, not the still-live world.");
            if(exactArchive.OriginalSnapshotJson!=source.OriginalSnapshotJson)
                throw new InvalidDataException("Dispatcher archive differs from its actual source projection.");
            var dispatcher=new LegacyR4Dispatch84(()=>PrepareLegacyR4Candidate84(actualDetachedHost,source,projection,actualState,actualDoc,actualAssets,
                recovered,authoritativeOther,actualApplicationNative,originalApplicationNativeState,
                bindDetachedCheckpointContext,verifyActualCandidateAndGlobalStore,authoritativeWindowSettings),
                error=>DebugLog.Add(DebugSeverity.Warning,"session-load",error));
            actualDetachedHost.BindLegacyCheckpointMigration83(exactArchive,(string vm,double clock,out string error)=>dispatcher.TryCommit(out error));
        }
    }
}
