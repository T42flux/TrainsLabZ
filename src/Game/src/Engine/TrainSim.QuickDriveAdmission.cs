namespace TrainzLab.Engine;

/// <summary>A synchronous, prepared append. Preparation may allocate only
/// unpublished owners. Rollback removes this append's stores, retaining every
/// pre-existing owner and the monotonic native identity allocation ceiling.</summary>
public sealed record NativeQuickDriveAdmissionStep(Action Commit,Action Rollback);

public sealed partial class TrainSim
{
    private Func<NativeQuickDrivePlacementPlan,IReadOnlyDictionary<TrainVehicle,NativeVehicleControlOwner>,NativeQuickDriveAdmissionStep>? _prepareQuickDriveComposition;
    private Func<NativeQuickDrivePlacementPlan,NativeQuickDriveAdmissionStep>? _prepareQuickDrivePublication;
    private readonly Dictionary<TrainVehicle,NativeQuickDrivePlacementOrigin> _quickDriveOrigins=[];
    public IReadOnlyDictionary<TrainVehicle,NativeQuickDrivePlacementOrigin> QuickDriveOrigins=>_quickDriveOrigins;
    public int QuickDriveNextSourceConsistIndex=>checked(Trains.SelectMany(t=>t.Vehicles)
        .Concat(_quickDriveOrigins.Keys).Select(v=>v.SourceConsistIndex).DefaultIfEmpty(-1).Max()+1);

