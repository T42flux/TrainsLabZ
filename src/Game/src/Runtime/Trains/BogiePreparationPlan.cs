using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Runtime.Trains;

/// <summary>Groups identical geometry inputs, not render parts. Every material/
/// bone occurrence keeps its own publication slot and later animation transform.</summary>
public sealed class BogiePreparationPlan
{
    private readonly record struct Key(bool IsBogey,Vector3 Offset,float Yaw);
    private readonly Key[] _keys;
    private readonly int[] _representatives;
    public int PartCount=>_keys.Length;
    public int UniqueBogieInputs {get;}

    public BogiePreparationPlan(IReadOnlyList<ConsistPartData> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        _keys=new Key[parts.Count];_representatives=new int[parts.Count];
        var first=new Dictionary<Key,int>();int unique=0;
        for(int i=0;i<parts.Count;i++)
        {
            var part=parts[i];var key=new Key(part.IsBogey,part.Offset,part.YawDeg);_keys[i]=key;
            if(!part.IsBogey){_representatives[i]=-1;continue;}
            if(!first.TryGetValue(key,out int representative))
            {representative=i;first.Add(key,i);unique++;}
            _representatives[i]=representative;
        }
        UniqueBogieInputs=unique;
    }

    public bool Matches(IReadOnlyList<ConsistPartData> parts)
    {
        if(parts.Count!=_keys.Length)return false;
        for(int i=0;i<parts.Count;i++)
        {
            var part=parts[i];if(_keys[i]!=new Key(part.IsBogey,part.Offset,part.YawDeg))return false;
        }
        return true;
    }

    public int Representative(int partIndex)=>_representatives[partIndex];
}
