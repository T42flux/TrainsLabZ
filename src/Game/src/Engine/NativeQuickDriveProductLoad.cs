namespace TrainzLab.Engine;

/// <summary>VehicleDescriptor.LoadVehicle -> CreateProduct30e1e4/4bff48 for
/// the installed single-product queues. Quantity is added with capacity
/// saturation. Identity, capacity, mass and the QuantityChanged owner remain
/// those of the original vehicle template; inventories are never shared.</summary>
public static class NativeQuickDriveProductLoad
{
    public static void Apply(NativeProductInventory inventory,IReadOnlyList<QuickDriveRouteLoad> loads)
    {
        if(loads.Count!=inventory.Queues.Count||loads.Where((load,i)=>load.Queue!=inventory.Queues[i].Name).Any())
            throw new InvalidDataException("Captured route queue order differs from the original vehicle template.");
        // Every load is validated before changing even this unpublished car.
        var writes=new List<(NativeProductInventory.Queue Queue,uint Quantity)>();
        foreach(var load in loads)
        {
            var queue=inventory.Queues.SingleOrDefault(q=>q.Name==load.Queue)
                ??throw new InvalidDataException("Captured product queue is not in the original vehicle template.");
            if(load.ProductKuid!=queue.ProductKuid||load.Amount< -1||queue.Quantity>queue.Capacity)
                throw new InvalidDataException("Captured product identity/count differs from the fixed original queue.");
            if(queue.ProductKuid is null)
            {
                if(load.Amount>0)throw new NotSupportedException("This queue has no original accepted product identity.");
                continue;
            }
            // Exact five resolved product configs in product-queues-v1:
            // resource (logs/water/coal), instance (goods/passengers). This
            // adapter does not infer acceptance of another product or mixing.
            bool instance=queue.ProductKuid is "-3:10013" or "-3:10060";
            if(!instance&&queue.ProductKuid is not("-3:10001" or "-3:10004" or "44179:60013"))
                throw new NotSupportedException("No original product subtype contract for "+queue.ProductKuid);
            uint request=load.Amount== -1?queue.Capacity:(uint)load.Amount;
            uint limit=instance?Math.Min(queue.Capacity,256u):queue.Capacity;
            uint room=queue.Quantity>=limit?0:limit-queue.Quantity;
            writes.Add((queue,queue.Quantity+Math.Min(request,room)));
        }
        foreach(var write in writes)write.Queue.Quantity=write.Quantity;
    }
}
