using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private static object QuickDriveTrainObservation(GslTrainFeed train)
    {
        var row=new Dictionary<string,object?>
        {
            ["id"]=train.Id,["name"]=train.Name,["speed"]=train.Speed,["horn"]=train.Horn,["driver"]=train.Driver,
            ["vehicles"]=train.Vehicles.Select(vehicle=>
            {
                var car=new Dictionary<string,object?>{["key"]=vehicle.Key,["name"]=vehicle.Name,["kuid"]=vehicle.Kuid,
                    ["e"]=vehicle.Edge,["t"]=vehicle.T,["dir"]=vehicle.Dir,["len"]=vehicle.Length};
                if(!vehicle.RailAvailable)car["railAvailable"]=false;
                return car;
            }).ToArray(),
        };
        // Wire slots may shift when an application train is appended ahead of
        // active clones. Retain canonical native identities through this feed
        // too; a legacy absence remains an absent property, never JSON null.
        if(train.NativeIdentity is uint identity)row["nativeIdentity"]=identity;
        if(train.NativeLive is bool live)row["nativeLive"]=live;
        // update_trains treats missing observations as genuinely unavailable.
        // Keep the same current native limit owners as the ordinary frame;
        // paused QuickDrive operations need not generate a new timed frame.
        if(train.NativeLimit is float limit)
        {
            if(!float.IsFinite(limit))throw new InvalidOperationException("Native manager speed limit is not finite");
            row["nativeLimit"]=limit;
        }
        if(train.NativeAdvisory is float advisory)
        {
            if(!float.IsFinite(advisory))throw new InvalidOperationException("Native manager advisory limit is not finite");
            row["nativeAdvisory"]=advisory;
        }
        return row;
    }

    /// <summary>Run the unchanged compiled ConsistDataHandler selector over
    /// native-query asset order and the actual engine's current assignments.</summary>
    public string? FindUnusedQuickDriveDriver(IEnumerable<string> assigned)
    {
        if(!Available)throw new InvalidOperationException("The compiled driver selector is unavailable.");
        string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="quickdrive-driver",module=2,assigned=assigned.ToArray()}),"QuickDrive driver query",10);
        using var doc=JsonDocument.Parse(reply);var root=doc.RootElement;
        if(!root.TryGetProperty("ok",out var ok)||!ok.GetBoolean())
            throw new InvalidDataException("QuickDrive driver query refused: "+root);
        return root.GetProperty("kuid").GetString();
    }

    public void PostQuickDriveCreated(int trainId,IGslStateSource source)
    {
        if(!Available)throw new InvalidOperationException("The compiled message router is unavailable.");
        // This reconciles objects only. It does not run a second VM frame,
        // advance a clock, or overwrite the in-flight frame's request identity.
        var trains=source.GslTrains.Select(QuickDriveTrainObservation);
        string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="quickdrive-created",train=trainId,trains}),"QuickDrive created message",10);
        using var doc=JsonDocument.Parse(reply);
        if(!doc.RootElement.TryGetProperty("ok",out var ok)||!ok.GetBoolean())
            throw new InvalidDataException("QuickDrive creation notification refused: "+doc.RootElement);
    }

    public void PostQuickDriveDeleted(int originalTrainId,string? createdDriverKuid,
        IGslStateSource source,bool postNotification=true,string? createdDriverIdentityKey=null)
    {
        if(!Available)throw new InvalidOperationException("The compiled message router is unavailable.");
        var trains=source.GslTrains.Select(QuickDriveTrainObservation);
        string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="quickdrive-deleted",
            train=originalTrainId,createdDriverKuid,createdDriverIdentityKey,postNotification,trains}),"QuickDrive deleted message",10);
        using var doc=JsonDocument.Parse(reply);
        if(!doc.RootElement.TryGetProperty("ok",out var ok)||!ok.GetBoolean())
            throw new InvalidDataException("QuickDrive deletion notification refused: "+doc.RootElement);
    }

    public long PostQuickDriveOperationsComplete()
    {
        if(!Available)throw new InvalidOperationException("The compiled browser close method is unavailable.");
        string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="quickdrive-close"}),"QuickDrive browser close",10);
        using var doc=JsonDocument.Parse(reply);
        if(!doc.RootElement.TryGetProperty("ok",out var ok)||!ok.GetBoolean())
            throw new InvalidDataException("QuickDrive browser close refused: "+doc.RootElement);
        return doc.RootElement.GetProperty("token").GetInt64();
    }

    public bool IsQuickDriveOperationsCompleteDelivered(long token)
    {
        if(!Available)throw new InvalidOperationException("The compiled message router is unavailable.");
        string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="quickdrive-completion",token}),"QuickDrive completion query",10);
        using var doc=JsonDocument.Parse(reply);
        if(!doc.RootElement.TryGetProperty("ok",out var ok)||!ok.GetBoolean())
            throw new InvalidDataException("QuickDrive completion query refused: "+doc.RootElement);
        return doc.RootElement.GetProperty("delivered").GetBoolean();
    }
}
