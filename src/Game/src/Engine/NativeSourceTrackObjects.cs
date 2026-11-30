using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Place the scene's authored trackside objects into the native source
/// registry, with their classification word taken from a caller-supplied source.
///
/// Why this is split out: the registry and the iterator were built from vehicles
/// only, so the signal consumer could never see a signal - the very objects its
/// classification word names. <see cref="TracksideObjectSource"/> already reads the
/// authored placements (id, kind, authored link and distance) and nothing in src/
/// fed them into the registry. This class does that join and refuses to invent the
/// one thing it cannot know.
///
/// The classification word (bit 0x1000 signal, 0x8000 blocking, 0x1 returned, ...)
/// has NO producer in the recovered code: an exhaustive scan of every store to the
/// word finds only the restriction, seeking and consist refreshes, nothing sets 0x1,
/// 0x1000, 0x8000, 0x40000 or 0x100000, and the aspect path never touches it. The
/// word therefore has to arrive with the object, so this factory takes it as
/// <c>Func&lt;TracksideObject, ulong?&gt;</c>: an object whose word is not supplied is
/// left unplaced and reported, never given a kind-derived guess. A caller that
/// supplies nothing places nothing and learns exactly why.
///
/// What is validated: ids are unique; each authored coordinate references an
/// authored link (the registry's own node domain, not a tessellated edge); an object
/// whose handle is outside the authored route is refused and reported. What is NOT
/// done here: insertion order into the node lists is the registry's job and needs the
/// live route; classification words are never combined with the vehicle bit.</summary>
public static class NativeSourceTrackObjects
{
    public sealed record Result(
        IReadOnlyDictionary<string, NativeTrackObjectRegistry.Entry> Entries,
        IReadOnlyDictionary<string, ulong> Classifications,
        IReadOnlyList<TracksideObject> Placed,
        IReadOnlyList<TracksideObject> Unclassified,
        IReadOnlyList<TracksideObject> Foreign);

    /// <summary>Build the registry entries and classification words for the authored
    /// trackside objects. <paramref name="classification"/> is required and is the only
    /// source of a word: null means "not supplied", not "zero".</summary>
    public static Result Build(AuthoredRouteData source,
        IReadOnlyList<TracksideObject> objects,
        Func<TracksideObject, ulong?> classification)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(objects);
        ArgumentNullException.ThrowIfNull(classification);
        var entries = new Dictionary<string, NativeTrackObjectRegistry.Entry>(StringComparer.Ordinal);
        var classifications = new Dictionary<string, ulong>(StringComparer.Ordinal);
        var placed = new List<TracksideObject>();
        var unclassified = new List<TracksideObject>();
        var foreign = new List<TracksideObject>();
        foreach (var actor in objects)
        {
            if (string.IsNullOrEmpty(actor.Id))
                throw new InvalidDataException("A trackside object has no authored id.");
            if (entries.ContainsKey(actor.Id) || classifications.ContainsKey(actor.Id))
                throw new InvalidDataException(
                    "Duplicate authored trackside object id '" + actor.Id + "'.");
            if (actor.Coordinate.Edge < 0 ||
                !source.Links.ContainsKey((uint)actor.Coordinate.Edge))
            {
                // The application edge is not the authored link: refusing here is what
                // keeps a fitted domain out of the registry.
                foreign.Add(actor);
                continue;
            }
            if (!float.IsFinite(actor.Coordinate.Distance))
                throw new InvalidDataException(
                    "Trackside object '" + actor.Id + "' has a non-finite authored distance.");
            if (classification(actor) is not { } word)
            {
                unclassified.Add(actor);
                continue;
            }
            entries[actor.Id] = new NativeTrackObjectRegistry.Entry
            {
                Coordinate = actor.Coordinate,
                HasRegistry = true,
            };
            classifications[actor.Id] = word;
            placed.Add(actor);
        }
        return new(entries, classifications, placed, unclassified, foreign);
    }

    /// <summary>Merge the placed objects' words with the vehicle population for the
    /// iterator's classification table. The vehicle bit is set for members because
    /// that is what the registry already states about them; object words are copied
    /// exactly as supplied.</summary>
    public static IReadOnlyDictionary<string, ulong> MergeClassifications(
        IReadOnlyList<TrainVehicle> members,
        IReadOnlyDictionary<string, ulong> objectClassifications)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(objectClassifications);
        var merged = new Dictionary<string, ulong>(StringComparer.Ordinal);
        foreach (TrainVehicle car in members)
            merged[car.SourceKey] = 1UL;
        foreach (var pair in objectClassifications)
        {
            if (merged.ContainsKey(pair.Key))
                throw new InvalidDataException(
                    "A trackside object id collides with a vehicle source key: " + pair.Key);
            merged[pair.Key] = pair.Value;
        }
        return merged;
    }
}
