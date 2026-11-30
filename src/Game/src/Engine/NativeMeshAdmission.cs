namespace TrainzLab.Engine;

public sealed class NativeMeshAdmissionState
{
    public required NativeMeshActivationState Mesh { get; init; }
    public bool HasSpecification { get; set; }
    public uint RequestMask { get; set; }
    public List<NativeActorResourceEntry> Resources { get; } = new();
    public NativeMeshQueueNode QueueNode { get; } = new();
}

/// <summary>0x5014c4 request and 0x50132c pending-ticket cleanup.
/// Mask and flag meanings are kept raw. Activation/disable use the actual mesh
/// owner; queue unlinking and resource-manager release remain owning services.</summary>
public static class NativeMeshAdmission
{
    public static void ClearPending(NativeMeshAdmissionState state,
        Action<uint> releaseTicket, Action disable)
        => ClearPending(state, releaseTicket, disable, () => NativeMeshQueue.Unlink(state.QueueNode));

    public static void Request(NativeMeshAdmissionState state, Action enable)
    {
        if (!state.HasSpecification) return;
        state.RequestMask |= 1;
        if ((state.Mesh.Flags & 4) == 0) enable();
    }

    public static void ClearPending(NativeMeshAdmissionState state,
        Action<uint> releaseTicket, Action disable, Action unlinkQueue)
    {
        for (int i = 0; i < state.Resources.Count; i++)
        {
            var entry = state.Resources[i];
            if (entry.PendingTicket == 0) continue;
            releaseTicket(entry.PendingTicket);
            entry.PendingTicket = 0;
        }
        if ((state.Mesh.Flags & 128) != 0)
        {
            state.RequestMask &= ~1u;
            if (state.RequestMask == 0 && (state.Mesh.Flags & 4) != 0)
                disable();
        }
        unlinkQueue();
    }
}
