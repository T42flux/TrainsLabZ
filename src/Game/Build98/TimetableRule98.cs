using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

public sealed record ScheduleMonitorOwner98(int SourceConsist, uint Locomotive, bool Split, bool CleanupObserved = false);

internal static class TimetableRule98
{
    internal const string Asset = "-3:10185:0", Class = "ScheduleRule";
    internal const string Schedule = "schedulerule.schedule", Current = "schedulerule.currentscheduleitem", Train = "schedulerule.trainname";

    internal static JsonElement Fresh() => JsonSerializer.SerializeToElement(new Dictionary<string,object>
    {
        ["scenariobehavior.stateflags"] = new[] { 1 }, [Schedule] = new JsonObject(), [Current] = new[] { 0 }, [Train] = ""
    });

    internal static InProcessTrainTimetableItem83[] ReadItems(JsonElement properties) => properties.GetProperty(Schedule)
        .EnumerateObject().Where(row => !row.Name.StartsWith("__",StringComparison.Ordinal)).Select(property =>
        {
            var row = property.Value;
            return new InProcessTrainTimetableItem83
            {
                Mode = Math.Max(1,(int)CompiledSessionProperties83.Number(row,"mode")),
                CommandKuid = row.TryGetProperty("command",out var command) && command.ValueKind is JsonValueKind.Object or JsonValueKind.String
                    ? CompiledSessionProperties83.Scalar(command) : null,
                DestinationName = CompiledSessionProperties83.Text(row,"destinationname"),
                TrackName = CompiledSessionProperties83.Text(row,"trackname"),
                ArrivalTime = (float)CompiledSessionProperties83.Number(row,"arrivaltime"),
                DepartureTime = (float)CompiledSessionProperties83.Number(row,"departuretime"),
                MsgLateSent = CompiledSessionProperties83.Flag(row,"msglatesent"),
                MsgEarlySent = CompiledSessionProperties83.Flag(row,"msgearlysent"),
                ArrivedAtDestination = CompiledSessionProperties83.Flag(row,"arrivedatdestination"),
                ArrivedLate = CompiledSessionProperties83.Flag(row,"arrivedlate"),
                DepartEarly = CompiledSessionProperties83.Flag(row,"departearly"),
                ArriveEarly = CompiledSessionProperties83.Flag(row,"arriveearly")
            };
        }).ToArray();

    internal static JsonObject NewRow(int mode, string destination) => new()
    {
        ["mode"] = new JsonArray(mode), ["command"] = null, ["destinationname"] = destination, ["trackname"] = "None",
        ["arrivaltime"] = new JsonArray(JsonValue.Create(BitConverter.UInt32BitsToSingle(0x3f6aaaab))),
        ["departuretime"] = new JsonArray(JsonValue.Create(BitConverter.UInt32BitsToSingle(0x3f6ad82e))),
        ["msglatesent"] = new JsonArray(0), ["msgearlysent"] = new JsonArray(0), ["arrivedatdestination"] = new JsonArray(0),
        ["arrivedlate"] = new JsonArray(0), ["departearly"] = new JsonArray(0), ["arriveearly"] = new JsonArray(0)
    };

    internal static float Difference(float now,float target)
    {
        float difference = now - target;
        return difference >= .5f ? difference - 1f : difference;
    }
}

public sealed partial class GslHost
{
    private static string TimetableKey98(string session,int index) => "session:" + session + ":rule:" + index.ToString(CultureInfo.InvariantCulture);

