namespace TrainzLab.Engine;

/// <summary>0x9f44cc marks the separate actor hierarchy child list recursively.
/// This is flag propagation, not registration in a global dirty queue.</summary>
public static class NativeActorHierarchyDirty
{
    public static void Propagate(NativeActorFrameState frame, uint mask)
    {
        foreach(var child in frame.HierarchyChildren)
        {
            child.Flags |= mask;
            Propagate(child,mask);
        }
    }
}
