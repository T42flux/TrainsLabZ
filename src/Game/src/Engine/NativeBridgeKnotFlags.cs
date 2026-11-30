using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>The flag stores in complete registration 0x60b104. Actual spec
/// presence/vector size and registry lookups are incoming owners. Child/resource
/// relinking and notification lifetime remain separate from this byte receiver.</summary>
public static class NativeBridgeKnotFlags
{
    public static void Apply(uint start,uint end,IReadOnlyList<AuthoredRouteChild> children,
        bool specificationPresent,byte a0,byte a1,int specificationChildren,
        IDictionary<uint,byte> flags,Action<uint,byte>? store=null)
    {
        if(!specificationPresent)return;
        void Write(uint id,byte value){flags[id]=value;store?.Invoke(id,value);}
        foreach(uint root in new[]{start,end})
            if(root!=uint.MaxValue)Write(root,(byte)(flags[root]&~2));
        if(specificationChildren!=children.Count)return;
        foreach(var child in children)
            foreach(uint knot in new[]{child.Start,child.End})
                if(knot!=uint.MaxValue&&flags.TryGetValue(knot,out byte value))
                {
                    value=(byte)(value|2);Write(knot,value);
                    value=(byte)((value&~4)|(((a1!=0?1:a0)&1)<<2));Write(knot,value);
                }
    }
}
