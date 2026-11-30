namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Declared paused diagnostic over the actual bound permission
    /// object. Call and restore inside one scenario step; never tick/save while
    /// this scope is active. This is not a source Active/Unrestricted producer.</summary>
    internal Action RestrictLegacySignalAcceptance83()
    {
        if(NativeWorld is null||LegacySignalLighting83 is null)
            throw new InvalidOperationException("Legacy lamp diagnostic needs the admitted native world.");
        uint active=_worldPermission.Active;byte unrestricted=_worldPermission.Unrestricted;
        _worldPermission.Active=1;_worldPermission.Unrestricted=0;
        bool released=false;
        return ()=>{if(released)return;released=true;
            _worldPermission.Active=active;_worldPermission.Unrestricted=unrestricted;};
    }
}