    public void BindQuickDrivePublication(Func<NativeQuickDrivePlacementPlan,NativeQuickDriveAdmissionStep> prepare)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        if(_prepareQuickDrivePublication is not null)throw new InvalidOperationException("Retain the QuickDrive publication owner.");
        _prepareQuickDrivePublication=prepare;
    }

    public bool ValidateQuickDriveVehicleOrigin(TrainVehicle car)
    {
        if(car.AuthoredSeed is not null||!_quickDriveOrigins.TryGetValue(car,out var origin)||
            origin.SourceConsistIndex!=car.SourceConsistIndex||car.SourceVehicleIndex<0||
            car.SourceVehicleIndex>=origin.Descriptors.Count||origin.SourceSha256.Length!=64||
            origin.Descriptors[car.SourceVehicleIndex].Kuid!=car.Spec.Traincar||car.Spec.Source=="fallback")return false;
        if(origin.User is{} user)
        {
            try{user.Validate();}catch(Exception e)when(e is InvalidDataException or System.Text.Json.JsonException){return false;}
            var descriptors=origin.Forward?user.Vehicles:user.Vehicles.Reverse().ToArray();
            if(origin.Route is not null||origin.Recipe is not null||origin.ConsistKuid.Length!=0||origin.SourceSha256!=user.DefinitionSha256||
                !origin.Descriptors.SequenceEqual(descriptors))return false;
        }
        if(origin.Recipe is{} recipe)
        {
            try{recipe.Validate();}catch(Exception e)when(e is InvalidDataException or System.Text.Json.JsonException){return false;}
            if(origin.Route is not null||origin.ConsistKuid.Length!=0||origin.SourceSha256!=recipe.DescriptorSha256||
                !origin.Forward||origin.Descriptors.Count!=1||origin.Descriptors[0]!=new QuickDriveSavedVehicle(recipe.ModelKuid,true))return false;
        }
        if(origin.Route is{} route)
        {
            try{route.Validate(origin.SourceConsistIndex);}
            catch(InvalidDataException){return false;}
            var descriptors=(origin.Forward?route.Vehicles:route.Vehicles.Reverse()).ToArray();
            if(origin.ConsistKuid.Length!=0||origin.SourceSha256!=route.DescriptorSha256||
                descriptors.Length!=origin.Descriptors.Count||descriptors.Where((v,i)=>
                    v.Kuid!=origin.Descriptors[i].Kuid||v.Facing!=origin.Descriptors[i].Facing).Any())return false;
        }
        return car.SourceParts.Count>0;
    }

    public void BindQuickDriveAdmission(Func<NativeQuickDrivePlacementPlan,
        IReadOnlyDictionary<TrainVehicle,NativeVehicleControlOwner>,NativeQuickDriveAdmissionStep> prepareComposition)
    {
        ArgumentNullException.ThrowIfNull(prepareComposition);
        if(_prepareQuickDriveComposition is not null)
            throw new InvalidOperationException("Retain the installed QuickDrive admission owner.");
        _prepareQuickDriveComposition=prepareComposition;
    }

    public bool TryAdmitQuickDrivePlacement(NativeQuickDrivePlacementPlan plan,out string reason)
    {
        reason="";
        var committed=new List<NativeQuickDriveAdmissionStep>();
        bool rosterAdded=false;
        string stage88="validate";
        try
        {
            ArgumentNullException.ThrowIfNull(plan);
            if(_prepareQuickDriveComposition is null||NativeWorld is null||NativeWorldRefusal is not null||
                AuthoredGeometry is null||AuthoredControls is null||PhysicalMembership is null||ManagerMembership is null||LiveVehicleContacts is null)
                throw new InvalidOperationException("The normal session has no complete new-vehicle admission owner.");
            var cars=plan.Train.Vehicles;
            var existing=NativeWorld.MovementWorldOrder;
            if(Trains.Contains(plan.Train)||plan.Train.Consumed||cars.Count==0||plan.Bindings.Count!=cars.Count||
                !plan.Bindings.Select(b=>b.Vehicle).SequenceEqual(cars)||cars.Distinct().Count()!=cars.Count||
                cars.Any(c=>c.AuthoredSeed is not null||c.SourceGeometry is not null||c.Dynamics is null||
                    c.SourceConsistIndex!=plan.Origin.SourceConsistIndex||existing.Any(old=>ReferenceEquals(old,c)||old.SourceKey==c.SourceKey))||
                plan.ControlOrientation.Count!=cars.Count||!plan.ControlOrientation.Keys.ToHashSet().SetEquals(cars)||
                plan.ControlOrientation.Values.Any(v=>v>1)||plan.Origin.Descriptors.Count!=cars.Count)
                throw new InvalidDataException("Missing, foreign, stale or duplicate new-consist owners.");
            stage88="prepare geometry";
            var geometry=AuthoredGeometry.PrepareQuickDriveAppend(plan);
            stage88="prepare controls";
            var controls=AuthoredControls.PrepareQuickDriveAppend(plan,out var newControls);
            stage88="prepare physical membership";
            var physical=PhysicalMembership.PrepareQuickDriveAppend(plan,newControls);
            stage88="prepare manager membership";
            var membership=ManagerMembership.PrepareQuickDriveAppend(plan,newControls);
            stage88="prepare movement";
            var movement=NativeWorld.PrepareQuickDriveAppend(plan);
            stage88="prepare contacts/resources";
            var contacts=LiveVehicleContacts.PrepareQuickDriveAppend(plan);
            stage88="prepare original running-number constructor";
            var runningNumberConstructor=PrepareRunningNumberConstructor129(plan);
            stage88="prepare source composition";
            var composition=_prepareQuickDriveComposition(plan,newControls)
                ??throw new InvalidOperationException("New-vehicle composition did not return a prepared admission.");
            stage88="prepare signal queries";
            var signalQueries83=PrepareSignalQueryAdmission83(plan);
            stage88="prepare scene publication";
            var publication=_prepareQuickDrivePublication?.Invoke(plan);
            if(IdentityPool is null)throw new InvalidOperationException("No native object identity allocator for new train admission.");
            foreach(var car in cars)if(car.NativeIdentity==0)car.NativeIdentity=IdentityPool.Allocate();
            if(plan.Train.NativeIdentity==0)plan.Train.NativeIdentity=IdentityPool.Allocate();
            // No frame, script receiver, scene redraw or asynchronous yield runs
            // inside this transaction. A failed callback unwinds every new row.
            Trains.Add(plan.Train);rosterAdded=true;
            foreach(var car in cars)_quickDriveOrigins.Add(car,plan.Origin);
            var steps88=new[]{geometry,controls,physical,membership,movement,contacts,composition,signalQueries83,runningNumberConstructor};
            string[] names88={"geometry","controls","physical membership","manager membership","movement","contacts/resources","source composition","signal queries","running-number constructor"};
            for(int i88=0;i88<steps88.Length;i88++)
            {
                stage88="commit "+names88[i88];
                var step=steps88[i88];committed.Add(step);step.Commit();
            }
            stage88="publish current membership/handbrake/turnaround";
            PhysicalMembership.PublishCurrentMembership();
            // Original CreateTrainFromSoup: native SetHandBrake before Turnaround.
            // Demand/movement releases this stop request through the source gate.
            if(plan.Origin.Recipe is null)DirectDriverHandBrake83(plan.Train.NativeIdentity,true); //Not part of430a24/41ad80.
            if(plan.TurnaroundAfterAdmission)TurnaroundNativeManager(plan.Train);
            PhysicalMembership.Validate();
            stage88="commit scene publication";
            if(publication is not null){committed.Add(publication);publication.Commit();}
            MembershipGeneration++;
            return true;
        }
        catch(Exception exception) when(exception is not OutOfMemoryException and not StackOverflowException)
        {
            Console.WriteLine($"quickdrive88: admission failure at {stage88}: {exception}");
            var failures=new List<string>();
            for(int i=committed.Count-1;i>=0;i--)
                try{committed[i].Rollback();}catch(Exception failure){failures.Add(failure.Message);}
            if(plan is not null)
            {
                foreach(var car in plan.Train.Vehicles)_quickDriveOrigins.Remove(car);
                if(rosterAdded)Trains.Remove(plan.Train);
            }
            reason=exception.Message;
            if(failures.Count>0)
                throw new InvalidOperationException("QuickDrive admission rollback failed: "+string.Join("; ",failures),exception);
            return false;
        }
    }
}
