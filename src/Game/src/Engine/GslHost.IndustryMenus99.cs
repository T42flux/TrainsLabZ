using System.Text.Json;
namespace TrainzLab.Engine;
public sealed partial class GslHost
{
    // Original NavigateTo/DriveTo AddCommandMenuItem: the current Industry list,
    // each actor's AppendDriverDestinations, source names/properties, then
    // native SubdivideItems order and grouping.
    internal object BuildIndustryMenu99(JsonElement request)
    {
        string kuid=request.GetProperty("kuid").GetString()??"";
        string key=kuid switch{"-3:10058"=>"driver_command_navigate_to","-3:11058"=>"driver_command_drive_to",
            _=>throw new InvalidDataException("Industry menu request is not a Navigate To/Drive To source command.")};
        var world=NativeServiceWorld??throw new InvalidOperationException("Industry menu has no current native world.");
        var driver=DriverInProcess83(request);
        // Source returns before building the menu when its driver has no train.
        if(driver.VehicleKey is not{}vehicle||!world.TryCurrentQuickDriveVehicle(vehicle,out _,out _))return new{items=Array.Empty<object>()};
        var source=world.IndustrySource83??throw new InvalidOperationException("Industry menu has no bound source definitions.");
        var portals=world.PortalSource83??throw new InvalidOperationException("Industry menu has no bound portal definitions.");
        var industries=source.Industries.Concat(portals.Industries).ToArray();
        if(industries.Length==0)return new{items=Array.Empty<object>()};
        var rows=new List<SourceMenuItem98<object>>();
        foreach(var owner in industries)
        {
            if(owner.Name.Length==0||owner.Name.StartsWith(".",StringComparison.Ordinal))continue;
            var names = IndustryDriverDestinations99(owner);
            if (names is null)
            {
                rows.Add(new(owner.Name, new { label = owner.Name, available = false }));
                continue;
            }
            if(names.Length==0)rows.Add(new(owner.Name,new{label=owner.Name,properties=new{industryName=owner.Name,trackName=""}}));
            else
            {
                object[] tracks=names.Select(track=>(object)new{label=track.Label,properties=new{industryName=owner.Name,trackName=track.Track}}).ToArray();
                string label=owner.Name+" >";rows.Add(new(label,new{label,items=tracks},true));
            }
        }
        static object Encode(SourceMenuItem98<object> row) =>
            row.Group is { } group ? new {label=row.Text,items=group.Select(Encode).ToArray()} : row.Value;
        object[] ordered=SourceMenuSubdivision98.Apply(rows).Select(Encode).ToArray();
        return new{items=new object[]{new{label=CommandStringInProcess83(kuid,key)+" >",items=ordered}}};
    }
    private static IndustryDestination922[]? IndustryDestinationPolicies99(NativeIndustrySource83.Industry owner)
        => owner.NorthbayLogDeck98 ? [new("log_pickup", NorthbayLogDeck98.Track)]
            : IndustryPolicies922.DestinationsOrNull(owner.ClassName);

    private static (string Label,string Track)[]? IndustryDriverDestinations99(NativeIndustrySource83.Industry owner)
    {
        if (owner.NorthbayFixedDestinations98 is { } fixedSource) return fixedSource;
        var destinations = IndustryDestinationPolicies99(owner);
        if (destinations is not null) return BindIndustryDestinations99(owner.HasTrack, owner.Config, destinations);
        if (owner.RuntimeUnavailable98 is not null) return null;
        throw new InvalidDataException("No original industry destination policy for " + owner.ClassName);
    }

    internal static (string Label,string Track)[] IndustryDriverDestinations99(string className,Func<string,bool> hasTrack,JsonElement config)
        => BindIndustryDestinations99(hasTrack,config,IndustryPolicies922.Destinations(className));

    private static (string Label,string Track)[] BindIndustryDestinations99(Func<string,bool> hasTrack,
        JsonElement config,IndustryDestination922[] destinations)
    {
        // Executed-source factories: original MultipleIndustryNew and PowerStation
        // each append exactly one localized label paired with this authored spec.
        // PortalTunnel inherits the base Industry empty destination list; the
        // command's original fallback exposes the placed industry name itself.
        if(destinations.Length==0)return [];
        var strings=config.GetProperty("string-table");
        return destinations.Select(item=>
        {
            if(!hasTrack(item.Track))throw new InvalidDataException("Industry destination factory differs from its original fixed-track owner.");
            var text=strings.EnumerateObject().Single(p=>p.Name.Equals(item.StringKey,StringComparison.OrdinalIgnoreCase)).Value.GetString();
            if(string.IsNullOrEmpty(text))throw new InvalidDataException("Industry destination has no original localized name.");
            return(text,item.Track);
        }).ToArray();
    }
}
