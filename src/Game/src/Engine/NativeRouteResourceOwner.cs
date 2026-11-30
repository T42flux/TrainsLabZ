namespace TrainzLab.Engine;

/// <summary>A real retained shape-wrapper reference. The resource service owns
/// acquisition, readiness, locking and retirement; configuration is not a shape.</summary>
public interface INativeRouteShapeReference
{
    bool Loaded { get; }
    void Retain();
    void Release();
}

/// <summary>Track resource-asset identity is distinct from its shape-wrapper identity
/// and from the source definition cached separately at route node +0xa8.
/// AcquireShape returns one owned reference, or null. It must run the actual
/// resource provider, including the native cold/reload path when necessary.</summary>
public sealed class NativeRouteResourceAsset(ulong identity, Func<INativeRouteShapeReference?> acquireShape,
    Func<INativeRouteShapeReference?>? cachedShape = null)
{
    public ulong Identity { get; } = identity != 0 ? identity : throw new ArgumentOutOfRangeException(nameof(identity));
    private readonly Func<INativeRouteShapeReference?> acquire = acquireShape ?? throw new ArgumentNullException(nameof(acquireShape));
    internal bool QueryLoaded()
    {
        var reference = cachedShape?.Invoke();
        if (reference is not null && reference.Loaded) reference.Retain();
        else reference = acquire();
        if (reference is null) return false;
        try { return reference.Loaded; }
        finally { reference.Release(); }
    }
}

/// <summary>Persistent resource asset +0xc0 / shape reference +0xc4 owners and original assignment/removal
/// receivers (0x60158c/0x5fd754). Neither receiver invalidates curve generations.
/// This class does not synthesize asynchronous shape acquisition.</summary>
public sealed class NativeRouteResourceOwner
{
    public sealed class Entry
    {
        public NativePortOwner SourceOwner { get; }
        public NativeRouteResourceAsset? Asset { get; private set; }
        public INativeRouteShapeReference? Shape { get; private set; }
        public bool Initialized { get; private set; }
        // Actual +0x80 and +0x84 retirement receivers, bound by their owners.
        public Action? RetirePlacement { get; set; }
        public Action? RetireAttachedResource { get; set; }
        internal Entry(NativePortOwner sourceOwner) => SourceOwner = sourceOwner;

        public bool Assign(NativeRouteResourceAsset? incoming, INativeRouteShapeReference? shape)
            => AssignReference(incoming, () => shape);

        /// <summary>The incoming reference slot is read AFTER releasing the old
        /// reference, matching the original callback/reload boundary.</summary>
        public bool AssignReference(NativeRouteResourceAsset? incoming, Func<INativeRouteShapeReference?> readShape)
        {
            if (incoming is null || (Asset is not null && !ReferenceEquals(Asset, incoming))) return false;
            Asset = incoming;
            Shape?.Release();
            var shape = readShape();
            shape?.Retain();
            Shape = shape;
            Initialized = true;
            RetirePlacement?.Invoke();
            var retire = RetireAttachedResource;
            if (retire is not null) { retire(); RetireAttachedResource = null; }
            return true;
        }

        public bool Remove(NativeRouteResourceAsset? incoming, INativeRouteShapeReference? emptyShape)
            => RemoveReference(incoming, () => emptyShape);

        public bool RemoveReference(NativeRouteResourceAsset? incoming, Func<INativeRouteShapeReference?> readEmptyShape)
        {
            if (!ReferenceEquals(Asset, incoming)) return false;
            Asset = null;
            Shape?.Release();
            var emptyShape = readEmptyShape();
            emptyShape?.Retain();
            Shape = emptyShape;
            Initialized = true;
            RetirePlacement?.Invoke();
            var retire = RetireAttachedResource;
            if (retire is not null) { retire(); RetireAttachedResource = null; }
            return true;
        }
    }

    private readonly Dictionary<uint, Entry> entries;
    public NativeRouteResourceOwner(TrainzLab.Assets.AuthoredRouteData source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Source = source;
        entries = source.Links.Values.ToDictionary(l => l.Id,
            l => new Entry(new(l.Flags, HasComposite: source.CompositeParents.ContainsKey(l.Id))));
    }
    public TrainzLab.Assets.AuthoredRouteData Source { get; }
    public Entry this[uint handle] => entries[handle];

    /// <summary>0x602914: queries/relinquishes each actual shape reference in
    /// receiver order, then reloads resource-asset slots. Callback changes to an
    /// owner are visible; ready wrappers do not replace resource-asset identity.</summary>
    public int Compare(uint first, uint second)
    {
        var a = entries[first]; var b = entries[second];
        if (a.Asset is { } own && own.QueryLoaded())
        {
            if (b.Asset is not { } other || !other.QueryLoaded()) return 2;
            return ReferenceEquals(a.Asset, b.Asset) ? 3 : 0;
        }
        if (b.Asset is { } ready && ready.QueryLoaded()) return 1;
        // Re-read after resource callbacks, as the original does.
        return (a.SourceOwner with { ResourceIdentity = a.Asset?.Identity ?? 0 }).Compare(
            b.SourceOwner with { ResourceIdentity = b.Asset?.Identity ?? 0 });
    }

    public NativePortOwner Snapshot(uint handle)
    {
        var entry = entries[handle];
        var asset=entry.Asset;bool loaded=asset?.QueryLoaded()??false;
        return entry.SourceOwner with { ResourceIdentity = entry.Asset?.Identity ?? 0,
            ResourceLoaded = loaded && asset is not null && ReferenceEquals(asset,entry.Asset) };
    }
}
