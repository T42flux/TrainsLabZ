namespace TrainzLab.Engine
{
    using System;
    using System.IO;

    /// <summary>Choose only the missing source-graph construction path. This
    /// policy does not construct a world, replace its restored router, allocate
    /// permits, execute a frame or claim completed native admission.</summary>
    public static class LegacyNativeGraphAdmission83
    {
        public static bool ConstructSourceGraph(bool sourceImportWithoutRouter,bool graphOnlyWithSavedRouter,
            bool restored,bool includeProfileObjects,SnapshotNativeContinuation? actualSavedNative)
        {
            if(sourceImportWithoutRouter&&graphOnlyWithSavedRouter)
                throw new InvalidDataException("Ambiguous legacy native source/graph-only admission.");
            if(sourceImportWithoutRouter&&(!restored||actualSavedNative is null||actualSavedNative.World.TrackGraph is not null||actualSavedNative.World.SourceScriptRouter is not null))
                throw new InvalidDataException("Explicit legacy source admission requires an actual restored save with absent graph/router owners.");
            if(graphOnlyWithSavedRouter)
            {
                if(!restored||actualSavedNative is null||actualSavedNative.World.TrackGraph is not null||actualSavedNative.World.SourceScriptRouter is null)
                    throw new InvalidDataException("Legacy graph-only admission requires its actual saved router and absent graph.");
                // Existing source continuation is validated, never translated to
                // a new empty queue/clock. Normal native identity/admission and
                // the full-candidate transaction remain mandatory afterwards.
                using var router=NativeScriptRouter.Restore(actualSavedNative.World.SourceScriptRouter);
            }
            return !restored&&includeProfileObjects||sourceImportWithoutRouter||graphOnlyWithSavedRouter;
        }
    }
}
