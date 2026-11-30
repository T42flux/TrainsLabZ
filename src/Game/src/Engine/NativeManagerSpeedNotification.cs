namespace TrainzLab.Engine;

/// <summary>0x566c1c speed notification hysteresis. The message owner receives
/// the new byte state before construction/enqueue/release. Authored names,
/// sender context, intern tables, allocator and VM lifetime remain owners.</summary>
public sealed class NativeManagerSpeedNotification
{
    public const float Margin = .2f;
    public uint StateWord { get; set; }
    public byte Active
    {
        get=>(byte)StateWord;
        set=>StateWord=(StateWord&0xffffff00)|value;
    }

    public void Update(float speed,float threshold,string under,string over,
        Action<string,string> message)
    {
        if(Active!=0)
        {
            float boundary=threshold-Margin;
            if(!(speed<boundary))return;
            Active=0;
            message("Train",under);
        }
        else
        {
            float boundary=threshold+Margin;
            if(!(speed>boundary))return;
            Active=1;
            message("Train",over);
        }
    }
}
