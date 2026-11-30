using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private DriverAssignment? FindQuickDriveDriver()
    {
        if(_scene is null||_sim is null)throw new InvalidOperationException("No current driver world.");
        // An earlier source frame can still be creating DriverCharacters.
        // Complete that boundary before taking the assigned-asset snapshot;
        // servicing its callbacks inside the selector request is too late.
        if(_gslHost is {Available:true} pending&&
            !pending.SynchronizeFrame(_clock,_gslState,out string? pendingError))
            throw new InvalidOperationException(pendingError??"Driver setup has not completed its current frame.");
        var bytes=File.ReadAllBytes(Path.Combine(_scene.Assets.AssetsDir,"catalog","quickdrive_driver_assets.json"));
        if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals("0eef4bf1e8e4e617d3aa60b11819ff6618b028bd53fb4c0e5ced4c2d8ddd40de",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Original driver query metadata changed.");
        using var doc=JsonDocument.Parse(bytes);
        var definitions=doc.RootElement.GetProperty("drivers").EnumerateArray().Select(row=>new DriverAssignment {
            Kuid=row.GetProperty("kuid").GetString()!,Name=row.GetProperty("name").GetString()!,
            Portrait=row.GetProperty("portrait").GetString()!}).ToArray();
        var assigned=(_options.Vm
            ?_sim.NativeDrivers.Drivers.Where(d=>d.SourceVmOwned)
            :_sim.NativeDrivers.Drivers).Select(d=>d.Kuid).Distinct(StringComparer.Ordinal).ToArray();
        var expected=definitions.FirstOrDefault(d=>!assigned.Contains(d.Kuid));
        if(_options.Vm&&_gslHost is not {Available:true})
            throw new InvalidOperationException("Driver setup is unavailable. Try again when the session is ready.");
        if(_gslHost is {Available:true} host)
        {
            string? actual=host.FindUnusedQuickDriveDriver(assigned);
            if(actual!=expected?.Kuid)throw new InvalidDataException("Compiled and native-ordered driver selection disagree.");
        }
        // With scripting disabled, this is the direct port of the same
        // recovered source loop over the same original query order.
        return expected;
    }

    private void CompleteQuickDriveDriverCreation(Train train,DriverAssignment? definition)
    {
        if(_sim is null)return;
        if(_options.Vm&&_gslHost is not {Available:true})
            throw new InvalidOperationException("The placement notification receiver became unavailable.");
        if(_gslHost is {Available:true} host)host.PostQuickDriveCreated(_sim.Trains.IndexOf(train),_gslState);
        var loco=train.Vehicles.FirstOrDefault(c=>c.Spec.Powered);
        if(definition is null||loco is null)return;
        // Original CreateNewConsist posts its .5-second notification, then
        // assigns immediately; the message delay is not an assignment delay.
        if(_gslHost is {Available:true} creator)
        {
            if(!creator.CreateDriver(definition.Kuid,out var actor,out string? error))
                throw new InvalidOperationException(error??"The source driver constructor refused the placement driver.");
            // World.AddDriverCharacter creates a fresh actor even if an older
            // unassigned actor uses this asset. Keep that exact instance as
            // m_newDriver, and let the source SetLocation own both projections.
            AssignDriver(train,actor!);
            if(!ReferenceEquals(train.Driver,actor)||actor!.VehicleKey!=loco.SourceKey)
            {
                if(!creator.SetDriverLocation(actor!,loco.SourceKey,out error))
                    throw new InvalidOperationException(error??"The source driver could not enter the new locomotive.");
            }
        }
        else AssignDriver(train,definition);
        // Publish the completed SetLocation immediately, including while
        // paused. The retained creation token prevents a second message.
        if(_gslHost is {Available:true} synced) synced.PostQuickDriveCreated(_sim.Trains.IndexOf(train),_gslState);
    }
}
