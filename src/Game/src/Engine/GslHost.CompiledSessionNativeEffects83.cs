using System.Text.Json;



namespace TrainzLab.Engine;



public sealed partial class GslHost

{

    public Func<CompiledSessionEffectRequest83,IReadOnlyList<TrainVehicle>>? CompiledSessionVehicleSelector83 {get;set;}

    private Dictionary<string,double> directCleanupDelays83=new(StringComparer.Ordinal);

    private List<(uint Vehicle,double Due)> directCleanupPending83=[];

    // fix7: authored session junction settings held while a train is on the points (see SetJunctionsRule).

    private sealed record DeferredSessionJunctionSaved98(uint Junction,string SourceKey,uint Knot,int Direction);
    private sealed record DeferredSessionJunctionLive98(DeferredSessionJunctionSaved98 Saved,TrainSim World,
        (int Vertex,NativeJunctionRecord Record)? Point);
    private Dictionary<uint,DeferredSessionJunctionLive98> directDeferredJunctions20261104=new();

    private Dictionary<string,DirectVehiclePhysicsOverride83> directPhysicsOverrides83=new(StringComparer.Ordinal);

    private NativeMapNameSource? directSessionNativeNames83;

    private string DirectSessionObjectName83(string key,string? current)

    {

        directSessionNativeNames83??=NativeMapNameSource.Load(compiledSignalMapDir83);

        if(directSessionNativeNames83.TryActor(key,out var record))

            return (record with{AuthoredName=current??record.AuthoredName}).Name;

        return current??"";

    }



    private CompiledSessionEffectResult83 ApplyCompiledSessionNativeEffect83(CompiledSessionEffectRequest83 request)

