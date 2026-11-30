namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    // These production publishers only write the admission byte and sealed
    // bogie-item stores; they do not invoke scripts or membership callbacks.
    // Build the current identity index AFTER the spatial point queries, which
    // may have changed membership, not from a previous tick or cached serial.
    private sealed class ManagerAudioSelectionPublisher88(TrainSim world,
        Func<IReadOnlyList<TrainVehicle>> members,string manager)
    {
        private readonly Dictionary<uint,TrainVehicle> byIdentity=[];
        private int inUse;

        public void Publish(IReadOnlyList<NativeManagerDriverSpatial.Member> requested,uint nearest)
        {
            if(requested.Count==0)return;
            // Do not pay index/lease bookkeeping for one-car and short rakes.
            // Both paths publish the same ordered stores; this is not a change
            // to audio admission, scan coverage or simulation populations.
            if(requested.Count<8){PublishOriginal(requested,nearest);return;}
            if(System.Threading.Interlocked.CompareExchange(ref inUse,1,0)!=0)
            {
                PublishOriginal(requested,nearest);return;
            }
            try
            {
                var live=members();
                // Only ordinary owned lists/arrays take this path. Preserve
                // arbitrary/custom enumeration and malformed-list error order
                // through the original publisher instead of prevalidating it.
                if(live is null||(live.GetType()!=typeof(List<TrainVehicle>)&&live.GetType()!=typeof(TrainVehicle[])))
                {PublishOriginal(requested,nearest);return;}
                for(int i=0;i<live.Count;i++)
                {
                    var car=live[i];
                    if(car is null){PublishOriginal(requested,nearest);return;}
                    // FirstOrDefault selects the first matching identity.
                    // Do not introduce an eager duplicate-identity refusal.
                    byIdentity.TryAdd(car.NativeIdentity,car);
                }
                foreach(var item in requested)
                {
                    if(!byIdentity.TryGetValue(item.Identity,out var car))
                        throw new InvalidDataException(
                            "Audio selection for unknown member '"+item.Identity+"' on manager '"+manager+"'.");
                    world.ApplyAudioSelection88(car,item.Identity==nearest?1u:0u);
                }
            }
            finally
            {
                byIdentity.Clear();
                System.Threading.Volatile.Write(ref inUse,0);
            }
        }

        private void PublishOriginal(IReadOnlyList<NativeManagerDriverSpatial.Member> requested,uint nearest)
        {
            foreach(var item in requested)
                world.PublishAudioSelection(members(),item.Identity,item.Identity==nearest?1u:0u,manager);
        }
    }
}
