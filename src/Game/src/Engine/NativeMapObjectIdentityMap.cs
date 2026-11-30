namespace TrainzLab.Engine;

/// <summary>The scene-load map-object identity ledger: authored route-object id ->
/// (native <c>MapObject*</c>, native <c>+0x10</c> id, native <c>+0x68</c> pose).
///
/// The decoded contract (artifacts/research/signal-policy/script-target-object-identity-study.md)
/// is explicit about the three domains: the map-object id is <c>MapObject+0x10</c>, a
/// monotone ordinal allocated by the scene loader in construction order; it is not the
/// asset KUID, not the authored scenery id and not the <c>TrackStretch+0x3a4</c> word.
/// The script target setters store the <em>object pointer</em> (<c>+0x21c</c>) and the
/// identity distance branch reads that object's <c>+0x68</c> pose. This owner records,
/// for every live object the window's scene-load construction assembled:
///
/// <code>
/// route-object-id --> native pointer (MapObject*), +0x10 id, +0x68 sector+floats pose
/// </code>
///
/// and answers the three lookups the setters need:
/// <list type="bullet">
/// <item><see cref="TryFromPointer(uint, out string)"/> - script GSObject -> native cast ->
/// pointer -> route id (the half native decoding supplies);</item>
/// <item><see cref="TryFromNativeId(uint, out string)"/> - +0x10 id -> route id (the
/// cross-reference used by hints, save/session identity and ObjectServices);</item>
/// <item><see cref="TryPose(string, out NativeSpatialPosition)"/> - route id -> the
/// object's own +0x68 pose, never a fitted nearest-position.</item>
/// </list>
///
/// <para><b>Pointer domain.</b> The original is a 32-bit process, so a native
/// <c>MapObject*</c> is a 32-bit word; this owner uses <see cref="uint"/> for it. The
/// port has no native allocation to take an address from, so the scene-load construction
/// mints an opaque 32-bit handle per live object from <see cref="BindNew"/> (base
/// <see cref="SceneHandleBase"/>, unmistakably not an identity). That handle is
/// <em>not</em> an identity and not a second identity pool: it never feeds
/// <see cref="NativeTrackObjectIdentities"/>, never becomes a save value, and a fresh
/// scene load mints it again. Captured-runtime addresses (for example
/// <c>0x16a31c18</c>) are fixture values the host binds through <see cref="Bind"/>.</para>
///
/// <para><b>Single identity pool.</b> This owner never allocates an id. The caller
/// supplies the object's <c>+0x10</c> id from the one table the rest of the composition
/// uses (<see cref="NativeTrackObjectIdentities"/>, which ObjectServices.Identity also
/// reads), so the ledger and the object-services identity cannot fork.</para>
///
/// <para><b>Duplicates, reload, unload, disposal.</b> Two live objects may legitimately
/// map to one authored record. The newest live generation wins: the older binding is
/// dropped from every index, its id is spent, and its pointer stops resolving. Ids are
/// never reissued - binding a spent id is refused. <see cref="Unbind(uint)"/> is the
/// object-disposal owner: it removes the entry, spends the id and records the route id as
/// unloaded. <see cref="MarkUnloaded(string)"/> declares a route id known but not live
/// (a sector that did not load); it never synthesizes an id. A reload of an unloaded
/// route id binds a new generation above the spent ids. The ledger is rebuilt by the
/// scene load; its ids come from the restored identity floor, so a save/restore round
/// trip keeps the ceiling consistent (<see cref="ValidatePoolCeiling"/>). Persisting the
/// ledger itself with the native graph is package C / I4.</para>
///
/// <para><b>Refusals.</b> Unknown, unloaded, replaced, wrong-native-class, Track,
/// Buildable's named-trigger branch and the <c>+0x220</c> attachment branch are refused
/// by name. Nothing here substitutes a fitted position or a neighbouring object.</para>
public sealed class NativeMapObjectIdentityMap
{
    /// <summary>Base of the port's scene-load object handles. The high ASCII tag ("MO")
    /// keeps a handle from ever looking like an allocated native identity (which is a
    /// small ordinal from the identity pool).</summary>
    public const uint SceneHandleBase = 0x4D4F0001u;

