namespace TrainzLab.Engine
{
    public sealed partial class GslHost
    {
        internal bool LegacyHasConfiguredTriggers84()
        {
            // Detached-host construction is already inside the acceptance epoch
            // bootstrap. This installs actual bindings; it never captures them
            // to default-fill converted data.
            EnsureInProcessCheckpointOwners83();
            return compiledTriggers83 is not null;
        }
    }
}
