namespace TrainzLab.Engine;

/// <summary>The local client reference producer used by DriverScript+bc and
/// Train+94. Original842598 registration invokes14e868(role2); type13 local
/// driver keys acquire the client's current token. A manager observes the first
/// primary driver's token at570c6c, after the ordinary world post phase.
///
/// Tokens here are opaque interned identities:0 is the empty string and1 the
/// current local client's nonempty identity. They are not captured pointers or
/// guessed peer-name strings. The source gates use only identity and emptiness
/// while the single-player client has no connected references(+4=0). Remote
/// replication and nonlocal token contents require their own producer.</summary>
public sealed class NativeDriverOwnership
{
    public sealed class DriverRow
    {
        public string Key {get;set;}="";
        public uint Token {get;set;}=1;
        public uint Manager {get;set;}
        public bool Primary {get;set;}
        public uint? NativeScriptIdentity {get;set;}
    }
    public sealed class ManagerRow
    {
        public uint Identity {get;set;}
        public bool Registered {get;set;}=true;
        public uint Observed {get;set;}
        public List<string> Primary {get;set;}=[];
        public List<string> Secondary {get;set;}=[];
    }
    public sealed class State
    {
        public int Version {get;set;}=1;
        public bool WorldSelector {get;set;}
        public bool ScriptActorsAdmitted {get;set;}
        public List<DriverRow> Drivers {get;set;}=[];
        public List<ManagerRow> Managers {get;set;}=[];
    }
    private sealed class Manager
    {
        public required ManagerRow Row;
        public required NativeScriptOwnerReference Reference;
        public required NativeManagerDeferredSlot Deferred;
        public required Action<uint> Observer;
        public required Func<Action> CaptureObserver;
    }
    private readonly Dictionary<string,DriverRow> drivers=new(StringComparer.Ordinal);
    private readonly Dictionary<uint,Manager> managers=[];
    // References in this older gate DTO represents source string+8 length.
    // Its boolean normalization preserves every local source decision; the
    // number is never serialized or presented as the native string's length.
    private readonly NativeScriptOwnerReference.Owner empty=new(){References=0};
    private readonly NativeScriptOwnerReference.Owner local=new(){References=1};
    private readonly NativeScriptOwnerReference.Wrapper client;
    private readonly NativeDeferredOwnerState deferredClient=new();
    public bool WorldSelector {get;set;}
    public bool ScriptActorsAdmitted {get;set;}
    /// <summary>Original per-slot virtual+24. The normal composition binds
    /// its manager policy; state-only callers may observe the token graph alone.</summary>
    public Action<uint,uint,uint>? ReferenceChanged {get;set;}
    public NativeDriverOwnership()
    {client=new(){References=0,Retired=0,CurrentOwner=local};deferredClient.EmbeddedValue=1;}

