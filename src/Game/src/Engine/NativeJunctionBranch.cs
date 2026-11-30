namespace TrainzLab.Engine;

/// <summary>Complete 0x5f8620 branch-byte receiver. Port groups are counted as
/// zero/nonzero. This does not perform UI permission, registry repair or curve
/// invalidation: those are separate original callers/owners.</summary>
public static class NativeJunctionBranch
{
    public static sbyte Cycle(IReadOnlyList<uint> handles,IReadOnlyList<byte> groups,sbyte branch)
    {
        if(handles.Count!=4||groups.Count!=4)throw new ArgumentException("Native vertices have four ordered ports.");
        int zero=0,nonzero=0;
        for(int i=0;i<4;i++)
            if(handles[i]!=uint.MaxValue)
            {if(groups[i]==0)zero++;else nonzero++;}
        return Math.Max(zero,nonzero)==2
            ? (sbyte)(branch==0?1:0)
            : unchecked((sbyte)((branch+1)%3));
    }
}