    private CompiledSessionEffectResult83 BeginTimetableRule98(CompiledSessionEffectRequest83 request)
    {
        var rows = TimetableRule98.ReadItems(request.Properties);
        int index = (int)CompiledSessionProperties83.Number(request.Properties,TimetableRule98.Current);
        string name = CompiledSessionProperties83.Text(request.Properties,TimetableRule98.Train);
        if (name.Length == 0 || index < 0 || index >= rows.Length) return new(true,RemainsActive:true);
        var manager = ConditionManagers83().FirstOrDefault(row => row.Members.Any(car => car.Spec.Powered && car.Name == name));
        if (manager is null) return new(true,RemainsActive:true);
        var locomotive = manager.Members.First(car => car.Spec.Powered && car.Name == name);
        uint managerId = ConditionManagerIdentity83(manager);
        string owner = TimetableKey98(request.SessionId,request.RuleIndex);
        uint actor = AdmitDirectRuleActor83(request.SessionId,request.RuleIndex,TimetableRule98.Class);
        // Pause and resume change the monitor's shared running flag. If a new
        // invocation targets the same Train, its SetTrainTimetable call would
        // reject the duplicate, leaving the previously waiting monitor alive.
        foreach (var waiting in directTrainTimetables83.Values.Where(table => table.SourceOwnerKey == owner))
            waiting.StopPending98 = false;
        if (GetInProcessTrainTimetable83(managerId)?.SourceOwnerKey == owner) return new(true,RemainsActive:true);
        var table = new InProcessTrainTimetable83
        {
            SourceOwnerKey = owner, SourceVehicle = locomotive.SourceKey, Manager = managerId,
            Schedule = rows, CurrentIndex = index
        };
        if (TimetableDestination98(rows[index]) == 0) return new(true,RemainsActive:true);
        SetInProcessTrainTimetable83(table);
        PostTimetable98(actor,actor,"TrainTimetable","Tick",1000);
        return new(true,RemainsActive:true);
    }

    private void RetireTimetableRule98(string session,int index)
    {
        string key = TimetableKey98(session,index);
        foreach (var table in directTrainTimetables83.Values.Where(table => table.SourceOwnerKey == key))
            table.StopPending98 = true;
    }

    private bool TimetableLocomotiveRetained98(InProcessTrainTimetable83 table) =>
        ConditionManagers83().Any(row => ConditionManagerIdentity83(row) == table.Manager &&
            row.Members.Any(car => car.SourceKey == table.SourceVehicle));

    private InProcessTrainTimetable83 CaptureTimetableOwner98(InProcessTrainTimetable83 table)
    {
        if (!IsAuthoredTimetable98(table) || TimetableLocomotiveRetained98(table)) return table;
        return table.CaptureRetainedOwner98();
    }

    private bool IsAuthoredTimetable98(InProcessTrainTimetable83 table) =>
        directRuleActors83.TryGetValue(table.SourceOwnerKey,out var actor) && actor.ClassName == TimetableRule98.Class;