    // Restore the existing owners of an unpublished split attempt. Save restoration
    // deliberately creates new owners; this preserves aliases and does not notify them.
    internal Action CaptureTransaction()
    {
        var savedDrivers=drivers.ToArray();var savedManagers=managers.ToArray();
        var selector=WorldSelector;var admitted=ScriptActorsAdmitted;var changed=ReferenceChanged;
        var undo=new List<Action>();
        var owners=new HashSet<NativeScriptOwnerReference.Owner>();
        var wrappers=new HashSet<NativeScriptOwnerReference.Wrapper>();
        void Owner(NativeScriptOwnerReference.Owner? owner)
        {
            if(owner is null||!owners.Add(owner))return;
            var references=owner.References;var type=owner.Type;
            undo.Add(()=>{owner.References=references;owner.Type=type;});
        }
        void Wrapper(NativeScriptOwnerReference.Wrapper? wrapper)
        {
            if(wrapper is null||!wrappers.Add(wrapper))return;
            var references=wrapper.References;var retired=wrapper.Retired;var current=wrapper.CurrentOwner;
            Owner(current);
            undo.Add(()=>{wrapper.References=references;wrapper.Retired=retired;wrapper.CurrentOwner=current;});
        }
        Owner(empty);Owner(local);Wrapper(client);
        var clientReferences=deferredClient.References;var clientReady=deferredClient.ReadyByte;
        var clientEmbedded=deferredClient.EmbeddedValue;
        foreach(var pair in savedDrivers)
        {
            var row=pair.Value;var key=row.Key;var token=row.Token;var manager=row.Manager;
            var primary=row.Primary;var script=row.NativeScriptIdentity;
            undo.Add(()=>{row.Key=key;row.Token=token;row.Manager=manager;row.Primary=primary;row.NativeScriptIdentity=script;});
        }
        foreach(var pair in savedManagers)
        {
            var manager=pair.Value;var row=manager.Row;var identity=row.Identity;
            var registered=row.Registered;var observed=row.Observed;
            var primary=row.Primary;var primaryRows=primary.ToArray();
            var secondary=row.Secondary;var secondaryRows=secondary.ToArray();
            var reference=manager.Reference;var wrapped=reference.Wrapped;var observedOwner=reference.ObservedOwner;
            var deferred=manager.Deferred;var deferredUndo=deferred.CaptureTransaction();
            var observer=manager.Observer;var captureObserver=manager.CaptureObserver;
            var observerUndo=captureObserver();
            Wrapper(wrapped);Owner(observedOwner);
            undo.Add(()=>
            {
                manager.Row=row;row.Identity=identity;row.Registered=registered;row.Observed=observed;
                row.Primary=primary;primary.Clear();primary.AddRange(primaryRows);
                row.Secondary=secondary;secondary.Clear();secondary.AddRange(secondaryRows);
                manager.Reference=reference;reference.Wrapped=wrapped;reference.ObservedOwner=observedOwner;
                manager.Deferred=deferred;deferredUndo();
                manager.Observer=observer;manager.CaptureObserver=captureObserver;observerUndo();
            });
        }
        return ()=>
        {
            var retained=savedManagers.Select(pair=>pair.Value).ToHashSet();
            foreach(var manager in managers.Values)
                if(!retained.Contains(manager))
                {
                    manager.Reference.Wrapped=null;manager.Deferred.Owner=null;
                    manager.Deferred.Observers.Remove(manager.Observer);
                }
            foreach(var restore in undo)restore();
            deferredClient.References=clientReferences;deferredClient.ReadyByte=clientReady;
            deferredClient.EmbeddedValue=clientEmbedded;
            drivers.Clear();foreach(var pair in savedDrivers)drivers.Add(pair.Key,pair.Value);
            managers.Clear();foreach(var pair in savedManagers)managers.Add(pair.Key,pair.Value);
            WorldSelector=selector;ScriptActorsAdmitted=admitted;ReferenceChanged=changed;
        };
    }
    public void SynchronizeClient(uint active,byte unrestricted)
    {
        client.References=active;client.Retired=unrestricted;
        deferredClient.References=active;deferredClient.ReadyByte=unrestricted;
    }

