namespace TrainzLab.Engine;

/// <summary>Original5bf0ec/5befe0 two-dimensional authored force table.
/// Every intermediate retains binary32 and the original weighted-sum order.</summary>
public static class NativeForceTable
{
    public static float Sample(List<(float Speed,float Value)>[] tables,float speed,float notch)
    {
        int low=-1;
        for(int high=0;high<tables.Length;high++)
        {
            if(tables[high] is not {Count:>0} upper)continue;
            if(low<0){low=high;continue;}
            if(notch<=high)return Between(tables[low],upper,speed,(notch-low)/(float)(high-low));
            low=high;
        }
        return low>=0?Row(tables[low],speed):0;
    }
    private static float Between(List<(float Speed,float Value)> lower,List<(float Speed,float Value)> upper,float speed,float amount)
    {
        if(amount<0)return Row(lower,speed);
        if(amount>1)return Row(upper,speed);
        float result=Row(upper,speed)*amount;
        float complement=1f-amount;result+=Row(lower,speed)*complement;return result;
    }
    private static float Row(List<(float Speed,float Value)> points,float speed)
    {
        if(points.Count==0)return 0;
        if(points.Count==1)return points[0].Value;
        int low=0;
        for(int high=1;high<points.Count-1&&points[high].Speed<speed;high++)low=high;
        var a=points[low];var b=points[low+1];float t=(speed-a.Speed)/(b.Speed-a.Speed);
        if(t<0)return a.Value;if(t>1)return b.Value;
        float result=t*b.Value;float complement=1f-t;result+=complement*a.Value;return result;
    }
}
