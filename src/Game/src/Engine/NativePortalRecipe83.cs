using System.Text.Json;

namespace TrainzLab.Engine;

// Original ConsistHelperInfo/VehicleDescriptor/LoadHelperInfo Soup names and order.
// This is a recipe, not a saved manager, a live vehicle or a replacement mover.
internal sealed record NativePortalLoad83(string Queue,string? Product,int Amount);
internal sealed record NativePortalVehicle83(string Kuid,string RunningNumber,bool Facing,int Number,NativePortalLoad83[] Loads);
internal sealed record NativePortalRecipe83(JsonElement Soup,NativePortalVehicle83[] Vehicles)
{
    private static JsonElement? Field(JsonElement soup,string name)
    {
        if(soup.ValueKind!=JsonValueKind.Object)return null;
        foreach(var property in soup.EnumerateObject())if(property.Name.Equals(name,StringComparison.OrdinalIgnoreCase))return property.Value;
        return null;
    }
    private static JsonElement Scalar(JsonElement value)=>value.ValueKind==JsonValueKind.Array?value[0]:value;
    internal static int Integer(JsonElement soup,string key,int fallback=0)
        =>Field(soup,key) is{} v?Scalar(v).ValueKind==JsonValueKind.True?1:Scalar(v).ValueKind==JsonValueKind.False?0:Scalar(v).GetInt32():fallback;
    internal static string Text(JsonElement soup,string key,string fallback="")
        =>Field(soup,key) is{} v?Scalar(v).GetString()??fallback:fallback;
    internal static string? Kuid(JsonElement soup,string key)
    {
        if(Field(soup,key) is not{} value||value.ValueKind==JsonValueKind.Null)return null;
        if(value.ValueKind==JsonValueKind.Object)value=Field(value,"kuid")??throw new InvalidDataException("Original KUID Soup lacks its kuid tag.");
        string? result=Scalar(value).GetString();
        if(result is null)return null;
        if(result.Length is 0 or >256||result.Contains('\0'))throw new InvalidDataException("Invalid original recipe KUID.");
        return result;
    }
    internal static NativePortalRecipe83 Parse(JsonElement soup)
    {
        if(soup.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Portal EmitTrain requires its ConsistHelperInfo Soup.");
        var cars=new List<NativePortalVehicle83>();
        // SetProperties reads contiguous numeric named soups and stops at the first empty soup.
        for(int i=0;i<4096;i++)
        {
            if(Field(soup,i.ToString(System.Globalization.CultureInfo.InvariantCulture)) is not{} row||row.ValueKind!=JsonValueKind.Object||!row.EnumerateObject().Any())break;
            string kuid=Kuid(row,"vehicle")??throw new InvalidDataException("Original VehicleDescriptor has no vehicle KUID.");
            int count=Integer(row,"number",1);if(count>4096)throw new InvalidDataException("Original Portal vehicle repetition is outside the bounded recipe inventory.");
            string running=Text(row,"running-number");if(running.Length>1024||running.Contains('\0'))throw new InvalidDataException("Invalid original running number.");
            var loads=new List<NativePortalLoad83>();
            if(Field(row,"load") is{} load)
            {
                if(load.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Original vehicle load is not a Soup.");
                for(int j=0;j<1024;j++)
                {
                    if(Field(load,j.ToString(System.Globalization.CultureInfo.InvariantCulture)) is not{} item)break;
                    string queue=Text(item,"queue");int amount=Integer(item,"amount");
                    if(queue.Length is 0 or >1024||amount< -1||loads.Any(l=>l.Queue==queue))throw new InvalidDataException("Invalid/duplicate original load queue.");
                    loads.Add(new(queue,Kuid(item,"product"),amount));
                }
            }
            cars.Add(new(kuid,running,Integer(row,"facing",1)!=0,count,loads.ToArray()));
        }
        if(cars.Sum(c=>Math.Max(1,c.Number))>4096)throw new InvalidDataException("Portal recipe exceeds its bounded physical inventory.");
        return new(soup.Clone(),cars.ToArray());
    }
    internal static NativePortalVehicle83 AdjustLoadState(NativePortalVehicle83 vehicle,int action)
    {
        // Original descriptor IsEmpty treats only positive amounts as loaded.
        bool fill=action==1||action==3&&vehicle.Loads.All(l=>l.Amount<=0);
        bool empty=action==2||action==3&&!fill;
        var loads=vehicle.Loads.Select((l,i)=>empty?l with{Amount=0}:fill&&i==0?l with{Amount=-1}:l).ToArray();
        return vehicle with{Loads=loads};
    }
    internal static NativePortalRecipe83 FromConsumed(JsonElement driverSoup,IReadOnlyList<NativePortalVehicle83> cars)
    {
        if(driverSoup.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Consumed driver properties require an actual source Soup.");
        // Reuse the exact source Soup names, not DriverAssignment's implementation JSON.
        var properties=driverSoup.EnumerateObject().ToDictionary(p=>p.Name,p=>(object?)p.Value.Clone(),StringComparer.OrdinalIgnoreCase);
        if(properties.Keys.Any(k=>int.TryParse(k,out _)))throw new InvalidDataException("Driver-only consumed Soup already contains vehicle descriptors.");
        for(int i=0;i<cars.Count;i++)
        {
            var car=cars[i];var loads=new Dictionary<string,object>();
            for(int j=0;j<car.Loads.Length;j++)loads.Add(j.ToString(System.Globalization.CultureInfo.InvariantCulture),new{queue=car.Loads[j].Queue,product=car.Loads[j].Product,amount=car.Loads[j].Amount});
            properties.Add(i.ToString(System.Globalization.CultureInfo.InvariantCulture),new Dictionary<string,object?>{
                ["vehicle"]=car.Kuid,["running-number"]=car.RunningNumber,["facing"]=car.Facing,["number"]=car.Number,["load"]=loads});
        }
        return Parse(JsonSerializer.SerializeToElement(properties));
    }
}
