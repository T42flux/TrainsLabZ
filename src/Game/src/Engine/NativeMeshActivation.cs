namespace TrainzLab.Engine;

public sealed class NativeMeshActivationEntry
{
    public byte Flags { get; set; }
    public int SpecTag { get; set; }
}

public sealed class NativeMeshActivationState
{
    public byte Flags { get; set; }
    public List<NativeMeshActivationEntry> Entries { get; } = new();
}

/// <summary>MeshObject activation owners 0x50c258 and 0x509ebc.
/// The active byte is written before specification notification. Notification,
/// mesh creation and removal are owning services, not no-op flag substitutes.
/// Scene admission, acquisition and animation/resource lifetimes remain separate.</summary>
public static class NativeMeshActivation
{
    public static void Enable(NativeMeshActivationState state,
        Action<int> notifySpecification, Action<int> create)
    {
        state.Flags |= 4;
        notifySpecification(1);
        // Re-read the collection count after each service, like the native owner.
        for (int i = 0; i < state.Entries.Count; i++)
        {
            var entry = state.Entries[i];
            if ((entry.Flags & 8) != 0 && entry.SpecTag == -1)
                create(i);
        }
    }

    public static void Disable(NativeMeshActivationState state,
        Action<int> notifySpecification, Action<int, bool, bool> remove)
    {
        state.Flags = (byte)(state.Flags & ~4);
        notifySpecification(-1);
        for (int i = 0; i < state.Entries.Count; i++)
            remove(i, true, false);
    }
}
