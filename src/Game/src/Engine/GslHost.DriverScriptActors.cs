namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private string? NativeDriverActorKey(uint identity)
    {
        if(NativeServiceWorld is not {} world)return null;
        var rows=world.NativeDrivers.Drivers.Where(d=>d.SourceVmOwned&&d.NativeScriptIdentity==identity).ToArray();
        if(rows.Length>1)throw new InvalidDataException("Native source driver script actor is duplicated.");
        return rows.Length==1?"driver:"+rows[0].IdentityKey:null;
    }
}
