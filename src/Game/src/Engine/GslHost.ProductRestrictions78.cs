using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record ProductRestrictionResult78(string Vehicle,string Mode,
    IReadOnlyList<string> Products,IReadOnlyList<string> Categories,bool Accepted=true);
public sealed record ProductPickerRow78(string Kuid,string Name,string Icon);

public sealed partial class GslHost
{
    public bool ProductRestriction78(string action,string vehicle,
        out ProductRestrictionResult78? result,out string? error,string? product=null)
    {
        result=null;error=null;
        try
        {
            string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="product-restrictions",action,vehicle,product}),
                "vehicle product restriction",10);
            using var document=JsonDocument.Parse(reply);
            var row=document.RootElement;
            if(!row.GetProperty("ok").GetBoolean())
            {error=row.GetProperty("error").GetString();return false;}
            result=new(row.GetProperty("vehicle").GetString()!,row.GetProperty("mode").GetString()!,
                row.GetProperty("products").EnumerateArray().Select(x=>x.GetString()!).ToArray(),
                row.GetProperty("categories").EnumerateArray().Select(x=>x.GetString()!).ToArray(),
                !row.TryGetProperty("accepted",out var accepted)||accepted.GetBoolean());
            return true;
        }
        catch(Exception failure) when(failure is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=failure.Message;return false;}
    }

    public bool ProductPickerProducts78(out string[] products,out string? error)
    {
        bool ok=ProductPickerRows78(out var rows,out error);products=rows.Select(row=>row.Kuid).ToArray();return ok;
    }

    public bool ProductPickerRows78(out ProductPickerRow78[] products,out string? error)
    {
        products=[];error=null;
        try
        {
            string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="product-restrictions",action="products"}),
                "industry product list",10);
            using var document=JsonDocument.Parse(reply);
            var row=document.RootElement;
            if(!row.GetProperty("ok").GetBoolean())
            {error=row.GetProperty("error").GetString();return false;}
            products=row.GetProperty("rows").EnumerateArray().Select(x=>new ProductPickerRow78(
                x.GetProperty("kuid").GetString()!,x.GetProperty("name").GetString()!,
                x.GetProperty("icon").GetString()??throw new InvalidDataException("Original product has no resolved icon."))).ToArray();
            return true;
        }
        catch(Exception failure) when(failure is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=failure.Message;return false;}
    }

    private object ObserveNativeProductQueues78(JsonElement arguments)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No current vehicle world is bound.");
        string key=arguments.GetProperty("vehicle").GetString()??"";
        if(!world.TryCurrentQuickDriveVehicle(key,out var car,out _))
            throw new InvalidDataException("Product restriction receiver is not a current physical vehicle.");
        var inventory=car.Dynamics.Products??throw new InvalidOperationException("Vehicle has no physical product inventory owner.");
        string operation=arguments.TryGetProperty("operation",out var op)?op.GetString()??"":"queues";
        if(operation!="queues")
        {
            string name=arguments.GetProperty("queue").GetString()??"";
            var queue=inventory.Queues.SingleOrDefault(q=>q.Name==name)
                ??throw new InvalidDataException("The physical product queue identity no longer exists.");
            if(operation=="GetQueueSize")return new{status="Observed",value=queue.Capacity};
            if(operation=="SetQueueSize")
            {
                uint size=arguments.GetProperty("amount").GetUInt32();
                if(size!=queue.Capacity)throw new InvalidOperationException("The source vehicle queue capacity differs from its physical owner.");
                return new{status="Applied",value=queue.Capacity};
            }
            string? product=arguments.TryGetProperty("product",out var pk)?pk.GetString():null;
            bool all=arguments.TryGetProperty("all",out var af)&&af.GetBoolean();
            bool matches=all||product is not null&&product==queue.ProductKuid;
            if(operation=="CountProductMatching")return new{status="Observed",value=matches?queue.Quantity:0};
            uint amount=arguments.GetProperty("amount").GetUInt32();
            if(operation=="DestroyProductMatching")
            {uint removed=matches?Math.Min(amount,queue.Quantity):0;queue.Quantity-=removed;return new{status="Applied",value=removed};}
            if(operation=="CreateProduct")
            {uint created=matches?Math.Min(amount,queue.Capacity-queue.Quantity):0;queue.Quantity+=created;return new{status="Applied",value=created};}
            throw new InvalidDataException("Unknown original physical product queue operation.");
        }
        return new{status="Observed",queues=inventory.Queues.Select(q=>new{name=q.Name,productKuid=q.ProductKuid,
            capacity=q.Capacity,quantity=q.Quantity}).ToArray()};
    }
}
