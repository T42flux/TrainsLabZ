using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private Dictionary<string,Dictionary<int,bool>> inProcessVehiclePfx83=new(StringComparer.Ordinal);
    private ulong inProcessVehiclePfxObserved83;
    private sealed record VehiclePfxCheckpoint83(ulong Observed,Dictionary<string,Dictionary<int,bool>> Overrides);

    public IReadOnlyDictionary<int,bool>? InProcessVehiclePfx83(string sourceKey)
        =>inProcessVehiclePfx83.GetValueOrDefault(sourceKey);

    internal void ObserveInProcessVehiclePfx83(IEnumerable<NativeScriptRouter.Delivery> deliveries)
    {
        var cars=(NativeServiceWorld?.NativeWorld?.Managers.SelectMany(m=>m.Members)??[])
            .Distinct().ToDictionary(car=>car.NativeIdentity);
        foreach(var delivery in deliveries.Where(d=>d.Sequence>inProcessVehiclePfxObserved83).OrderBy(d=>d.Sequence))
        {
            var message=delivery.Message;
            if(message.Major=="pfx"&&message.Source==message.Destination&&cars.TryGetValue(message.Source,out var car))
            {
                if(!Regex.IsMatch(message.Minor,@"^(?:[+-][0-9]+)+$"))
                    throw new InvalidDataException("Invalid original self PFX emitter switch packet.");
                var changes=Regex.Matches(message.Minor,@"([+-])([0-9]+)")
                    .Select(m=>(Enabled:m.Groups[1].Value=="+",Index:int.Parse(m.Groups[2].Value,System.Globalization.CultureInfo.InvariantCulture))).ToArray();
                if(changes.Any(change=>change.Index is <0 or >255))throw new InvalidDataException("PFX emitter index exceeds its bounded source table.");
                if(!inProcessVehiclePfx83.TryGetValue(car.SourceKey,out var state))
                    inProcessVehiclePfx83.Add(car.SourceKey,state=[]);
                foreach(var change in changes)state[change.Index]=change.Enabled;
            }
            inProcessVehiclePfxObserved83=delivery.Sequence;
        }
    }

    private void BindInProcessVehiclePfxCheckpoint83()
    {
        VehiclePfxCheckpoint83 Live()=>new(inProcessVehiclePfxObserved83,inProcessVehiclePfx83);
        VehiclePfxCheckpoint83 Capture()
        {
            if(NativeServiceWorld is{}world)
                foreach(string key in world.DirectReleasedRequestCars83())inProcessVehiclePfx83.Remove(key);
            return CompiledCheckpointValues83.Clone(Live());
        }
        BindCheckpointOwner83<VehiclePfxCheckpoint83,VehiclePfxCheckpoint83>("vehicle-pfx","source-vehicle-pfx83/1",
            Capture,saved=>
            {
                var context=ActiveInProcessRestoreContext83;
                var world=context?.Candidate??NativeServiceWorld??throw new InvalidOperationException("PFX restore has no candidate world.");
                var cars=context?.Document.Native is{}native
                    ?native.Vehicles.Select(car=>car.Id).ToHashSet(StringComparer.Ordinal)
                    :(world.NativeWorld?.Managers.SelectMany(m=>m.Members).Select(c=>c.SourceKey)??[]).ToHashSet(StringComparer.Ordinal);
                var actualCars=world.Trains.SelectMany(t=>t.Vehicles).Concat(world.ActiveCloneManagers.SelectMany(c=>c.Members))
                    .Select(c=>c.SourceKey).ToHashSet(StringComparer.Ordinal);
                var router=context?.Document.Native?.World.SourceScriptRouter??(context is null?world.SourcePostedRouter?.Capture():null)
                    ??throw new InvalidDataException("PFX restore requires its actual saved router ledger.");
                if(saved.Overrides is null||saved.Overrides.Count>8192||saved.Overrides.Any(row=>!cars.Contains(row.Key)||
                    !actualCars.Contains(row.Key)||row.Value is null||row.Value.Count>256||row.Value.Keys.Any(index=>index is <0 or >255))||
                    saved.Observed>router.Sequence||saved.Observed<router.Acknowledged)
                    throw new InvalidDataException("PFX continuation has an invalid source vehicle/emitter owner.");
                return CompiledCheckpointValues83.Clone(saved);
            },Live,saved=>{inProcessVehiclePfxObserved83=saved.Observed;inProcessVehiclePfx83=saved.Overrides;});
    }
}
