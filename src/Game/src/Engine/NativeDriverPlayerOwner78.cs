using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Offline module client/DriverCharacter string-property owner. Source
/// 143118 initializes an empty remote-client tree and interns 7493d0's name;
/// without a network login that producer returns the literal @localhost.
/// 1449fc enumerates that local name, then remote clients; 680590 appends None.
/// This port has no network client producer. The property lives on the canonical
/// driver instance, independently of its asset, location and queue.</summary>
public sealed class NativeDriverPlayerOwner78(NativeDriverAssignmentOwner drivers)
{
    public const string LocalPlayer="@localhost";
    // DriverSetupRule::CreateDriversNow explicitly assigns this source owner
    // for OWNER_AI. It is an actor property, outside the client menu roster.
    public const string AiPlayer98="$AI";
    public static void ValidateOwner(string? owner)
    {
        if(owner is not (null or "" or LocalPlayer or AiPlayer98))
            throw new InvalidDataException("Driver player is not an offline client or the original AI owner.");
    }
    public object Apply(JsonElement args)
    {
        if(args.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Driver player arguments must be an object.");
        string key=args.GetProperty("driver").GetString()??"";
        var driver=drivers.Drivers.SingleOrDefault(d=>d.IdentityKey==key)
            ??throw new InvalidDataException("Driver player receiver is not a current canonical driver instance.");
        if(!driver.SourceVmOwned||!args.GetProperty("sourceVmOwned").GetBoolean())
            throw new InvalidDataException("Driver player receiver is not an admitted source actor.");
        var encoded=args.GetProperty("scriptIdentity");
        uint? identity=encoded.ValueKind==JsonValueKind.Null?null:encoded.GetUInt32();
        if(identity!=driver.NativeScriptIdentity||identity is 0 or uint.MaxValue)
            throw new InvalidDataException("Driver player receiver script identity differs from the canonical actor.");
        ValidateOwner(driver.OwnerPlayer);
        string action=args.GetProperty("action").GetString()??"";
        bool changed=false;
        if(action=="set")
        {
            var player=args.GetProperty("player");
            if(player.ValueKind!=JsonValueKind.String)throw new InvalidDataException("Driver player must be a source string.");
            string value=player.GetString()!;ValidateOwner(value);
            changed=!string.Equals(driver.OwnerPlayer??"",value,StringComparison.Ordinal);
            driver.OwnerPlayer=value;
        }
        else if(action=="validate")
        {
            bool present=args.GetProperty("propertyPresent").GetBoolean();
            string? candidate=null;
            if(present)
            {
                var player=args.GetProperty("player");
                if(player.ValueKind!=JsonValueKind.String)throw new InvalidDataException("Saved player property must be a source string.");
                candidate=player.GetString();ValidateOwner(candidate);
            }
            if(candidate!=driver.OwnerPlayer)throw new InvalidDataException("Saved player property differs from its canonical engine candidate.");
        }
        else if(action!="observe")throw new InvalidDataException("Unknown driver player operation.");
        return new {ownerPlayer=driver.OwnerPlayer,changed,items=new[]{
            new{id=LocalPlayer,label=LocalPlayer,selected=driver.OwnerPlayer==LocalPlayer},
            new{id="",label="<none>",selected=string.IsNullOrEmpty(driver.OwnerPlayer)}}};
    }