    {

        var world=NativeServiceWorld??throw new InvalidOperationException("No actual authored native world.");

        var p=request.Properties;

        if(request.ClassName=="SetCouplerMasksRule")return ApplyOriginalSetCouplerMasksRule119(request);

        if(request.ClassName=="SetJunctionsRule")

        {

            var graph=world.SourceTrackGraph??throw new InvalidOperationException("No actual native junction graph.");

            var list=CompiledSessionProperties83.Find(p,"genericlisthandler.listitems");

            if(list is not{}items)return new(true);

            foreach(var row in items.EnumerateObject())

            {

                string name=CompiledSessionProperties83.Text(row.Value,"junctionlistitem.junctionname");

                var candidates=RouteObjects.Where(o=>o.Kind.Contains("junction",StringComparison.OrdinalIgnoreCase)&&DirectSessionObjectName83(o.VmKey,o.MapName)==name)

                    .Select(o=>graph.TryJunction(o.VmKey,out var actor)?actor:null).Where(j=>j is not null).DistinctBy(j=>j!.Identity).ToArray();

                if(candidates.Length!=1)

                    throw new InvalidDataException("Authored junction name has no unique current native actor: "+name);

                var junction=candidates[0]!;

                var setting=CompiledSessionProperties83.Find(row.Value,"junctionlistitem.junctionsetting");

                int direction=setting is{}s?checked((int)CompiledSessionProperties83.Number(s,"enumeratedpropertyhandler.itemindex",3)):3;

                if(direction is >=0 and <=2)

                {

                    // fix7: never flip points under a train. A session switch that lands while a long train is

                    // crossing sends its rear vehicles down the other leg, splitting and derailing it (Local

                    // Passenger: rule 58 on S1 P1 Depart switches Branch Junction 1 and both single-track

                    // junctions while the Deltic or the player's own coaches can still be on them). Hold the

                    // authored setting while a MOVING train is on the same 12 m TrackCircuitBlock span the

                    // player's point switch uses, then apply it once (TickCompiledSessionDomain83). A train

                    // standing on the points does not hold it, so a stopped train can still be routed.

                    var point=SessionJunctionPoint20261104(world,junction);

                    if(point is {} pv&&SessionJunctionCrossed20261104(world,pv.Vertex,pv.Record))

                    {

                        directDeferredJunctions20261104[junction.Identity]=new(
                            new(junction.Identity,junction.Source.CanonicalKey,junction.Source.Knot,direction),world,pv);

                        DebugLog.Add(DebugSeverity.Info,"session-junction","held "+name+" -> "+direction+" until the points are clear");

                    }

                    else

                    {

                        directDeferredJunctions20261104.Remove(junction.Identity);

                        ApplyNativeTrackService(JsonSerializer.SerializeToElement(new{operation="Junction.SetDirection",junction=junction.Identity,direction}));

                    }

                }

                var locked=CompiledSessionProperties83.Find(row.Value,"junctionlistitem.junctionlock");

                bool enabled=locked is null||!CompiledSessionProperties83.Flag(locked.Value,"genericboolhandler.boolvalue");

                ApplyNativeTrackService(JsonSerializer.SerializeToElement(new{operation="Junction.AllowManualControl",junction=junction.Identity,enabled}));

            }

            compiledSessionsBaseCalls83++;return new(true);

        }

        if(request.ClassName=="SetSignalExtendedRule")

        {

            string name=CompiledSessionProperties83.Text(p,"setsignalextendedrule.signalname");

            int state=checked((int)CompiledSessionProperties83.Number(p,"setsignalextendedrule.signalstate",-1));

            // SetSignalExtendedRule completes even if no signal is selected or the named owner is absent.
            // ANG1 0x8f3580 retains the first name registration on a duplicate.
            // The signal registry preserves source registration order.
            var target = name.Length == 0 ? null : Signals.FirstOrDefault(signal =>
                signal.MapName == name || InProcessRegistry83!.Signals.FirstOrDefault(row => row.Index == signal.Index) is { } source &&
                DirectSessionObjectName83("route:" + source.SourceKey, signal.MapName) == name);
            if (target is null)
            {
                if (name.Length != 0)
                    DebugLog.Add(DebugSeverity.Info, "session-signal", "No signal named " + name);
                compiledSessionsBaseCalls83++;
                return new(true);
            }

            InitializeCompiledSignals83();

            var runtime=compiledSignalRuntime83??throw new InvalidOperationException("No direct compiled signal owner.");

            if(compiledSignalBoundCount83!=Signals.Count)

            {runtime.BindScope(this,_defaultSignalBindings83,CompiledSignalConfigs83);compiledSignalBoundCount83=Signals.Count;}

            runtime.ApplyAuthoredState83(this,target.Index,state,"SetSignalExtendedRule");

            compiledSessionsBaseCalls83++;return new(true);

        }

        if(request.ClassName=="TrainControl")return ApplyAuthoredTrainControl98(request);

        if(request.ClassName=="CleanUpDerailedTrains")

        {

            double delay=CompiledSessionProperties83.Number(p,"cleanupderailedtrainsrule.delay",60);

            if(!double.IsFinite(delay)||delay<0)throw new InvalidDataException("Invalid authored derail cleanup delay.");

            directCleanupDelays83[request.SessionId+":"+request.RuleIndex]=delay;

            compiledSessionsBaseCalls83++;return new(true);

        }

        if(request.ClassName==CouplerBreakageHudRule98.Class)
        {
            CouplerStrainVisibility98?.Invoke(CouplerBreakageHudRule98.Visible(p));
            compiledSessionsBaseCalls83++;
            return new(true,RemainsActive:true);
        }
        if(request.ClassName=="VehiclePhysicsRule")
        {
            var vehicles=(CompiledSessionVehicleSelector83??SelectCompiledSessionVehicles83)(request);
            ValidateCompiledSessionVehicles83(world,vehicles);
            var settings=VehiclePhysicsRule98.ReadSettings(p);
            if(!float.IsFinite(settings.Expansion)||!float.IsFinite(settings.CoupleVelocity)||
                settings.Expansion<0||settings.CoupleVelocity<0)
                throw new InvalidDataException("Invalid source coupler parameters.");
            foreach(var car in vehicles)
            {
                car.Spec=CopyAuthoredVehicleSpec83(car.Spec,settings.Expansion,settings.CoupleVelocity);
                directPhysicsOverrides83[car.SourceKey]=new(car.SourceKey,settings.Expansion,settings.CoupleVelocity);
                world.ApplyVehicleCommand(new(car.SourceKey,"SetCouplerBreakageEnabled",1,false));
                world.ApplyVehicleCommand(new(car.SourceKey,"SetCouplerBreakageEnabled",1,false));
                var traction=world.TractionControl(car)??throw new InvalidOperationException("Physics rule car has no traction owner.");
                foreach(var (method,value)in new[]{("SetMaximumTractiveEffort",settings.Maximum(traction.DefaultMaximum)),
                    ("SetWheelslipTractionMultiplier",settings.Wheelslip),("SetSandingTractionMultiplier",settings.Sanding)})
                    ApplyNativeVehicleTraction(JsonSerializer.SerializeToElement(new{vehicle=car.SourceKey,
                        operation=method,valueWord=BitConverter.SingleToUInt32Bits(value)}));
                if(!world.ApplyVehicleCommand(new(car.SourceKey,"SetCabinSwayAmount",settings.CabSway,false)))
                    throw new InvalidOperationException("Actual vehicle body setter refused authored cabin sway.");
            }
            CouplerStrainVisibility98?.Invoke(VehiclePhysicsRule98.ShowHud(p));
            compiledSessionsBaseCalls83++;return new(true);
        }

        throw new InvalidDataException("No native authored effect for "+request.ClassName);

    }



    private void ObserveCompiledSessionDomainEvent83(CompiledRuleEvent83 message,double clock)

