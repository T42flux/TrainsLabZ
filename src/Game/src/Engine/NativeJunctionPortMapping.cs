namespace TrainzLab.Engine;

/// <summary>Initialized source5fc418/5fb598/5fb418 over four ordered ports.
/// Dirty knot repair5f9b08, registry/source-object admission, permits and branch
/// publication belong to their original owning services.</summary>
public static class NativeJunctionPortMapping
{
    /// <summary>5fed4c uses the actual selected stretch+8c/+90 and cached
    /// direction+11d, not the camera or the currently selected switch branch.</summary>
    public static uint TrackPermissions(uint knot,uint start,uint end,byte direction)
        =>start==knot?(direction&1)!=0?0x80000001u:0x80000002u:
          end==knot?(direction&1)!=0?0x80000002u:0x80000001u:0u;
    private readonly record struct Shape(int Count,int Stem);
    private static Shape Read(IReadOnlyList<uint> handles,IReadOnlyList<byte> groups)
    {
        if(handles.Count!=4||groups.Count!=4)throw new ArgumentException("Native junctions have four ordered ports.");
        int zero=0,one=0;
        for(int i=0;i<4;i++)if(handles[i]!=uint.MaxValue){if(groups[i]==0)zero++;else one++;}
        int group=one>1?1:zero>1?0:-1;
        if(group<0)return new(-1,-1);
        int count=0,stem=-1;
        for(int i=0;i<4;i++)if(handles[i]!=uint.MaxValue){if(groups[i]==group)count++;else stem=i;}
        return new(count,stem);
    }
    private static int Advance(IReadOnlyList<uint> handles,int index,int count)
    {
        while(count>0){index=(index+1)%4;if(handles[index]!=uint.MaxValue)count--;}
        return index;
    }
    public static uint Handle(IReadOnlyList<uint> handles,IReadOnlyList<byte> groups,int direction)
    {
        var shape=Read(handles,groups);
        if(shape.Count is not(2 or 3))return uint.MaxValue;
        // An all-same-group vertex has no admitted junction stem. Native-1
        // would read outside its port array; no unrelated field is fabricated.
        if(shape.Stem<0)throw new NotSupportedException("Junction source knot has no opposite-group stem owner.");
        if(direction==-1)return handles[shape.Stem];
        int steps=shape.Count==2?direction switch{0=>1,2=>2,_=>0}:direction switch{0=>1,1=>2,2=>3,_=>0};
        return steps==0?uint.MaxValue:handles[Advance(handles,shape.Stem,steps)];
    }
    public static int Direction(IReadOnlyList<uint> handles,IReadOnlyList<byte> groups,uint handle)
    {
        var shape=Read(handles,groups);
        if(shape.Count is not(2 or 3))return 3;
        if(shape.Stem<0)throw new NotSupportedException("Junction source knot has no opposite-group stem owner.");
        if(handles[shape.Stem]==handle)return -1;
        for(int step=1;step<=shape.Count;step++)
            if(handles[Advance(handles,shape.Stem,step)]==handle)return shape.Count==2?(step==1?0:2):step-1;
        return 3;
    }
    public static int CurrentDirection(IReadOnlyList<uint> handles,IReadOnlyList<byte> groups,byte branch)
    {
        var shape=Read(handles,groups);
        if(shape.Count<0)return 3;
        if(shape.Count<=1)return 1;
        return shape.Count==2?branch<=1?branch*2:3:branch<=2?branch:3;
    }
}