    /// <summary>The result of <see cref="Bind"/> / <see cref="BindNew"/>.</summary>
    public enum BindOutcome
    {
        /// <summary>The route id had no live entry and now has one.</summary>
        Bound,
        /// <summary>A newer live generation replaced the previous binding of this route id.</summary>
        Rebound,
        /// <summary>The exact same (pointer, id) was already bound; only its pose/class was refreshed.</summary>
        Unchanged,
    }

    /// <summary>The decoded script target class families. A family selects the native GS
    /// cast the setter performs: Trackside <c>0x208</c>, JunctionBase <c>0xfffffffe</c>,
    /// Buildable and Track.</summary>
    public enum ScriptTargetFamily { Trackside, Junction, Buildable, Track, Unsupported }

    /// <summary>One live scene-load ledger entry. <see cref="Generation"/> counts the
    /// bindings this route id has had (1 for the first live object, 2 for a reload or a
    /// duplicate whose newest generation won).</summary>
    public readonly record struct Entry(string RouteObjectId, uint Pointer, uint NativeId,
        NativeSpatialPosition Pose, string NativeClass, int Generation, uint JunctionNodeWord)
    {
        /// <summary>The decoded Trackside cast family (native class 0x208 and below). A
        /// MOSignal/MOTrackside/MOCrossing/MOTrackMark/MOTurntable object is accepted by
        /// the Trackside setter's cast.</summary>
        public bool IsTracksideFamily => NativeClass is "MOSignal" or "MOTrackside"
            or "MOCrossing" or "MOTrackMark" or "MOTurntable" or "MOBuildable";
        /// <summary>The decoded JunctionBase cast family (cast 0xfffffffe).</summary>
        public bool IsJunction => NativeClass is "MOJunction" or "MOSWTAttachedJunction";
        /// <summary>The Buildable overload's named-trigger object class.</summary>
        public bool IsBuildable => NativeClass == "MOBuildable";
        /// <summary>The Trackside/JunctionBase setter's word0: the object pointer for the
        /// Trackside cast; the primary MapObject pointer read from the embedded
        /// JunctionBase receiver's <c>+0x4c</c> for the JunctionBase cast. The
        /// MOJunction receiver is primary+0x404; primary+0x4c is a different field.
        /// The compatibility field name <c>JunctionNodeWord</c> is retained.</summary>
        public uint TargetWord0 => IsJunction ? JunctionNodeWord : Pointer;
    }

    /// <summary>The decoded setter record words (+0x21c / +0x220 / +0x224). Only the
    /// Trackside and JunctionBase overloads are representable; the Buildable word1 is a
    /// retained named-trigger reference and the Track word2 is a TrackGraphLine pointer,
    /// so both are refused by <see cref="SetterWords"/> rather than faked.</summary>
    public readonly record struct TargetRecord(uint Word0, uint Word1, uint Word2);

    private readonly Dictionary<string, Entry> live = new(StringComparer.Ordinal);
    private readonly Dictionary<uint, string> byPointer = [];
    private readonly Dictionary<uint, string> byNativeId = [];
    private readonly HashSet<uint> spentIds = [];
    private readonly HashSet<string> unloaded = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> generations = new(StringComparer.Ordinal);
    private uint nextSceneHandle = SceneHandleBase;

    /// <summary>Live ledger entries, keyed by authored route-object id.</summary>
    public IReadOnlyDictionary<string, Entry> Live => live;
    /// <summary>How many route ids have a live binding.</summary>
    public int Count => live.Count;
    /// <summary>How many route ids are declared known but unloaded.</summary>
    public int UnloadedCount => unloaded.Count;
    /// <summary>How many distinct native ids can never be reissued: the disposed/replaced
    /// ids plus the live ids currently in use.</summary>
    public int SpentCount => spentIds.Count + live.Count;
    /// <summary>How many successful Bind calls created a live entry.</summary>
    public int Bindings { get; private set; }
    /// <summary>How many Bind calls replaced an older live generation.</summary>
    public int Rebindings { get; private set; }
    /// <summary>How many Unbind calls removed a live entry.</summary>
    public int Unbinds { get; private set; }

    /// <summary>The scene-load construction's bind entry point: mints the port's opaque
    /// 32-bit object handle for a real placed object and records the entry. The id is the
    /// caller's (single identity pool) id; this owner never allocates one.</summary>
    public BindOutcome BindNew(string routeObjectId, uint nativeId, NativeSpatialPosition pose,
        string nativeClass, uint junctionNodeWord = 0)
    {
        uint handle = nextSceneHandle;
        if (handle == uint.MaxValue)
            throw new InvalidOperationException("Scene-load object handle sequence exhausted.");
        nextSceneHandle = handle + 1;
        return Bind(routeObjectId, handle, nativeId, pose, nativeClass, junctionNodeWord);
    }

