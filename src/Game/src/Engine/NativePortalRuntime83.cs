using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Original installed PortalTunnel entries4/6/7/8/11/12/15 and
/// IndustryTrainController11/15. Actions resolve CURRENT native membership,
/// not renderer mouth depth or the original saved consist list.</summary>
internal sealed class NativePortalRuntime83
{
    internal sealed class Services
    {
        internal required Func<uint,uint> Manager;
        internal Func<uint,bool>? IsCurrentCar;
        internal required Func<uint,uint[]> Members;
        internal required Func<uint,float> Speed;
        internal required Func<uint,bool> ShouldConsume;
        internal required Func<uint,bool> EntryContains;
        internal required Func<uint,(uint Reverser,float Advisory)> ReadControls;
        internal required Action<uint,uint,float> RestoreControls;
        internal required Func<uint,JsonElement?> BeginConsumption;
        internal required Action<uint,float> UpdateVelocity;
        internal required Action<uint> DeleteVehicle;
        internal required Action<uint> DeleteTrain;
        internal required Action<uint,uint,string,string,uint> Post;
        internal required Action ClearTick;
        internal required Action<string> Log;
    }
    internal sealed record Controls(uint Manager,uint Reverser,float Advisory);
    internal sealed record Saved(uint Actor,int State,int Phase,uint[] Remaining,uint[] Controlled,Controls[] Controls,
        float Speed,float ProductionInterval,double? ProductionDue,long Consumed,long NullProduction,JsonElement? DriverRecipe,bool LegacyFilterMissing=false);
    private readonly uint actor;private readonly Services services;
    private readonly List<uint> remaining=[],controlled=[];
    private readonly List<Controls> controls=[];
    private int state,phase;private float speed,productionInterval;private double? productionDue;
    private long consumed,nullProduction;private JsonElement? driverRecipe;
    private bool legacyFilterMissing;
    internal NativePortalRuntime83(uint actor,Services services)
    {if(actor==0)throw new ArgumentOutOfRangeException(nameof(actor));this.actor=actor;this.services=services;}
    internal int State=>state;
    internal long Consumed=>consumed;

    internal void Enter(uint car)
    {
        if(state!=0||legacyFilterMissing||services.IsCurrentCar?.Invoke(car)==false||!services.ShouldConsume(car))return;
        uint manager=services.Manager(car);var cars=services.Members(manager);
        if(cars.Length==0)throw new InvalidDataException("Original Portal consumed an empty native manager.");
        state=1;phase=1;remaining.Clear();remaining.AddRange(cars);
        if(car==cars[^1])remaining.Reverse();
        else if(car!=cars[0]){Finish();return;}
        driverRecipe=services.BeginConsumption(manager);
        InnerEnter(remaining[0]);speed=MathF.Abs(services.Speed(manager));
        services.UpdateVelocity(remaining[0],speed);PostTick();
    }
    private void InnerEnter(uint car)
    {
        if(!services.EntryContains(car)||controlled.Contains(car))return;
        uint train=services.Manager(car);
        bool controlling=controlled.Any(c=>services.Manager(c)==train);
        if(!controlling)
        {
            // Original saved-value list is checked separately from the
            // current controlled-car array (manager changes are observable).
            if(controls.Any(v=>v.Manager==train))return;
            var values=services.ReadControls(train);controls.Add(new(train,values.Reverser,values.Advisory));
        }
        controlled.Add(car);
    }
    private void RemoveControlled(uint car)
    {
        uint train=services.Manager(car);controlled.Remove(car);
        if(controlled.Any(c=>services.Manager(c)==train))return;
        var saved=controls.FirstOrDefault(v=>v.Manager==train);
        services.RestoreControls(train,saved?.Reverser??1,saved?.Advisory??0);
        if(saved is not null)controls.Remove(saved);
    }
    private void PostTick()=>services.Post(actor,actor,"Timer","Tick",250);
    private void Finish()
    {
        state=0;phase=0;remaining.Clear();driverRecipe=null;
        services.Post(actor,actor,"PortalTunnel","Consume-Done",0);
    }
    private bool ReleaseRetiredConsist09()
    {
        if (remaining.Count == 0 || services.IsCurrentCar is not { } live || live(remaining[0])) return false;
        var liveManagers = remaining.Concat(controlled).Where(live).Select(services.Manager).ToHashSet();
        foreach (var saved in controls)
            if (liveManagers.Contains(saved.Manager))
                services.RestoreControls(saved.Manager,saved.Reverser,saved.Advisory);
        controlled.Clear();
        controls.Clear();
        services.ClearTick();
        Finish();
        return true;
    }