    {

        ObserveLegacyTrigger98(message);
        ObserveStationVisit98(message);
        ObserveNavigationContact98(message);
        ObserveNativeAuthoredConditionEvent83(message);

        ObserveDirectDriverSetup83(message);

        ObservePowerStation98(message);
        ObserveTimetableRule98(message);
        ObserveInProcessScheduleEvent83(message);

        if(message.Major!="Vehicle"||message.Minor!="Derailed")return;

        var world=NativeServiceWorld??throw new InvalidOperationException("No native derail cleanup world.");

        // A split removes members from its source Train immediately. The

        // actual current native manager registry includes its active clone.

        if(world.NativeWorld is not{}native||!native.Managers.SelectMany(m=>m.Members)

            .Distinct().Any(c=>c.NativeIdentity==message.Source))return;

        foreach(double delay in directCleanupDelays83.Values)directCleanupPending83.Add((message.Source,clock+delay));

    }

    private static (int Vertex,NativeJunctionRecord Record)? SessionJunctionPoint20261104(TrainSim world,NativeTrackGraphContext.Junction junction)

    {

        if(world.Network?.JunctionController is not {} points)return null;

        var record=points.Records.FirstOrDefault(r=>r.Knot==junction.Source.Knot);

        if(record is null)return null;

        foreach(int v in points.MappedVertices)

            if(points.TryGetPointControl(v,out var control,out _)&&control.Knot==record.Knot)return (v,record);

        return null;

    }

    /// <summary>fix7: a vehicle body on the points' span while a vehicle at the points is moving.</summary>

    private static bool SessionJunctionCrossed20261104(TrainSim world,int vertex,NativeJunctionRecord record)

    {

        if(!world.IsVertexLockedByCurrentMembers93(vertex))return false;
        foreach(var car in world.CurrentJunctionMembers93())
        {

            if(MathF.Abs(car.SourceGeometry?.Speed??0f)<.2f)continue;

            var p=world.Network.PositionAt(car.Pose);var w=record.WorldPosition;

            float dx=p.X-w.X,dy=p.Y-w.Y,dz=p.Z-w.Z;

            if(MathF.Sqrt(dx*dx+dy*dy+dz*dz)<car.Length*.5f+12f)return true;

        }

        return false;

    }

    private void TickDeferredSessionJunctions20261104()

    {

        if(directDeferredJunctions20261104.Count==0)return;

        var world=NativeServiceWorld;

        foreach(var pair in directDeferredJunctions20261104.ToArray())

        {

            var held=pair.Value;

            if(!ReferenceEquals(held.World,world)){directDeferredJunctions20261104.Remove(pair.Key);continue;}

            if(held.Point is not {} point)
            {
                // The restored graph is composed after the detached host transaction prepares.
                var graph=held.World.SourceTrackGraph;
                if(graph is null)continue;
                if(!graph.TryJunction(pair.Key,out var junction)||junction.Source.CanonicalKey!=held.Saved.SourceKey||
                    junction.Source.Knot!=held.Saved.Knot||SessionJunctionPoint20261104(held.World,junction) is not {} rebound)
                    throw new InvalidDataException("Restored deferred junction has no admitted point controller.");
                point=rebound;
                directDeferredJunctions20261104[pair.Key]=held with{Point=point};
            }
            if(SessionJunctionCrossed20261104(held.World,point.Vertex,point.Record))continue;
            int direction=held.Saved.Direction;

            directDeferredJunctions20261104.Remove(pair.Key);

            ApplyNativeTrackService(JsonSerializer.SerializeToElement(new{operation="Junction.SetDirection",junction=pair.Key,direction}));

            DebugLog.Add(DebugSeverity.Info,"session-junction","applied held setting "+direction+" to junction "+pair.Key);

        }

    }

    private void TickCompiledSessionDomain83(double clock)

    {

        TickDirectDriverSetups83();

        TickDirectTimedBrowsers83(clock);

        TickNativeWaitSleeps89();

        TickNativeStopStart89();

        TickNativeTriggerSources90();

        TickDeferredSessionJunctions20261104();

        foreach(var pending in directCleanupPending83.Where(x=>clock>=x.Due).ToArray())

        {

            (NativeServiceWorld??throw new InvalidOperationException("No native cleanup world.")).DeleteAuthoredVehicleManager83(pending.Vehicle);

            directCleanupPending83.Remove(pending);

        }

    }

}



public sealed partial class TrainSim

{

    internal void DeleteAuthoredVehicleManager83(uint vehicle)

    {

        var cars=Trains.Where(t=>!t.Consumed).SelectMany(t=>t.Vehicles).Concat(ActiveCloneManagers.Where(IsSplitCloneActive).SelectMany(c=>c.Members))

            .Distinct().Where(c=>c.NativeIdentity==vehicle).ToArray();

        if(cars.Length==0)return; // Source retained reminder can outlive an earlier cleanup.

        if(cars.Length!=1)throw new InvalidDataException("Derail cleanup vehicle identity is not canonical.");

        object manager=ManagerOfCar(cars[0])??throw new InvalidDataException("Derail cleanup vehicle lost its actual manager.");

        if(!TryReleaseQuickDriveManagers(new[]{manager},out string reason))throw new InvalidOperationException("Original World.DeleteTrain refused: "+reason);

    }

}