    public void RegisterManager(uint identity,bool registered=true)
    {
        if(identity==0||identity==uint.MaxValue)throw new InvalidDataException("Driver ownership requires a live manager identity.");
        if(managers.TryGetValue(identity,out var existing))
        {
            if(registered&&!existing.Row.Registered)
            {existing.Row.Registered=true;existing.Reference.Wrapped=client;existing.Deferred.Owner=deferredClient;}
            return;
        }
        RegisterManagerCold89(identity,registered);
    }
    private void RegisterManagerCold89(uint identity,bool registered)
    {
        var reference=new NativeScriptOwnerReference{Wrapped=registered?client:null,ObservedOwner=empty};
        var slot=new NativeManagerDeferredSlot{Owner=registered?deferredClient:null,StaticValue=()=>0};
        uint observed=0;
        Action<uint> observer=value=>
        {uint previous=observed;observed=value;reference.ObservedOwner=Token(value);ReferenceChanged?.Invoke(identity,previous,value);};
        Func<Action> captureObserver=()=>{uint saved=observed;return ()=>observed=saved;};
        slot.Observers.Add(observer);
        managers.Add(identity,new(){Row=new(){Identity=identity,Registered=registered},Reference=reference,Deferred=slot,Observer=observer,CaptureObserver=captureObserver});
    }
    /// <summary>Release the local reference slot only when its actual manager is
    /// destroyed. An empty but live manager still owns its registered slot.
    /// Original5818b4 unregisters the role2 slot through14ad4c; its tail
    /// calls1a92a4, which releases a nonempty observed token without running
    /// deferred570c6c/commit14a254. Only internally owned local token views
    /// are admitted here; nonlocal/pending-world lifetime remains refused.</summary>
    /// <remarks>No token change or ownership-loss callback is synthesized.</remarks>
    public void ValidateManagerRetirement(uint identity)
    {
        if(!managers.TryGetValue(identity,out var manager))
            throw new InvalidDataException("Retired manager has no registered native driver ownership.");
        if(manager.Row.Primary.Count!=0||manager.Row.Secondary.Count!=0||drivers.Values.Any(d=>d.Manager==identity))
            throw new InvalidDataException("Cannot retire native driver ownership while drivers remain assigned.");
        var reference=manager.Reference;var slot=manager.Deferred;
        // A stale observed local token is valid after the driver's actual
        // vehicle moved to another manager. Destruction releases that token;
        // it does not reselect an empty token or restart a source driver.
        if(slot.CommittedValue>1||!ReferenceEquals(reference.ObservedOwner,Token(slot.CommittedValue)))
            throw new NotSupportedException("Unknown observed driver ownership has no retirement producer.");
        if(slot.ContactValue is >1||slot.WorldSelector||WorldSelector)
            throw new NotSupportedException("Nonlocal or pending-world driver ownership has no retirement producer.");
        if(manager.Row.Registered
            ?!ReferenceEquals(reference.Wrapped,client)||!ReferenceEquals(slot.Owner,deferredClient)
            :reference.Wrapped is not null||slot.Owner is not null)
            throw new NotSupportedException("Nonlocal native driver ownership has no retirement producer.");
        if(!Ready(identity)||reference.ExpiredAdmission()==0)
            throw new NotSupportedException("Unready native driver ownership has no retirement producer.");
    }
    public void RetireManager(uint identity)
    {
        ValidateManagerRetirement(identity);
        var manager=managers[identity];var slot=manager.Deferred;var reference=manager.Reference;
        // All checks precede mutation. Detach held slot/reference views as well
        // as the registry row, without running deferred selection or callbacks.
        slot.Owner=null;slot.ContactValue=null;reference.Wrapped=null;
        reference.ObservedOwner=null;slot.Observers.Remove(manager.Observer);
        managers.Remove(identity);
    }
    private NativeScriptOwnerReference.Owner Token(uint value)=>value switch
    {0=>empty,1=>local,_=>throw new InvalidDataException("Unknown native local peer token.")};
    public void RegisterLocalDriver(string key,uint? scriptIdentity=null)
    {
        if(string.IsNullOrEmpty(key)||key.Length>256)throw new InvalidDataException("Invalid source driver instance identity.");
        if(scriptIdentity is 0 or uint.MaxValue)throw new InvalidDataException("Invalid admitted source driver actor identity.");
        if(drivers.TryGetValue(key,out var prior))
        {if(prior.NativeScriptIdentity!=scriptIdentity)throw new InvalidDataException("Source driver script actor changed without world replacement.");return;}
        if(scriptIdentity is {} identity&&drivers.Values.Any(d=>d.NativeScriptIdentity==identity))
            throw new InvalidDataException("Source driver script actor is duplicated.");
        drivers.Add(key,new(){Key=key,Token=1,NativeScriptIdentity=scriptIdentity});
    }
    public void MoveDriver(string key,uint manager,bool primary)
    {
        if(!drivers.TryGetValue(key,out var driver))throw new InvalidDataException("Unregistered source driver instance.");
        if(manager!=0&&!managers.ContainsKey(manager))throw new InvalidDataException("Driver destination has no registered native manager.");
        if(driver.Manager==manager&&driver.Primary==primary)return;
        if(driver.Manager!=0&&managers.TryGetValue(driver.Manager,out var old))
        {old.Row.Primary.Remove(key);old.Row.Secondary.Remove(key);}
        driver.Manager=manager;driver.Primary=primary;
        if(manager!=0)
        {
            var row=managers[manager].Row;
            var list=primary?row.Primary:row.Secondary;
            if(!list.Contains(key,StringComparer.Ordinal))list.Add(key);
        }
    }
    public void RemoveDriver(string key)
    {if(!drivers.ContainsKey(key))return;MoveDriver(key,0,false);drivers.Remove(key);}
    public NativeScriptOwnerReference Reference(uint manager)
        =>managers.TryGetValue(manager,out var value)?value.Reference:
            throw new InvalidDataException("No source driver reference for this manager.");
    public NativeManagerDeferredSlot Deferred(uint manager)
        =>managers.TryGetValue(manager,out var value)?value.Deferred:
            throw new InvalidDataException("No source deferred reference for this manager.");
    public string? FirstPrimaryDriver(uint manager)=>managers[manager].Row.Primary.FirstOrDefault();
    public void PrepareDeferred(uint manager)
    {
        var owner=managers[manager];var list=owner.Row.Primary;
        owner.Deferred.ContactValue=list.Count==0?null:drivers[list[0]].Token;
        owner.Deferred.WorldSelector=WorldSelector;
    }
    public bool Ready(uint manager)
    {
        var owner=Deferred(manager).Owner;
        return owner is null||owner.References==0||owner.ReadyByte!=0;
    }
    public State Capture()=>new()
    {
        WorldSelector=WorldSelector,ScriptActorsAdmitted=ScriptActorsAdmitted,
        Drivers=drivers.Values.Select(d=>new DriverRow{Key=d.Key,Token=d.Token,Manager=d.Manager,Primary=d.Primary,NativeScriptIdentity=d.NativeScriptIdentity}).ToList(),
        Managers=managers.Values.Select(m=>new ManagerRow{Identity=m.Row.Identity,Registered=m.Row.Registered,Observed=m.Deferred.CommittedValue,
            Primary=m.Row.Primary.ToList(),Secondary=m.Row.Secondary.ToList()}).ToList(),
    };
    public static void Validate(State state)
    {
        if(state.Version!=1||state.Drivers is null||state.Managers is null||state.Drivers.Count>4096||state.Managers.Count>8192)
            throw new InvalidDataException("Invalid native local driver ownership state.");
        var ids=new HashSet<uint>();var keys=new HashSet<string>(StringComparer.Ordinal);
        foreach(var m in state.Managers)
            if(m.Identity is 0 or uint.MaxValue||!ids.Add(m.Identity)||m.Observed>1||!m.Registered&&m.Observed!=0||m.Primary is null||m.Secondary is null||m.Primary.Count+m.Secondary.Count>4096)
                throw new InvalidDataException("Invalid or duplicate native driver manager reference.");
        var actors=new HashSet<uint>();
        foreach(var d in state.Drivers)
            if(string.IsNullOrEmpty(d.Key)||d.Key.Length>256||!keys.Add(d.Key)||d.Token!=1||d.Manager==0&&d.Primary||d.Manager!=0&&!ids.Contains(d.Manager))
                throw new InvalidDataException("Invalid native source driver token reference.");
            else if(state.ScriptActorsAdmitted?(d.NativeScriptIdentity is not {} actor||actor is 0 or uint.MaxValue||!actors.Add(actor)):d.NativeScriptIdentity is not null)
                throw new InvalidDataException("Invalid source driver script-group actor registry.");
        var byKey=state.Drivers.ToDictionary(d=>d.Key,StringComparer.Ordinal);var listed=new HashSet<string>(StringComparer.Ordinal);
        foreach(var m in state.Managers)
            foreach(var pair in new[]{(m.Primary,true),(m.Secondary,false)})
                foreach(string key in pair.Item1)
                    if(string.IsNullOrEmpty(key)||!listed.Add(key)||!byKey.TryGetValue(key,out var d)||d.Manager!=m.Identity||d.Primary!=pair.Item2)
                        throw new InvalidDataException("Native driver list does not match its source location.");
        if(state.Drivers.Any(d=>d.Manager!=0&&!listed.Contains(d.Key)))
            throw new InvalidDataException("Located native driver is absent from its ordered manager list.");
    }
    public static NativeDriverOwnership Restore(State state)
    {
        Validate(state);var owner=new NativeDriverOwnership{WorldSelector=state.WorldSelector,ScriptActorsAdmitted=state.ScriptActorsAdmitted};
        foreach(var row in state.Managers)owner.RegisterManager(row.Identity,row.Registered);
        foreach(var row in state.Drivers)owner.RegisterLocalDriver(row.Key,row.NativeScriptIdentity);
        foreach(var row in state.Managers)
        {
            foreach(string key in row.Primary)owner.MoveDriver(key,row.Identity,true);
            foreach(string key in row.Secondary)owner.MoveDriver(key,row.Identity,false);
            var slot=owner.Deferred(row.Identity);
            // Detached candidate initialization: reconstruct the saved observed
            // token before reattaching its pending producer. No live VM events.
            slot.ContactValue=row.Observed;slot.Run();owner.PrepareDeferred(row.Identity);
        }
        return owner;
    }
}