    /// <summary>Record one live scene object. <paramref name="nativePointer"/> must be the
    /// native 32-bit MapObject pointer word; <paramref name="nativeId"/> its +0x10 ordinal
    /// from the single identity table. The newest live generation wins on a duplicate.</summary>
    public BindOutcome Bind(string routeObjectId, uint nativePointer, uint nativeId,
        NativeSpatialPosition pose, string nativeClass, uint junctionNodeWord = 0)
    {
        ArgumentException.ThrowIfNullOrEmpty(routeObjectId);
        ArgumentException.ThrowIfNullOrEmpty(nativeClass);
        if (nativePointer == 0)
            throw new ArgumentOutOfRangeException(nameof(nativePointer),
                "A native MapObject pointer is never zero; zero is the empty-clear argument.");
        if (nativeId == 0)
            throw new ArgumentOutOfRangeException(nameof(nativeId),
                "A map-object identity is an allocated ordinal and never zero.");
        if (!float.IsFinite(pose.X) || !float.IsFinite(pose.Y) || !float.IsFinite(pose.Z))
            throw new InvalidDataException(
                "Scene object '" + routeObjectId + "' has a non-finite +0x68 pose.");
        if (byPointer.TryGetValue(nativePointer, out string? pointerOwner) &&
            !string.Equals(pointerOwner, routeObjectId, StringComparison.Ordinal))
            throw new InvalidDataException(
                "Native MapObject pointer 0x" + nativePointer.ToString("X8") +
                " is already bound to route object '" + pointerOwner + "'; a pointer names one object.");
        if (byNativeId.TryGetValue(nativeId, out string? idOwner) &&
            !string.Equals(idOwner, routeObjectId, StringComparison.Ordinal))
            throw new InvalidDataException(
                "Native map-object identity " + nativeId + " is already live on route object '" +
                idOwner + "'; two live objects cannot share the +0x10 ordinal.");
        if (spentIds.Contains(nativeId))
            throw new InvalidDataException(
                "Native map-object identity " + nativeId + " was already spent by a disposed " +
                "or replaced scene object; ids are never reissued.");

        BindOutcome outcome;
        if (live.TryGetValue(routeObjectId, out Entry previous))
        {
            if (previous.Pointer == nativePointer && previous.NativeId == nativeId)
            {
                live[routeObjectId] = previous with
                {
                    Pose = pose,
                    NativeClass = nativeClass,
                    JunctionNodeWord = junctionNodeWord,
                };
                return BindOutcome.Unchanged;
            }
            if (previous.Pointer == nativePointer || previous.NativeId == nativeId)
                // An object keeps its own pointer and its own +0x10 id for life. A rebind
                // that keeps one and changes the other is either an id reissued to a new
                // object (forbidden) or a pointer repointed at a new id (the original never
                // rewrites an object's ordinal), so it is refused rather than reinterpreted.
                throw new InvalidDataException(
                    "The scene-load rebind of route object '" + routeObjectId + "' changes only " +
                    (previous.Pointer == nativePointer
                        ? "the native map-object identity (was " + previous.NativeId + ", now " +
                          nativeId + ")"
                        : "the native MapObject pointer and keeps identity " + nativeId) +
                    ". An object keeps its own pointer and +0x10 id; ids are never reissued and " +
                    "a new scene-load generation must change both.");
            // Newest live generation wins: unindex the old object and spend its id. Its
            // pointer stops resolving; the ledger never reissues the id.
            RemoveIndices(previous);
            spentIds.Add(previous.NativeId);
            Rebindings++;
            outcome = BindOutcome.Rebound;
        }
        else
        {
            Bindings++;
            outcome = BindOutcome.Bound;
        }
        unloaded.Remove(routeObjectId);
        int generation = generations.TryGetValue(routeObjectId, out int previousGeneration)
            ? previousGeneration + 1
            : 1;
        generations[routeObjectId] = generation;
        var entry = new Entry(routeObjectId, nativePointer, nativeId, pose, nativeClass,
            generation, junctionNodeWord);
        live[routeObjectId] = entry;
        byPointer[nativePointer] = routeObjectId;
        byNativeId[nativeId] = routeObjectId;
        return outcome;
    }

