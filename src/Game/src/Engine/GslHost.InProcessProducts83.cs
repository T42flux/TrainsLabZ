using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record InProcessProductFilter83(string[] Products,string[] Categories);
    private Dictionary<string,InProcessProductFilter83> inProcessProductFilters83=new(StringComparer.Ordinal);
    private ProductPickerRow78[]? inProcessPickerProducts83;
    private string? inProcessProductSourceSha83;

    private ProductPickerRow78[] ReadInProcessProducts83()
    {
        if(inProcessPickerProducts83 is not null)return inProcessPickerProducts83;
        var source=LoadInProcessProducts83();inProcessProductSourceSha83=source.Sha;
        return inProcessPickerProducts83=source.Rows;
    }
    // Candidate checkpoint preparation reads this immutable content without
    // publishing a cache or touching a live filter/model owner.
    private (ProductPickerRow78[] Rows,string Sha) LoadInProcessProducts83()
    {
        string path=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..","catalog",NativeRouteContent111.CommodityFile(InProcessRegistry83!.MapId)));
        byte[] bytes=File.ReadAllBytes(path);using var document=JsonDocument.Parse(bytes);var root=document.RootElement;
        if(root.GetProperty("schema").GetString()!="original-commodity-route-products/1")throw new InvalidDataException("Unknown placed industry product catalog.");
        var route=root.GetProperty("routes").GetProperty(InProcessRegistry83!.MapId);
        foreach(var pair in new[]{("source_scenery.json","sourceScenerySha256"),("special_records.json","specialRecordsSha256")})
            if(!Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(compiledSignalMapDir83,pair.Item1))))
                .Equals(route.GetProperty(pair.Item2).GetString(),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Original placed industry source changed: "+pair.Item1);
        var keys=new List<string>();
        // BaseIndustry.AppendProductList walks its actual product-info collection,
        // whose authored size/items are distinct from the queue's allowed products.
        foreach(var industry in route.GetProperty("industries").EnumerateArray())
        {
            if(industry.GetProperty("className").GetString()=="PortalTunnel")continue;
            var properties=industry.GetProperty("properties");
            int size=properties.TryGetProperty("baseindustry.ipiccollectionsize",out var count)?(int)DriverAssignment.Number(count):0;
            if(size<0||size>4096)throw new InvalidDataException("Invalid original industry collection size.");
            for(int index=0;index<size;index++)
            {
                var info=properties.GetProperty("baseindustry.ipiccollection"+index);
                string key=DriverAssignment.Scalar(info.GetProperty("product.productkuid"));
                if(!keys.Contains(key,StringComparer.Ordinal))keys.Add(key);
            }
        }
        var assets=root.GetProperty("assets");var rows=new List<ProductPickerRow78>();
        foreach(string key in keys)
        {
            var record=assets.GetProperty(key);var config=record.GetProperty("config");
            rows.Add(new(key,config.TryGetProperty("username",out var name)?name.GetString()??"":"",
                record.TryGetProperty("icon",out var icon)?icon.GetString()??"":""));
        }
        return (rows.ToArray(),Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }

    private object HandleInProcessProducts83(JsonElement request)
    {
        string action=request.GetProperty("action").GetString()??"";var rows=ReadInProcessProducts83();
        if(action=="products")return new{products=rows.Select(r=>r.Kuid).ToArray(),rows=rows.Select(r=>new{kuid=r.Kuid,name=r.Name,icon=r.Icon}).ToArray()};
        var world=NativeServiceWorld??throw new InvalidOperationException("No native product world is bound.");
        string key=request.GetProperty("vehicle").GetString()??"";
        if(!world.TryCurrentQuickDriveVehicle(key,out var car,out _))throw new InvalidDataException("Product filter receiver is not a live vehicle.");
        bool accepted=true;
        if(action=="default")inProcessProductFilters83.Remove(key);
        else if(action=="stop")inProcessProductFilters83[key]=new([],[]);
        else if(action=="restrict")
        {
            string product=request.GetProperty("product").GetString()??"";
            if(!rows.Any(r=>r.Kuid==product))throw new InvalidDataException("Selected product is absent from the current Industry product list.");
            var inventory=car.Dynamics?.Products??throw new InvalidOperationException("Vehicle has no native inventory owner.");
            // Original Vehicle.SetProductRestriction first checks every physical
            // queue's source filter; rejection retains the preceding restriction.
            accepted=inventory.Queues.Any(q=>q.ProductKuid==product);
            if(accepted)inProcessProductFilters83[key]=new([product],[]);
        }
        else if(action!="read")throw new InvalidDataException("Unknown product picker operation: "+action);
        var filter=inProcessProductFilters83.GetValueOrDefault(key);
        return new{vehicle=key,accepted,mode=filter is null?"default":filter.Products.Length==0&&filter.Categories.Length==0?"stop":"restricted",
            products=filter?.Products??[],categories=filter?.Categories??[]};
    }

    internal bool InProcessVehicleAcceptsProduct83(string vehicle,string product)
        =>!inProcessProductFilters83.TryGetValue(vehicle,out var filter)||filter.Products.Contains(product,StringComparer.Ordinal);
}
