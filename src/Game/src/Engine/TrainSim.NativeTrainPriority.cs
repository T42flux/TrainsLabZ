namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Effective client1419c0 result for the current native manager.
    /// A local inactive client (+4=0) admits. Driver ownership and manual/AI
    /// mode are not substitutes for client authorization.</summary>
    public Func<NativeProductionWorld.Manager,(bool Active,bool Authorised)> TrainPriorityPermission {get;set;}
        = _=>(false,false);
    public NativeProductionWorld.Manager ResolveNativePriorityManager(uint identity)
    {
        if(identity==0||NativeWorld is null)throw new InvalidDataException("Train priority has no installed native manager.");
        // build97-fix6: same single-match rule without a Linq array per call.
        NativeProductionWorld.Manager? match97f6=null;int count97f6=0;
        foreach(var m in NativeWorld.Managers)
            if((m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==identity){match97f6=m;count97f6++;}
        if(count97f6!=1)throw new InvalidDataException("Train priority receiver is not one current canonical native manager.");
        return match97f6!;
    }
    public uint GetNativeTrainPriority(uint identity)=>ResolveNativePriorityManager(identity).ManagerGraph.State.TrainPriorityNumber;
    public bool SetNativeTrainPriority(uint identity,int value)
    {
        var manager=ResolveNativePriorityManager(identity);var permission=TrainPriorityPermission(manager);
        if(permission.Active&&!permission.Authorised)return false;
        manager.ManagerGraph.State.TrainPriorityNumber=NativeTrainPriorityNumber.Clamp(value);return true;
    }
}