    /// <summary>The live entry for a route id, or false. An unloaded/unknown id is false,
    /// not a synthesized entry.</summary>
    public bool TryEntry(string routeObjectId, out Entry entry)
    {
        ArgumentException.ThrowIfNullOrEmpty(routeObjectId);
        return live.TryGetValue(routeObjectId, out entry);
    }

    /// <summary>Native pointer -> authored route-object id for a live object.</summary>
    public bool TryFromPointer(uint nativePointer, out string routeObjectId)
    {
        if (byPointer.TryGetValue(nativePointer, out string? id))
        {
            routeObjectId = id;
            return true;
        }
        routeObjectId = "";
        return false;
    }

    /// <summary>Native +0x10 id -> authored route-object id for a live object.</summary>
    public bool TryFromNativeId(uint nativeId, out string routeObjectId)
    {
        if (byNativeId.TryGetValue(nativeId, out string? id))
        {
            routeObjectId = id;
            return true;
        }
        routeObjectId = "";
        return false;
    }

    /// <summary>The route id's own +0x68 pose. A route id with no live object answers
    /// false: unloaded and unknown never get a fitted position.</summary>
    public bool TryPose(string routeObjectId, out NativeSpatialPosition pose)
    {
        ArgumentException.ThrowIfNullOrEmpty(routeObjectId);
        if (live.TryGetValue(routeObjectId, out Entry entry))
        {
            pose = entry.Pose;
            return true;
        }
        pose = default;
        return false;
    }

    /// <summary>The route id's native +0x10 id. A route id with no live object answers
    /// false (an unloaded object has no native id to publish).</summary>
    public bool TryIdentity(string routeObjectId, out uint nativeId)
    {
        ArgumentException.ThrowIfNullOrEmpty(routeObjectId);
        if (live.TryGetValue(routeObjectId, out Entry entry))
        {
            nativeId = entry.NativeId;
            return true;
        }
        nativeId = 0;
        return false;
    }

    /// <summary>The live entry for a route id. Unknown and unloaded are distinct named
    /// refusals: an unknown id was never placed, an unloaded id was placed and its native
    /// object is gone (the native equivalent of the empty-clear argument).</summary>
    public Entry Resolve(string routeObjectId)
    {
        ArgumentException.ThrowIfNullOrEmpty(routeObjectId);
        if (live.TryGetValue(routeObjectId, out Entry entry))
            return entry;
        if (unloaded.Contains(routeObjectId))
            throw new InvalidOperationException(
                "Route object '" + routeObjectId + "' is unloaded: no live native MapObject " +
                "exists in this scene, so there is no +0x10 identity to publish. Refusing to " +
                "synthesize one (the native equivalent is the empty-clear setter branch).");
        throw new KeyNotFoundException(
            "No native map-object identity is in the scene-load ledger for route object '" +
            routeObjectId + "': it was never placed or registered by the scene load.");
    }

    /// <summary>The generation count for a route id (0 when never bound).</summary>
    public int GenerationOf(string routeObjectId)
    {
        ArgumentException.ThrowIfNullOrEmpty(routeObjectId);
        return generations.TryGetValue(routeObjectId, out int generation) ? generation : 0;
    }

    /// <summary>Whether an id can never be reissued: spent by a disposed/replaced object,
    /// or still live on its current object.</summary>
    public bool IsSpent(uint nativeId) => spentIds.Contains(nativeId) ||
        byNativeId.ContainsKey(nativeId);

    /// <summary>Whether a route id is explicitly known and unloaded.</summary>
    public bool IsUnloaded(string routeObjectId)
    {
        ArgumentException.ThrowIfNullOrEmpty(routeObjectId);
        return unloaded.Contains(routeObjectId);
    }

    /// <summary>Scene-object disposal: remove the live entry, keep its id spent and record
    /// the route id as unloaded. The native destroy path has no live MapObject afterwards,
    /// so reusing the id would collide with the object that used to own it.</summary>
    public bool Unbind(uint nativePointer)
    {
        if (!byPointer.TryGetValue(nativePointer, out string? routeObjectId))
            return false;
        var entry = live[routeObjectId];
        RemoveIndices(entry);
        live.Remove(routeObjectId);
        spentIds.Add(entry.NativeId);
        unloaded.Add(routeObjectId);
        Unbinds++;
        return true;
    }

