namespace TrainzLab.Engine;

/// <summary>Vehicle publisher 0x534d98, called at the start of an admitted
/// train-manager update. Linked property caches and their reset/consumption
/// lifecycle remain separate from sound voice scheduling.</summary>
public sealed class NativeVehicleChannelPublication
{
    public sealed class Cache
    {
        public float Value { get; set; }
        public float Accumulator { get; set; }
        public byte Dirty { get; set; }
    }
    public sealed class Channel
    {
        public byte Initialized { get; set; }
        public float Value { get; private set; }
        public List<Cache> Caches { get; } = [];

        internal void Publish(float value)
        {
            Value = value;
            foreach(Cache cache in Caches)
            {
                cache.Value=value;
                // Original reads the head's value after its store; this is
                // the current value for every cache in the linked chain.
                if(Initialized==0)
                {
                    cache.Accumulator=value;
                    cache.Dirty=1;
                }
                else cache.Accumulator+=value;
            }
        }
    }
    public byte ResetByte { get; set; } // car +0x4fd
    public byte Disabled { get; set; } // car +0x9b0
    public Channel Speed { get; } = new(); // car +0x8fc
    public Channel Effort { get; } = new(); // car +0x910
    public Channel Throttle { get; } = new(); // car +0x960

    public void Publish(float speed, double effortAdmission, double force,
        float specificationScale, float priorEffort, float throttle)
    {
        ResetByte=0;
        if(Disabled!=0)return;
        Speed.Publish(MathF.Abs(speed));
        if(!(effortAdmission>0))return;
        double ratio=force/(double)specificationScale;
        float scaled=(float)ratio;
        scaled*=1000f;
        scaled*=.4f;
        scaled+=priorEffort*.6f;
        Effort.Publish(scaled);
        Throttle.Publish(throttle);
    }
}
