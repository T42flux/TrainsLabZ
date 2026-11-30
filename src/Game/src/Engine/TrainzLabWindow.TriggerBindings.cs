namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private Func<uint,string?> NativeTriggerIdentityKeys()
    {
        // These are actual host keys used by SimGslState and the selected
        // source profile registrar. Retain a queued actor's identity alias
        // after physical retirement; never select a nearby replacement car.
        var keys=new Dictionary<uint,string>();
        void Refresh()
        {
            if(_sim is {} world)
            {
                foreach(var train in world.Trains)
                {
                    if(train.NativeIdentity!=0)keys[train.NativeIdentity]="native-train:"+train.NativeIdentity.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    foreach(var car in train.Vehicles)
                        if(car.NativeIdentity!=0)keys[car.NativeIdentity]="vehicle:"+car.SourceKey;
                }
                foreach(var clone in world.ActiveCloneManagers)
                {
                    if(clone.ManagerIdentity!=0)keys[clone.ManagerIdentity]="native-train:"+clone.ManagerIdentity.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    foreach(var car in clone.Members)
                        if(car.NativeIdentity!=0)keys[car.NativeIdentity]="vehicle:"+car.SourceKey;
                }
            }
            if(_nativeSession is {} session)
            {
                // Use the complete native authored ledger, including base route
                // actors. Extra selected-profile records are only a subset.
                foreach(var actor in session.ObjectIdentities.Identities)
                    keys[actor.Value]="route:"+actor.Key;
                // EngineHost groups source signal mesh records in order and
                // names the one canonical GSObject from the group's first ID.
                if(_gslHost is {} host)
                    foreach(var signal in host.Signals)
                        if(signal.RecordIds.Count>0)
                            foreach(string record in signal.RecordIds)
                                if(session.ObjectIdentities.TryFor(record,out uint identity))
                                    keys[identity]="signal:"+signal.RecordIds[0];
            }
        }
        Refresh();
        return identity=>{Refresh();return keys.TryGetValue(identity,out string? key)?key:null;};
    }
}