    /// <summary>Declare a route id known but not loaded. A live object cannot be marked
    /// unloaded: disposal must <see cref="Unbind(uint)"/> first, so the ledger cannot hold
    /// two contradictory states for one route id.</summary>
    public bool MarkUnloaded(string routeObjectId)
    {
        ArgumentException.ThrowIfNullOrEmpty(routeObjectId);
        if (live.ContainsKey(routeObjectId))
            throw new InvalidOperationException(
                "Route object '" + routeObjectId + "' still has a live scene-load binding; " +
                "Unbind the object before marking it unloaded.");
        return unloaded.Add(routeObjectId);
    }

    /// <summary>The script target class family of a decoded native setter cast. Null or an
    /// unknown class is <see cref="ScriptTargetFamily.Unsupported"/>; the caller decides
    /// whether that means the pose branch (no class) or a refusal (named class).</summary>
    public static ScriptTargetFamily FamilyOf(string? scriptClass) => scriptClass switch
    {
        null or "" => ScriptTargetFamily.Unsupported,
        "Track" or "TrackGraphLine" => ScriptTargetFamily.Track,
        "Buildable" or "MOBuildable" => ScriptTargetFamily.Buildable,
        "JunctionBase" or "Junction" or "MOJunction" or "MOSWTAttachedJunction" =>
            ScriptTargetFamily.Junction,
        "Trackside" or "Signal" or "Crossing" or "TrackMark" or "Trackmark" or "Turntable"
            or "MOSignal" or "MOTrackside" or "MOCrossing" or "MOTrackMark" or "MOTurntable"
            => ScriptTargetFamily.Trackside,
        _ => ScriptTargetFamily.Unsupported,
    };

    /// <summary>Resolve a script target's route id through the ledger with the native
    /// cast family the setter would perform. Refuses by name: Track targets (no
    /// route-object id), Buildable (named-trigger 0x789634 / +0x220 attachment branch),
    /// unknown classes, the +0x220 attachment branch, unknown/unloaded route ids, and a
    /// ledger object whose native class the cast would reject.</summary>
    public Entry ResolveScriptTarget(string? scriptClass, string routeObjectId,
        bool attachmentBranch = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(routeObjectId);
        if (attachmentBranch)
            throw new NotSupportedException(
                "The script target '" + routeObjectId + "' takes the native +0x220 attachment " +
                "branch (Buildable word1 retained trigger reference). That branch has no pose " +
                "producer and no attachment owner in the port; refusing it by name.");
        ScriptTargetFamily family = FamilyOf(scriptClass);
        switch (family)
        {
            case ScriptTargetFamily.Track:
                throw new NotSupportedException(
                    "A Track script target ('" + routeObjectId + "') has no route-object id: " +
                    "the native Track setter stores a TrackGraphLine* in +0x224, not a " +
                    "MapObject. Refusing to treat it as an identity target.");
            case ScriptTargetFamily.Buildable:
                throw new NotSupportedException(
                    "A Buildable script target ('" + routeObjectId + "') needs the decoded " +
                    "named-trigger lookup 0x789634, which reads a second script string " +
                    "argument through a live VM argument frame; the port has no such frame, " +
                    "and word1's +0x220 attachment branch has no pose producer. Refusing it " +
                    "by name instead of substituting a fitted position.");
            case ScriptTargetFamily.Unsupported:
                throw new NotSupportedException(
                    "Script target class '" + (scriptClass ?? "(none)") + "' for route object '" +
                    routeObjectId + "' has no decoded native MapObject cast (Trackside 0x208 / " +
                    "JunctionBase 0xfffffffe / Buildable / Track); refusing it by name.");
        }
        Entry entry = Resolve(routeObjectId);
        if (family == ScriptTargetFamily.Junction && !entry.IsJunction)
            throw new NotSupportedException(
                "Script JunctionBase target '" + routeObjectId + "' resolves to native class " +
                entry.NativeClass + "; the JunctionBase cast (0xfffffffe) would fail and the " +
                "native setter would leave the previous target in place. Refusing rather than " +
                "retargeting a different object.");
        if (family == ScriptTargetFamily.Trackside && !entry.IsTracksideFamily)
            throw new NotSupportedException(
                "Script Trackside target '" + routeObjectId + "' resolves to native class " +
                entry.NativeClass + "; the Trackside cast (0x208) would fail. Refusing rather " +
                "than retargeting a different object.");
        return entry;
    }

