namespace TrainzLab.Engine;

/// <summary>0x51fb1c manager selection priority. Driver task/mode queries are
/// live owning services; a driver assignment alone cannot stand in for them.</summary>
public static class NativeManagerPriority
{
    public sealed class Driver
    {
        public required Func<byte> Active { get; init; } // +d8
        public required Func<bool> ModeAllowsPriority { get; init; } // 0x5856c0
        public required Func<bool> HasTask { get; init; } // 0x683f50 (+124)
    }
    public sealed class Services
    {
        public required Func<byte> Pinned { get; init; } // +284
        public required Func<Driver?> CurrentDriver { get; init; } // 0x563920
        public required Func<byte> InitializationEnabled { get; init; } // +1c
        public required Func<IEnumerable<byte>> MemberSpecialFlags { get; init; } // +4fc
    }
    public static int Get(Services? services)
    {
        if(services is null)return 0;
        if(services.Pinned()!=0)return 100;
        var driver=services.CurrentDriver();
        if(driver is not null)
        {
            // Query mode first even when the driver's active byte is zero.
            if(driver.ModeAllowsPriority()&&driver.Active()!=0)return 6;
            if(driver.HasTask())return 5;
        }
        if(services.InitializationEnabled()!=0)return 4;
        if(driver is not null)return 3;
        foreach(byte flag in services.MemberSpecialFlags())if(flag!=0)return 2;
        return 1;
    }
}
