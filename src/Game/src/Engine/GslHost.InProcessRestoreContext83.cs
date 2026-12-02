using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record InProcessRestoreContext83(SessionSnapshotDoc Document,SceneAssets Assets,TrainSim? Candidate)
{
    internal ClassicStaticScenerySaveCompatibility98.Proof? SceneryAppend98 { get; init; }
    // Bound when RestoreCheckpoint enters its existing candidate scope, BEFORE
    // any host owner prepares. Native physical composition still follows commit.
    internal DetachedNativeRestoreOwners24? NativeOwners {get;} =
        Document.Native is{}native&&Candidate?.IdentityPool is{}pool
            ?new(native.World,pool.Ceiling):null;
}

public sealed partial class GslHost
{
    /// <summary>Actual validated saved document and detached application candidate.
    /// Native physical composition follows the outer world commit. Prepare uses
    /// this saved native ledger; callbacks resolve the adopted live world later.</summary>
    internal InProcessRestoreContext83? ActiveInProcessRestoreContext83 {get;private set;}
    private DetachedNativeRestoreOwners24? RequestRestoreNativeOwners24(TrainSim world)
    {
        if(ActiveInProcessRestoreContext83 is not{}context)return null;
        if(!ReferenceEquals(context.Candidate,world))
            throw new InvalidDataException("Detached native restore world differs from its actual candidate.");
        return context.NativeOwners??throw new InvalidDataException("Detached native restore owners were not bound from the actual saved candidate.");
    }
}