    internal void Deliver(uint source,uint destination,string major,string minor)
    {
        if(destination!=actor||ReleaseRetiredConsist09())return;
        if(major=="Object"&&minor=="InnerEnter"&&phase==0){Enter(source);return;}
        if(phase!=1)return;
        if(major=="Timer"&&minor=="Tick"&&source==actor)
        {
            if(speed>10)speed-=1;
            services.UpdateVelocity(remaining[0],speed);PostTick();return;
        }
        if(major!="Object"||minor is not("InnerEnter" or "InnerLeave")||services.IsCurrentCar?.Invoke(source)==false)return;
        uint first=remaining[0];
        if(services.Manager(source)!=services.Manager(first))
        {
            // ConsumeTrain's literal early return on a foreign InnerLeave
            // leaves state1; ThreadMain resumes but ShouldConsume stays false.
            if(minor=="InnerLeave")phase=2;
            return;
        }
        if(minor=="InnerEnter"){InnerEnter(source);return;}
        RemoveControlled(first);
        if(remaining.Count>1)
        {remaining.RemoveAt(0);services.DeleteVehicle(first);consumed++;}
        else
        {
            services.DeleteTrain(services.Manager(first));
            consumed++;
            // PortalTunnel.ConsumeTrain clears its outstanding Tick after the
            // last DeleteTrain and before announcing that the portal is idle.
            services.ClearTick();
            Finish();
        }
    }
    internal void Tick(double clock)
    {
        if(!double.IsFinite(clock)||clock<0)throw new InvalidDataException("Invalid source Portal clock.");
        ReleaseRetiredConsist09();
        if(productionDue is double due&&clock>=due)
        {
            // The installed consist-list is exactly empty. Original Random
            // returns null and AddProduceTrain logs then returns; no EmitTrain
            // message or fabricated train is produced.
            nullProduction++;services.Log("PortalTunnel.AddProduceTrain> null consistDescriptor");
            productionDue=clock+productionInterval;
        }
    }
    /// <summary>Used only by a validated old ThreadProductionSchedule sleep
    /// import: preserve captured interval/remaining time rather than restarting
    /// the source initializer or enabling placed production by guess.</summary>
    internal void RestoreLegacyProductionSleep(double clock,float interval,double remainingSeconds)
    {
        if(!double.IsFinite(clock)||clock<0||!float.IsFinite(interval)||interval<=0||
            !double.IsFinite(remainingSeconds)||remainingSeconds<0||remainingSeconds>interval)
            throw new InvalidDataException("Invalid original Portal production sleep.");
        productionInterval=interval;productionDue=clock+remainingSeconds;
    }
    internal void RestoreLegacyFilterMissing83(bool missing)=>legacyFilterMissing=missing;
    internal Saved Capture()=>new(actor,state,phase,remaining.ToArray(),controlled.ToArray(),controls.ToArray(),speed,
        productionInterval,productionDue,consumed,nullProduction,driverRecipe?.Clone(),legacyFilterMissing);
    internal void Restore(Saved saved,IReadOnlySet<uint> carIds,IReadOnlySet<uint> managerIds)
    {
        if(saved is null||saved.Actor!=actor||saved.State is <0 or >1||saved.Phase is <0 or >2||
            saved.State!=(saved.Phase==0?0:1)||saved.Remaining is null||saved.Controlled is null||saved.Controls is null||
            saved.Remaining.Distinct().Count()!=saved.Remaining.Length||saved.Controlled.Distinct().Count()!=saved.Controlled.Length||
            saved.Controls.Any(x=>x is null)||saved.Controls.Select(x=>x.Manager).Distinct().Count()!=saved.Controls.Length||
            saved.Remaining.Concat(saved.Controlled).Any(x=>!carIds.Contains(x))||saved.Controls.Any(v=>!managerIds.Contains(v.Manager)||v.Reverser>2||!float.IsFinite(v.Advisory))||
            saved.Phase==1&&saved.Remaining.Length==0||saved.Phase==0&&saved.Remaining.Length!=0||
            !float.IsFinite(saved.Speed)||saved.Speed<0||!float.IsFinite(saved.ProductionInterval)||saved.ProductionInterval<0||
            saved.ProductionDue is double due&&(!double.IsFinite(due)||due<0||saved.ProductionInterval<=0)||
            saved.ProductionDue is null&&saved.ProductionInterval!=0||saved.Consumed<0||saved.NullProduction<0)
            throw new InvalidDataException("Invalid original Portal source continuation.");
        state=saved.State;phase=saved.Phase;remaining.Clear();remaining.AddRange(saved.Remaining);
        controlled.Clear();controlled.AddRange(saved.Controlled);controls.Clear();controls.AddRange(saved.Controls);
        speed=saved.Speed;productionInterval=saved.ProductionInterval;productionDue=saved.ProductionDue;
        consumed=saved.Consumed;nullProduction=saved.NullProduction;driverRecipe=saved.DriverRecipe?.Clone();
        legacyFilterMissing=saved.LegacyFilterMissing;
    }
}
