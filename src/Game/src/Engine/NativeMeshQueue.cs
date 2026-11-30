namespace TrainzLab.Engine;

public sealed class NativeMeshQueueOwner
{
    public NativeMeshQueueNode? Head { get; set; }
    public NativeMeshQueueNode? Tail { get; set; }
    public uint ProcessedCount { get; set; }
}

public sealed class NativeMeshQueueNode
{
    public NativeMeshQueueNode? Previous { get; set; }
    public NativeMeshQueueNode? Next { get; set; }
    public NativeMeshQueueOwner? Owner { get; set; }
    /// <summary>Payload owner's +0x260 countdown, separate from queue links.</summary>
    public uint Countdown { get; set; }
}

/// <summary>0x5013b0 unlink after pending resource release and disable.
/// The queue is a separate owner, not the actor's transform hierarchy.</summary>
public static class NativeMeshQueue
{
    /// <summary>0x50143c processing order. Capture the next node before invoking
    /// cleanup, because cleanup can unlink the current node.</summary>
    public static void Process(NativeMeshQueueOwner owner, Action<NativeMeshQueueNode> cleanup)
    {
        owner.ProcessedCount = 0;
        var node = owner.Head;
        while (node is not null)
        {
            var next = node.Next;
            owner.ProcessedCount = unchecked(owner.ProcessedCount + 1);
            if (node.Countdown != 0)
            {
                node.Countdown--;
                if (node.Countdown == 0) cleanup(node);
            }
            node = next;
        }
    }

    public static void Unlink(NativeMeshQueueNode node)
    {
        var owner = node.Owner;
        if (owner is null) return;
        node.Owner = null;
        if (node.Previous is null) owner.Head = node.Next;
        else node.Previous.Next = node.Next;
        if (node.Next is null) owner.Tail = node.Previous;
        else node.Next.Previous = node.Previous;
        node.Previous = null;
        node.Next = null;
    }
}