    private void RestoreTimetableMonitorOwner98(InProcessTrainTimetable83 table,
        SnapshotNativeContinuation? native,IReadOnlySet<uint> managers,bool authored)
    {
        if (table.RetainedOwner98 is not { } retained)
        {
            var (car, manager) = RequestRestoreCar83(table.SourceVehicle);
            if (!managers.Contains(table.Manager) || manager != table.Manager)
                throw new InvalidDataException("Saved timetable locomotive is not on its captured Train.");
            if (native is null)
            {
                var live = RequestRestoreWorld83().ResolveNativePriorityManager(manager);
                table.MonitorOwner98 = new(live.Train.ConsistIndex,car.NativeIdentity,live.Clone is not null);
                return;
            }
            var clone = native.Clones.SingleOrDefault(row => row.ManagerIdentity == manager);
            int source = clone?.SourceConsistIndex ?? native.Trains.Single(row => row.NativeIdentity == manager).ConsistIndex;
            uint identity = native.Vehicles.Single(row => row.Id == table.SourceVehicle).NativeIdentity;
            table.MonitorOwner98 = new(source,identity,clone is not null);
            return;
        }

        if (!authored || retained.SourceConsist < 0 || retained.Locomotive is 0 or uint.MaxValue ||
            retained.Locomotive == table.Manager)
            throw new InvalidDataException("Saved logical timetable monitor has invalid source identities.");
        if (native is null)
        {
            // The in-process rollback path has no detached document. Compare
            // against the already admitted, pre-transaction monitor instead.
            if (!directTrainTimetables83.TryGetValue(table.Manager,out var prior) ||
                prior.SourceOwnerKey != table.SourceOwnerKey || prior.SourceVehicle != table.SourceVehicle ||
                prior.MonitorOwner98 != retained)
                throw new InvalidDataException("The live rollback has no matching retained timetable monitor.");
            table.MonitorOwner98 = retained;
            return;
        }

        if (!native.Vehicles.Any(row => row.Id == table.SourceVehicle && row.NativeIdentity == retained.Locomotive))
            throw new InvalidDataException("The retained timetable lost its original locomotive identity.");
        var root = native.Trains.SingleOrDefault(row => row.ConsistIndex == retained.SourceConsist);
        bool trainMatches = root?.NativeIdentity == table.Manager;
        if (retained.Split && root is not null)
        {
            var clone = native.Clones.SingleOrDefault(row => row.ManagerIdentity == table.Manager);
            trainMatches = clone is not null ? clone.SourceConsistIndex == retained.SourceConsist :
                retained.CleanupObserved && !managers.Contains(table.Manager) && table.Manager > 0x4000u &&
                (ulong)table.Manager <= 0x4000UL + native.World.CloneIdentityBase &&
                !native.Trains.Any(row => row.NativeIdentity == table.Manager) &&
                !native.Vehicles.Any(row => row.NativeIdentity == table.Manager) &&
                !native.Signals.Any(row => row.Identity == table.Manager) &&
                !native.World.ObjectIdentities.ContainsValue(table.Manager);
        }
        if (!trainMatches)
            throw new InvalidDataException("The retained timetable lost its original logical Train identity.");
        table.MonitorOwner98 = retained;
    }

    private uint TimetableDestination98(InProcessTrainTimetableItem83 item)
    {
        if (item.Mode == 2)
        {
            string route;
            try { route = OriginalNamedTrackMark146(item.DestinationName); }
            catch (Exception error) when (error is InvalidDataException or KeyNotFoundException) { return 0; }
            if (NativeTriggerEvents is not { } triggers) return 0;
            triggers.FindWindowIdentities07(route, out uint identity);
            return identity;
        }
        if (NativeServiceWorld is not { } world) return 0;
        var industry = world.IndustrySource83?.Industries.FirstOrDefault(row => row.Name == item.DestinationName);
        if (industry is not null) return EnsureDirectIndustryActors83().GetValueOrDefault(industry.RecordOffset);
        var portal = world.PortalSource83?.Industries.FirstOrDefault(row => row.Name == item.DestinationName);
        return portal is null ? 0 : EnsureDirectPortalActors83().GetValueOrDefault(portal.RecordOffset);
    }

    private void ObserveTrainTimetableCleanup98(uint manager)
    {
        if (!directTrainTimetables83.TryGetValue(manager,out var table) ||
            !directRuleActors83.TryGetValue(table.SourceOwnerKey,out var actor) ||
            actor.ClassName != TimetableRule98.Class) return;

        // ScheduleMonitor exits its inner wait on synchronous Train/Cleanup.
        // It touches the originally captured Train, then re-enters the outer
        // loop without cancelling the Tick already queued by the inner wait.
        table.MonitorOwner98 = (table.MonitorOwner98 ?? throw new InvalidDataException("ScheduleMonitor has no captured Train owner."))
            with { CleanupObserved = true };
        PostTimetable98(actor.Identity,manager,"TrainTimetable","Touch");
        ContinueTimetableOuterWait98(actor.Identity,table);
    }

    private void ContinueTimetableOuterWait98(uint actor, InProcessTrainTimetable83 table)
    {
        if (!table.StopPending98 && table.Current is { } item && TimetableDestination98(item) != 0)
            PostTimetable98(actor,actor,"TrainTimetable","Tick",1000);
        else
            ClearInProcessTrainTimetable83(table.Manager,table.SourceOwnerKey);
    }

