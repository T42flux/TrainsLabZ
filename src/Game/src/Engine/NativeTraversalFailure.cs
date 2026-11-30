namespace TrainzLab.Engine;

/// <summary>Admission and owning writes of file-offset 0x53a714. The world,
/// track, script, attachment and coordinate services retain their own owners.</summary>
public static class NativeTraversalFailure
{
    public readonly record struct Permission(uint Identity, uint ActiveOwner, byte Released);
    public readonly record struct Track(float Protection, uint Protected);

    public static bool Admit(uint blocker, byte derailed, Permission? permission,
        uint requester, uint force, uint registry, Track? track)
    {
        if (blocker != 0 || derailed != 0) return false;
        if (permission is { } p && p.ActiveOwner != 0 && p.Released == 0 && p.Identity != requester)
            return false;
        if (force != 0 || registry == 0 || track is null) return true;
        return track.Value.Protection <= 0f && track.Value.Protected == 0;
    }

    public sealed class State(Func<uint>? readCacheFlags = null,
        Action<uint>? writeCacheFlags = null, object? cacheOwner = null)
    {
        public object? GeometryCacheOwner { get; } = cacheOwner;
        public uint Blocker;
        public byte Derailed;
        public uint Registry;
        public uint Handle;
        public uint DistanceBits;
        public byte Facing;
        private uint cacheFlags;
        public uint CacheFlags
        {
            get => readCacheFlags?.Invoke() ?? cacheFlags;
            set { if(writeCacheFlags is not null)writeCacheFlags(value);else cacheFlags=value; }
        }
        public byte[] CachedPosition = new byte[17];
        public byte[] RetainedPosition = new byte[17];
        public uint[] Orientation = new uint[4];
        public uint[] RetainedOrientation = new uint[4];
        public uint AttachmentMode;
        public byte OptionalReceiver;
    }

    /// <summary>Required real services. An integration must implement these;
    /// no default-success implementation is supplied.</summary>
    public interface IServices
    {
        Permission? PermissionOwner();
        Track? TrackOwner(uint registry, uint handle);
        IDisposable PrepareManagerContext();
        byte[] ProducePosition(uint registry, uint handle, uint distanceBits, byte facing);
        IReadOnlyList<uint> Attachments();
        void AttachmentReceiver(uint attachment);
        IDisposable? ConstructMessage(string category, string message);
        void DispatchMessage(ref IDisposable? message);
        void OptionalReceiver();
        // The coordinate owner updates State, including its native tolerance
        // no-op. Execute must not force a second, unconditional after-store.
        void SetCoordinate(uint registry, uint handle, uint distanceBits, byte facing);
    }

    // Original 0x520350 returns 17 raw bytes, with lazy flag bit 4 ownership.
    public static void RetainPosition(State state, Func<byte[]> producer)
    {
        if ((state.CacheFlags & 4) == 0)
        {
            byte[] position = producer();
            if (position.Length != 17) throw new InvalidOperationException("Native position is 17 bytes.");
            position.CopyTo(state.CachedPosition, 0);
            state.CacheFlags |= 4;
        }
        state.CachedPosition.CopyTo(state.RetainedPosition, 0);
    }

    // Original 0x521130 fixes the initial count but reloads the attachment
    // collection for each index after the first callback. Reentrant receivers
    // therefore affect later lookups, rather than an eagerly copied list.
    public static void SetAttachmentMode(State state, uint mode,
        Func<IReadOnlyList<uint>> attachments, Action<uint> receiver)
    {
        if (state.AttachmentMode == mode) return;
        state.AttachmentMode = mode;
        IReadOnlyList<uint> current = attachments();
        int count = current.Count;
        for (int i = 0; i < count; ++i)
        {
            if (i != 0) current = attachments();
            receiver(current[i]);
        }
    }

    public static bool Execute(State state, uint force, uint requester, IServices services)
    {
        if (state.Blocker != 0 || state.Derailed != 0) return false;
        Permission? permission = services.PermissionOwner();
        if (!Admit(state.Blocker, state.Derailed, permission, requester, 1, state.Registry, null))
            return false;
        Track? track = force == 0 && state.Registry != 0
            ? services.TrackOwner(state.Registry, state.Handle) : null;
        if (!Admit(state.Blocker, state.Derailed, permission, requester, force, state.Registry, track))
            return false;

        // Managed unwind releases owning leases without undoing earlier stores.
        // On normal completion destruction order remains message then context.
        using IDisposable context = services.PrepareManagerContext();
        RetainPosition(state, () => services.ProducePosition(state.Registry,
            state.Handle, state.DistanceBits, state.Facing));
        state.Orientation.CopyTo(state.RetainedOrientation, 0);
        SetAttachmentMode(state, 0, services.Attachments, services.AttachmentReceiver);
        state.Derailed = 1;
        IDisposable? message = services.ConstructMessage("Vehicle", "Derailed");
        if (message is not null)
        {
            try { services.DispatchMessage(ref message); }
            finally { message?.Dispose(); }
        }
        if (state.OptionalReceiver != 0) services.OptionalReceiver();
        services.SetCoordinate(0, uint.MaxValue, 0, 0);
        return true;
    }
}
