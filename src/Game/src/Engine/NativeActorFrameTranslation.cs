using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed class NativeActorFrameState
{
    public Vector3 Position { get; set; }
    public uint Flags { get; set; }
    public List<NativeActorFrameState> Children { get; } = new();
    public List<NativeActorFrameState> HierarchyChildren { get; } = new();
}

/// <summary>Original actor-frame translation publication 0x9f4798.
/// The caller supplies positions in the actor's local sector. Dirty registry,
/// hierarchy propagation and resource lifetime remain owning services.</summary>
public static class NativeActorFrameTranslation
{
    public static void Publish(NativeActorFrameState frame, Vector3 previous, Vector3 current,
        Action<NativeActorFrameState, uint> notifyDirty)
    {
        if ((frame.Flags & 2) == 0)
        {
            // Preserve (frame - previous) + current, not frame + (current - previous).
            Vector3 relative = frame.Position - previous;
            frame.Position = relative + current;
        }
        foreach (var child in frame.Children) child.Flags |= 0xf;
        frame.Flags |= 0x19;
        notifyDirty(frame, 0x19);
    }
}
