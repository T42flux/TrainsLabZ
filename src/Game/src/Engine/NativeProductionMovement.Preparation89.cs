namespace TrainzLab.Engine;

public sealed partial class NativeProductionMovement
{
    private sealed class MovementPreparation
    {
        internal int InUse;
        internal TrainVehicle[] Order=[];
        internal NativeDccCoupledVehicle[] Coupled=[];
        internal NativeMotionVehicle[] Motion=[];
        internal NativeMovementLimits[] Limits=[];
        internal NativeLiveVehicleContacts? LiveOwner;
        internal long LiveVersion;
        internal readonly Dictionary<NativeMotionVehicle,int> ByMotion=[];
    }
    private readonly MovementPreparation movementPreparation=new();

    private MovementPreparation AcquireMovementPreparation()
        =>System.Threading.Interlocked.CompareExchange(ref movementPreparation.InUse,1,0)==0?
            movementPreparation:new(){InUse=1};

    private static void ReleaseMovementPreparation(MovementPreparation preparation)
    {
        if (preparation.LiveOwner is null)
        {
            preparation.ByMotion.Clear();
            Array.Clear(preparation.Order);
            Array.Clear(preparation.Coupled);
            Array.Clear(preparation.Motion);
        }
        Array.Clear(preparation.Limits);
        System.Threading.Volatile.Write(ref preparation.InUse,0);
    }

    private static void PrepareMovement(MovementPreparation preparation,
        IReadOnlyList<TrainVehicle> source, NativeLiveVehicleContacts? live,
        Dictionary<TrainVehicle,NativeDccCoupledVehicle> owners,
        Func<TrainVehicle,NativeMovementLimits> limits)
    {
        long version = live?.MovementOrderVersion98 ?? 0;
        if (live is not null && ReferenceEquals(live, preparation.LiveOwner) &&
            version == preparation.LiveVersion)
        {
            if (preparation.Order.Length != owners.Count)
                throw new InvalidDataException("Incomplete native world order.");
        }
        else
        {
            preparation.LiveOwner = null;
            preparation.ByMotion.Clear();
            if (live is not null)
            {
                // Match the old Count/CopyTo snapshot. The live owner keeps
                // this view read-only and advances its version on every write.
                int count = source.Count;
                if (preparation.Order.Length != count) preparation.Order = new TrainVehicle[count];
                if (count != 0) ((ICollection<TrainVehicle>)source).CopyTo(preparation.Order, 0);
            }
            else preparation.Order = source.ToArray();
            var snapshot = preparation.Order;
            if (snapshot.Length != owners.Count)
                throw new InvalidDataException("Incomplete, duplicate or foreign native world order.");
            if (preparation.Coupled.Length != snapshot.Length)
            {
                preparation.Coupled = new NativeDccCoupledVehicle[snapshot.Length];
                preparation.Motion = new NativeMotionVehicle[snapshot.Length];
            }
            for (int i = 0; i < snapshot.Length; i++)
            {
                // Owners for admitted cars are immutable. A count match
                // and unique owner for every row prove exhaustive membership.
                if (snapshot[i] is not { } vehicle || !owners.TryGetValue(vehicle, out var coupled) ||
                    !preparation.ByMotion.TryAdd(coupled.Coupler, i))
                    throw new InvalidDataException("Incomplete, duplicate or foreign native world order.");
                preparation.Coupled[i] = coupled;
            }
            preparation.LiveVersion = version;
            preparation.LiveOwner = live;
        }
        var order = preparation.Order;
        // Preserve the limit getter order before geometry or contact callbacks.
        if (preparation.Limits.Length != order.Length)
            preparation.Limits = new NativeMovementLimits[order.Length];
        for (int i = 0; i < order.Length; i++)
            preparation.Limits[i] = limits(order[i]) ??
                throw new InvalidDataException("Missing source-domain limit owner.");
    }

    private static NativeDccCoupledVehicle[] PreparedCoupled(MovementPreparation preparation,
        Dictionary<TrainVehicle,NativeDccCoupledVehicle> owners)
    {
        // The production roster pins the same immutable owners across
        // contact refresh. Arbitrary test and integration providers still read
        // those owners at the original point.
        if (preparation.LiveOwner is null)
            for (int i = 0; i < preparation.Order.Length; i++)
                preparation.Coupled[i] = owners[preparation.Order[i]];
        return preparation.Coupled;
    }
}