    /// <summary>Join the optional VM property to the saved engine driver before
    /// the candidate is published. Historical graphs retain their absent field.</summary>
    public static void ValidateCheckpoint(IReadOnlyDictionary<string,DriverAssignment> drivers,string? checkpoint)
    {
        foreach(var d in drivers.Values)
        {
            ValidateOwner(d.OwnerPlayer);
            if(d.OwnerPlayer is not null&&!d.SourceVmOwned)
                throw new InvalidDataException("Saved player property has no source driver owner.");
        }
        if(string.IsNullOrEmpty(checkpoint))
        {
            if(drivers.Values.Any(d=>d.OwnerPlayer is not null))throw new InvalidDataException("Saved driver player requires its actual VM property graph.");
            return;
        }
        using var document=JsonDocument.Parse(checkpoint);var root=document.RootElement;
        if(root.TryGetProperty("schema",out var schema)&&schema.GetString()==InProcessCheckpoint83.Schema)
        {
            var compiled=InProcessCheckpoint83.ReadVerifiedDocument(checkpoint);
            if(!compiled.Sections.TryGetValue("driver-players",out var section)||section.Schema!="trainzlab-driver-players/1")
                throw new InvalidDataException("Compiled checkpoint has no typed driver-player owner.");
            var players=JsonSerializer.Deserialize<InProcessDriverPlayerState83[]>(section.State.GetRawText(),
                new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Compiled driver-player state is null.");
            ValidateCompiledCheckpoint(drivers,players);return;
        }
        var nodes=root.GetProperty("nodes");
        JsonElement Node(JsonElement value)
        {
            if(value.ValueKind!=JsonValueKind.Object||!value.TryGetProperty("ref",out var index)||
               !index.TryGetInt32(out int i)||i<0||i>=nodes.GetArrayLength())throw new InvalidDataException("Invalid saved player graph reference.");
            return nodes[i];
        }
        JsonElement? Value(JsonElement value,string key)
        {
            var node=Node(value);
            if(node.GetProperty("type").GetString()!="dict")throw new InvalidDataException("Saved player field is not a dictionary.");
            JsonElement? result=null;
            foreach(var pair in node.GetProperty("items").EnumerateArray())
                if(pair[0].ValueKind==JsonValueKind.String&&pair[0].GetString()==key)
                {if(result is not null)throw new InvalidDataException("Duplicate saved player field.");result=pair[1];}
            return result;
        }
        var host=Value(root.GetProperty("root"),"host")??throw new InvalidDataException("Saved player graph has no host roots.");
        var registry=Value(host,"driver_objs");var found=new HashSet<string>(StringComparer.Ordinal);
        if(registry is {} encoded)
        foreach(var pair in Node(encoded).GetProperty("items").EnumerateArray())
        {
            string hostKey=pair[0].GetString()??"";var actor=Node(pair[1]);
            if(actor.GetProperty("type").GetString()!="GSObject")throw new InvalidDataException("Saved player receiver is not a GSObject.");
            var data=actor.GetProperty("fields").GetProperty("data");var value=Value(data,"owner_player");
            string? key=hostKey.StartsWith("driver:",StringComparison.Ordinal)?hostKey[7..]:null;
            drivers.TryGetValue(key??"",out var driver);
            if(value is null&&driver?.OwnerPlayer is null)continue;
            if(driver is null||!driver.SourceVmOwned||Value(data,"source_vm_owner") is not {} owned||owned.ValueKind!=JsonValueKind.True||
               Value(data,"host_key")?.GetString()!=hostKey||Value(data,"removed") is {} removed&&removed.ValueKind==JsonValueKind.True||
               !found.Add(driver.IdentityKey))throw new InvalidDataException("Saved player property has no unique canonical source driver.");
            if(value is not {} owner||owner.ValueKind!=JsonValueKind.String||driver.OwnerPlayer is null||owner.GetString()!=driver.OwnerPlayer)
                throw new InvalidDataException("Saved driver player differs from its canonical engine property.");
            ValidateOwner(owner.GetString());
        }
        if(drivers.Values.Any(d=>d.OwnerPlayer is not null&&!found.Contains(d.IdentityKey)))
            throw new InvalidDataException("Saved engine player property has no reciprocal source VM field.");
    }

    public static InProcessDriverPlayerState83[] CaptureCompiledCheckpoint(IEnumerable<DriverAssignment> drivers)
        =>drivers.Select(d=>new InProcessDriverPlayerState83(d.IdentityKey,d.Kuid,d.SourceVmOwned,
            d.NativeScriptIdentity,d.OwnerPlayer,d.VehicleKey)).ToArray();

    /// <summary>The canonical engine driver pool remains the property owner. The
    /// direct checkpoint carries its reciprocal identity ledger, never a second
    /// driver/player object or an interpreter-shaped placeholder.</summary>
    public static void ValidateCompiledCheckpoint(IReadOnlyDictionary<string,DriverAssignment> drivers,
        IReadOnlyList<InProcessDriverPlayerState83> players)
    {
        ArgumentNullException.ThrowIfNull(drivers);ArgumentNullException.ThrowIfNull(players);
        if(players.Count>65536)throw new InvalidDataException("Driver-player checkpoint exceeds its bounds.");
        var rows=new Dictionary<string,InProcessDriverPlayerState83>(StringComparer.Ordinal);
        foreach(var row in players)
        {
            if(row is null||string.IsNullOrWhiteSpace(row.Key)||string.IsNullOrWhiteSpace(row.Kuid)||
                !rows.TryAdd(row.Key,row)||row.ScriptIdentity is 0 or uint.MaxValue||
                row.ScriptIdentity is not null&&!row.SourceOwned)
                throw new InvalidDataException("Compiled driver-player identity is invalid or duplicated.");
            ValidateOwner(row.OwnerPlayer);
            if(row.OwnerPlayer is not null&&!row.SourceOwned)
                throw new InvalidDataException("Compiled player property has no admitted driver owner.");
            if(!drivers.TryGetValue(row.Key,out var canonical))
            {
                if(row.OwnerPlayer is not null)throw new InvalidDataException("Compiled player property has no canonical engine driver.");
                continue; // retired/unassigned source actors without a player retain the legacy absence law
            }
            if(canonical.IdentityKey!=row.Key||canonical.Kuid!=row.Kuid||canonical.SourceVmOwned!=row.SourceOwned||
                canonical.NativeScriptIdentity!=row.ScriptIdentity||canonical.OwnerPlayer!=row.OwnerPlayer||canonical.VehicleKey!=row.VehicleKey)
                throw new InvalidDataException("Compiled driver-player property differs from its canonical engine owner.");
        }
        foreach(var driver in drivers.Values)
        {
            ValidateOwner(driver.OwnerPlayer);
            if(driver.OwnerPlayer is not null&&(!driver.SourceVmOwned||!rows.ContainsKey(driver.IdentityKey)))
                throw new InvalidDataException("Saved engine player property has no reciprocal compiled driver ledger.");
        }
    }
}

public sealed record InProcessDriverPlayerState83(string Key,string Kuid,bool SourceOwned,
    uint? ScriptIdentity,string? OwnerPlayer,string? VehicleKey);