    /// <summary>The decoded setter record words for an identity target. Trackside word0 is
    /// the object pointer; JunctionBase word0 is the junction's +0x4c node word; both keep
    /// word1/word2 zero. Buildable (retained trigger word1) and Track (area pointer word2)
    /// are refused by name because the port has no owner for those words.</summary>
    public static TargetRecord SetterWords(Entry entry)
    {
        if (entry.IsBuildable)
            throw new NotSupportedException(
                "Buildable target '" + entry.RouteObjectId + "' stores a retained named-trigger " +
                "reference in +0x220; no VM argument frame exists to resolve it. Refusing the " +
                "word rather than claiming word1 = 0.");
        if (entry.IsJunction)
        {
            if (entry.JunctionNodeWord == 0)
                throw new InvalidDataException(
                    "Junction target '" + entry.RouteObjectId + "' has no +0x4c node word; the " +
                    "JunctionBase ctor word0 is that field, so it cannot be recorded.");
            return new TargetRecord(entry.JunctionNodeWord, 0, 0);
        }
        return new TargetRecord(entry.Pointer, 0, 0);
    }

    /// <summary>Save/restore: the ledger's ids come from the identity pool, so a saved
    /// ceiling must cover every id the ledger has ever handed to a live object. A ceiling
    /// below that is the pool's rewind and would let a later allocation collide with an
    /// object the previous save already named.</summary>
    public void ValidatePoolCeiling(uint ceiling)
    {
        uint highest = 0;
        foreach (Entry entry in live.Values)
            if (entry.NativeId > highest) highest = entry.NativeId;
        foreach (uint spent in spentIds)
            if (spent > highest) highest = spent;
        if (highest != 0 && ceiling <= highest)
            throw new InvalidDataException(
                "Identity pool ceiling " + ceiling + " does not cover the scene-load ledger's " +
                "highest id " + highest + "; refusing a rewind that would reissue a map-object " +
                "identity.");
    }

    /// <summary>The decoded native pose: native (x, y, z) = authored GL (x, -z, y), folded
    /// into the 720 m sector grid exactly as the window's live-camera owner does. This is
    /// the object's own +0x68 pose from its real placed world_pos, never a nearest-track
    /// fit. The five captured fixtures round-trip exactly: id 477 -> (214.2376, 374.1845,
    /// 0.63486), id 34 -> (76.33, 172.0, 16.57), id 4 -> (357.35, 206.03, 4.09),
    /// id 150 -> (570.0, 390.0, 7.119), id 379 -> (75.0, 635.0, 26.11).</summary>
    public static NativeSpatialPosition PoseFromAuthoredWorldPosition(IReadOnlyList<float> world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (world.Count < 3)
            throw new InvalidDataException(
                "A placed scene object carries no world_pos triple, so its native +0x68 pose " +
                "cannot be derived; no position is invented.");
        float nx = world[0];
        float ny = -world[2];
        float nz = world[1];
        if (!float.IsFinite(nx) || !float.IsFinite(ny) || !float.IsFinite(nz))
            throw new InvalidDataException("A placed scene object has a non-finite world_pos.");
        int sectorX = (int)MathF.Floor(nx / 720f);
        int sectorY = (int)MathF.Floor(ny / 720f);
        return new NativeSpatialPosition((short)sectorX, (short)sectorY,
            nx - sectorX * 720f, ny - sectorY * 720f, nz);
    }

    /// <summary>The native MapObject class an authored trackside kind constructs. Only the
    /// classes the capture proved own a +0x10 id are mapped; a kind with no decoded native
    /// class (scenery-base, camera, train records, junction levers) is refused by name.</summary>
    public static string NativeClassForAuthoredKind(string kind) => kind switch
    {
        "signal" => "MOSignal",
        "trackside" or "decoration" => "MOTrackside",
        "trackmark" or "trigger" or "speedboard" => "MOTrackside",
        "crossing" => "MOCrossing",
        "junction" => "MOJunction",
        "turntable" => "MOTurntable",
        "buildable" => "MOBuildable",
        _ => throw new NotSupportedException(
            "Authored trackside kind '" + kind + "' has no decoded native MapObject class with " +
            "a +0x10 identity; refusing to invent one."),
    };

    private void RemoveIndices(Entry entry)
    {
        byPointer.Remove(entry.Pointer);
        byNativeId.Remove(entry.NativeId);
    }
}