    private void ObserveTimetableRule98(CompiledRuleEvent83 packet)
    {
        bool timer = packet.Source == packet.Destination && (packet.Major,packet.Minor) is
            ("TrainTimetable","Tick") or ("Schedule","DepartureTimeExpire");
        bool contact = packet.Minor is "Enter" or "Leave" && packet.Major is "TrackMark" or "SceneryTrigger";
        if ((!timer && !contact) || directTrainTimetables83.Count == 0 || NativeServiceWorld is not { } world) return;
        foreach (var table in directTrainTimetables83.Values.ToArray())
        {
            if (table.Current is not { } item || !directRuleActors83.TryGetValue(table.SourceOwnerKey,out var actor) ||
                actor.ClassName != TimetableRule98.Class) continue;
            if (timer && packet.Destination != actor.Identity) continue;
            if (contact)
            {
                if (packet.Major == "TrackMark" && packet.Destination != table.Manager) continue;
                if (packet.Major == "SceneryTrigger" && table.MonitorOwner98?.Locomotive != packet.Destination) continue;
                if (packet.Source != TimetableDestination98(item)) continue;
                if (packet.Minor == "Leave") table.InScenery = Math.Max(0,table.InScenery - 1);
                else
                {
                    table.InScenery++;
                    item.ArrivedAtDestination = true;
                    if (TimetableRule98.Difference(world.WorldSettings.TimeFraction,item.ArrivalTime) < 0)
                    {
                        item.ArriveEarly = true;
                        if (!item.MsgEarlySent) PostTimetable98(actor.Identity,table.Manager,"TrainTimetable","Early-Arrival");
                        item.MsgEarlySent = true;
                    }
                }
                PostTimetable98(actor.Identity,table.Manager,"TrainTimetable","Touch",100);
                continue;
            }
            if (packet.Major == "Schedule")
            {
                table.CurrentIndex++;
                if (table.CurrentIndex == table.Schedule.Length)
                {
                    table.CurrentIndex = 0;
                    table.Complete = true;
                    PostTimetable98(actor.Identity,table.Manager,"TrainTimetable","Touch",100);
                }
                PostTimetable98(actor.Identity,table.Manager,"TrainTimetable","Touch");
                ContinueTimetableOuterWait98(actor.Identity,table);
                continue;
            }
            AdvanceTimetableMinute98(actor.Identity,table,item,world.WorldSettings.TimeFraction);
        }
    }

    private void AdvanceTimetableMinute98(uint actor,InProcessTrainTimetable83 table,InProcessTrainTimetableItem83 item,float now)
    {
        void Notify(string message)
        {
            PostTimetable98(actor,table.Manager,"TrainTimetable",message);
            PostTimetable98(actor,table.Manager,"TrainTimetable","Touch",100);
        }
        if (TimetableRule98.Difference(now,item.ArrivalTime) >= 0)
        {
            if (!item.ArrivedAtDestination && !item.MsgLateSent) { item.MsgLateSent = true; Notify("Late"); }
            if (item.ArrivedAtDestination)
            {
                if (item.MsgLateSent && !item.ArrivedLate) { item.ArrivedLate = true; Notify("Late-Arrival"); }
                if (TimetableRule98.Difference(now,item.DepartureTime) >= 0)
                {
                    if (table.InScenery == 0 && !item.DepartOnTime && !item.DepartEarly)
                    {
                        item.DepartOnTime = true;
                        Notify("Ontime-Departure");
                    }
                    table.InScenery = 0;
                    PostTimetable98(actor,actor,"Schedule","DepartureTimeExpire");
                    return;
                }
                if (table.InScenery == 0 && !item.DepartEarly) { item.DepartEarly = true; Notify("Early-Departure"); }
            }
        }
        PostTimetable98(actor,actor,"TrainTimetable","Tick",1000);
    }

    private void PostTimetable98(uint actor,uint destination,string major,string minor,uint milliseconds=0)
    {
        if (NativePostedRouter?.Post(actor,destination,major,minor,milliseconds) != true)
            throw new InvalidOperationException("The timetable message could not be queued: " + major + "/" + minor);
    }
}
