using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets
{
    public sealed partial class AuthoredRouteData
    {
        internal IReadOnlyDictionary<uint, string> ReadHighlandJunctionHashes98(byte[] original)
            => RequireHighlandTrackSource98(original).Where(row => row.Value.PayloadBytes == 170 &&
                Knots[row.Key].Handles.Count(id => id != uint.MaxValue) == 3).ToFrozenDictionary(row => row.Key,
                row => Convert.ToHexString(SHA256.HashData(original.AsSpan(row.Value.HeaderOffset,
                    row.Value.PayloadBytes + 20))).ToLowerInvariant());
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed record SurveyorHighlandJunctionEdit98(uint Actor, uint Knot, sbyte Before, sbyte After, string SourceRecordSha256);

    public sealed record SurveyorHighlandJunctionEdits98(string TrackSha256, string? ProfileSha256,
        SurveyorHighlandJunctionEdit98[] Route, SurveyorHighlandJunctionEdit98[] Profile);

    public sealed partial class SurveyorAuthoring93
    {
        internal SurveyorHighlandJunctionEdits98? HighlandJunctions98 => _document.HighlandJunctions98;

        internal void CommitHighlandJunction98(SurveyorScope93 scope, SurveyorHighlandJunctionEdit98 edit)
        {
            Permit(scope);
            var old = HighlandJunctions98;
            var route = old?.Route ?? Array.Empty<SurveyorHighlandJunctionEdit98>();
            var profile = old?.Profile ?? Array.Empty<SurveyorHighlandJunctionEdit98>();
            var bank = (scope == SurveyorScope93.Route ? route : profile).Where(row => row.Actor != edit.Actor);
            if (edit.Before != edit.After) bank = bank.Append(edit);
            var rows = bank.OrderBy(row => row.Knot).ToArray();
            if (scope == SurveyorScope93.Route) route = rows;
            else profile = rows;
            var state = route.Length == 0 && profile.Length == 0 ? null : new SurveyorHighlandJunctionEdits98(
                HighlandProfile4Placement98.TrackSha, profile.Length == 0 ? null : _document.SourceSha256, route, profile);
            Commit(_document with { HighlandJunctions98 = state }, scope == SurveyorScope93.Route
                ? "Change route junction direction" : "Change session junction direction");
        }
    }

    internal sealed class SurveyorHighlandJunctionBank98
    {
        internal sealed record Target(uint Actor, uint Knot, byte Layer, uint Handle, bool Forward, Vector3 Position, Vector3 Axis, string Name);

        private const string RouteLayerSha = "9747d09e910e3671ea1fb3bd027d9c11ba8e58cf52dde9f5ed2b146479f1553f";
        private readonly byte[] _original;
        private readonly AuthoredRouteData _source;
        private readonly SurveyorAuthoring93 _authoring;
        private readonly IReadOnlyDictionary<uint, string> _routeHashes;
        private readonly IReadOnlyDictionary<uint, string> _profileHashes;
        private readonly IReadOnlyDictionary<uint, sbyte> _profileBranches;
        internal IReadOnlyDictionary<uint, Target> Targets { get; }

        internal SurveyorHighlandJunctionBank98(byte[] original, string mapDirectory, SurveyorAuthoring93 authoring)
        {
            var document = authoring.Snapshot();
            if (document.RouteId != HighlandProfile4Placement98.RouteKuid)
                throw new InvalidDataException("Highland junction editing requires the exact route identity.");
            _original = (byte[])original.Clone();
            _source = AuthoredRouteData.Read(_original, HighlandProfile4Placement98.TrackSha);
            _authoring = authoring;
            _routeHashes = _source.ReadHighlandJunctionHashes98(_original);
            Targets = ReadTargets(mapDirectory);

            var profileHashes = new Dictionary<uint, string>();
            _profileBranches = new Dictionary<uint, sbyte>();
            if (document.SessionId == HighlandProfile4Placement98.ProfileKuid)
            {
                if (document.SourceSha256 != HighlandProfile4Placement98.ProfileSha)
                    throw new InvalidDataException("Highland session junctions require the exact Steaming Chips profile.");
                string bank = Path.Combine(mapDirectory, HighlandProfile4Session98.Bank);
                byte[] entry = PreparedLocalVehicleStore98.Read(Path.Combine(bank, "entry.json"), 64 * 1024, HighlandProfile4Placement98.EntrySha);
                _ = PreparedLocalVehicleStore98.Read(Path.Combine(bank, "profile.dat"), 64 * 1024, HighlandProfile4Placement98.ProfileSha);
                _profileBranches = HighlandProfile4Points98.Read(bank, _source, entry, profileHashes);
            }
            _profileHashes = profileHashes.ToFrozenDictionary();
            ValidateEdits();
        }

        private IReadOnlyDictionary<uint, Target> ReadTargets(string directory)
        {
            byte[] layers = PreparedLocalVehicleStore98.Read(Path.Combine(directory, "native-source", "route", "mapfile.lyr"), 128, RouteLayerSha);
            if (!layers.AsSpan(0, 6).SequenceEqual(new byte[] { 4, 0, 0, 0, 1, 0 }))
                throw new InvalidDataException("Highland's original route layer layout differs.");
            byte layer = layers[5];
            using var windows = HighlandTrackTargets98.ReadEditorJunctionSource98(directory);
            string pin = windows.RootElement.GetProperty("inputs").GetProperty("source_attachments.json").GetString()!;
            using var placements = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(directory, "source_attachments.json"), 1024 * 1024, pin));
            var levers = placements.RootElement.GetProperty("instances").EnumerateArray().Where(row => Text(row, "tag") == "bOnj")
                .ToDictionary(row => Word(row, "recordId"));
            var native = _source.OpenHighlandDriverGraph98();
            var knots = new HashSet<uint>();
            var targets = new Dictionary<uint, Target>();
            foreach (var row in windows.RootElement.GetProperty("junctions").EnumerateArray())
            {
                uint actor = Word(row, "recordId"), knot = Word(row, "knot"), handle = Word(row, "sourceHandle");
                uint distance = Word(row, "sourceDistanceBits");
                bool forward = row.GetProperty("forward").GetBoolean();
                if (!levers.Remove(actor, out var lever) || Word(lever, "resolvedHandle") != handle ||
                    Word(lever, "distanceWord") != distance || lever.GetProperty("resolvedForward").GetBoolean() != forward ||
                    Text(lever, "native_source_member") != Text(row, "nativeMember") ||
                    Text(lever, "frameSha256") != Text(row, "frameSha256") || Text(lever, "sourceKuid") != Text(row, "wireKuid") ||
                    !native.TryLength(checked((int)handle), out float length) || !NativeJunctionDisplay.TryResolveKnot(_source,
                        handle, BitConverter.UInt32BitsToSingle(distance), forward, length, out uint resolved) ||
                    resolved != knot || !_routeHashes.ContainsKey(knot) || !knots.Add(knot))
                    throw new InvalidDataException("A Highland editor lever has no exact source actor and point.");

                var position = Point(lever, "position");
                float yaw = lever.GetProperty("rotation").GetSingle();
                if (position != Point(row, "worldPosition") || !float.IsFinite(yaw) || Text(lever, "name") != Text(row, "name"))
                    throw new InvalidDataException("Highland editor lever pose differs from its authored placement.");
                targets.Add(actor, new(actor, knot, layer, handle, forward, position, Matrix4.CreateRotationY(yaw).Row0.Xyz, Text(row, "name")));
            }
            if (targets.Count != 70 || levers.Count != 0)
                throw new InvalidDataException("Incomplete original Highland editor lever population.");
            return targets.ToFrozenDictionary();
        }

        internal bool CanEdit(uint actor, SurveyorScope93 scope) => Targets.TryGetValue(actor, out var item) &&
            (scope == SurveyorScope93.Route || scope == SurveyorScope93.Session && _profileHashes.ContainsKey(item.Knot));

        internal sbyte Read(uint actor, SurveyorScope93 scope)
        {
            var item = Targets[actor];
            if (scope == SurveyorScope93.Session && _profileBranches.TryGetValue(item.Knot, out sbyte profile))
                return Changes(SurveyorScope93.Session).FirstOrDefault(row => row.Actor == actor)?.After ?? profile;
            return Changes(SurveyorScope93.Route).FirstOrDefault(row => row.Actor == actor)?.After ?? _source.Knots[item.Knot].SelectedBranch;
        }

        internal bool Cycle(uint actor, SurveyorScope93 scope)
        {
            if (!CanEdit(actor, scope)) throw new InvalidOperationException("That lever has no writable original junction in this bank.");
            var point = Targets[actor];
            var knot = _source.Knots[point.Knot];
            sbyte branch = Read(actor, scope);
            sbyte next = NativeJunctionBranch.Cycle(knot.Handles, knot.Groups, branch);
            if (next == branch) return false;
            var (before, hash) = Stamp(point.Knot, scope);
            _authoring.CommitHighlandJunction98(scope, new(actor, point.Knot, before, next, hash));
            return true;
        }

        internal IReadOnlyDictionary<uint, sbyte> EffectiveBranches(SurveyorScope93 scope)
        {
            if (!Enum.IsDefined(scope)) throw new ArgumentOutOfRangeException(nameof(scope));
            ValidateEdits();
            var effective = Changes(SurveyorScope93.Route).ToDictionary(row => row.Knot, row => row.After);
            if (scope == SurveyorScope93.Session)
            {
                foreach (var (knot, branch) in _profileBranches) effective[knot] = branch;
                foreach (var row in Changes(SurveyorScope93.Session)) effective[row.Knot] = row.After;
            }
            return effective.ToFrozenDictionary();
        }

        internal NativeAuthoredTrackRoute OpenGraph(SurveyorScope93 scope)
        {
            var delta = JsonSerializer.SerializeToElement(new
            {
                schema = "trainzlab-highland-route-junction-delta/1",
                routeKuid = HighlandProfile4Placement98.RouteKuid,
                sourceTrackSha256 = HighlandProfile4Placement98.TrackSha,
                junctions = EffectiveBranches(scope).OrderBy(row => row.Key).Where(row => row.Value != _source.Knots[row.Key].SelectedBranch)
                    .Select(row => new { knot = row.Key, before = _source.Knots[row.Key].SelectedBranch, after = row.Value,
                        sourceRecordSha256 = _routeHashes[row.Key] }).ToArray()
            });
            return _source.OpenHighlandGraphWithJunctionDelta98(_original, delta);
        }

        private IEnumerable<SurveyorHighlandJunctionEdit98> Changes(SurveyorScope93 scope)
            => (scope == SurveyorScope93.Route ? _authoring.HighlandJunctions98?.Route : _authoring.HighlandJunctions98?.Profile)
                ?? Array.Empty<SurveyorHighlandJunctionEdit98>();

        private (sbyte Branch, string Hash) Stamp(uint knot, SurveyorScope93 scope) => scope == SurveyorScope93.Route
            ? (_source.Knots[knot].SelectedBranch, _routeHashes[knot]) : (_profileBranches[knot], _profileHashes[knot]);

        private void ValidateEdits()
        {
            foreach (var scope in new[] { SurveyorScope93.Route, SurveyorScope93.Session })
                foreach (var row in Changes(scope))
                    if (!CanEdit(row.Actor, scope) || Targets[row.Actor].Knot != row.Knot ||
                        Stamp(row.Knot, scope) != (row.Before, row.SourceRecordSha256))
                        throw new InvalidDataException("Saved Highland junction edit differs from its original actor, point or bank.");
        }

        internal static void ValidateDocument(SurveyorAuthoringDocument93 source, SurveyorHighlandJunctionEdits98 edits)
        {
            if (source.RouteId != HighlandProfile4Placement98.RouteKuid || edits.TrackSha256 != HighlandProfile4Placement98.TrackSha ||
                edits.Route is null || edits.Profile is null || edits.Route.Length + edits.Profile.Length == 0 ||
                (edits.Profile.Length == 0 ? edits.ProfileSha256 is not null :
                    source.SessionId != HighlandProfile4Placement98.ProfileKuid ||
                    source.SourceSha256 != HighlandProfile4Placement98.ProfileSha || edits.ProfileSha256 != source.SourceSha256))
                throw new InvalidDataException("Highland junction save belongs to a different route or profile source.");
            foreach (var rows in new[] { edits.Route, edits.Profile })
            {
                var actors = new HashSet<uint>();
                uint? previous = null;
                if (rows.Length > 70) throw new InvalidDataException("Highland junction edit exceeds the original lever inventory.");
                foreach (var row in rows)
                {
                    if (row is null || !actors.Add(row.Actor) || (previous is uint knot && knot >= row.Knot) ||
                        row.Before is < 0 or > 1 || row.After is < 0 or > 1 || row.Before == row.After ||
                        row.SourceRecordSha256 is not { Length: 64 } hash || hash.Any(c => !Uri.IsHexDigit(c)))
                        throw new InvalidDataException("Invalid Highland junction edit record.");
                    previous = row.Knot;
                }
            }
        }

        private static uint Word(JsonElement row, string name) => row.GetProperty(name).GetUInt32();
        private static string Text(JsonElement row, string name) => row.GetProperty(name).GetString()!;
        private static Vector3 Point(JsonElement row, string name)
        {
            var values = row.GetProperty(name).EnumerateArray().Select(value => value.GetSingle()).ToArray();
            if (values.Length != 3 || values.Any(value => !float.IsFinite(value)))
                throw new InvalidDataException("Invalid Highland source lever position.");
            return new(values[0], values[1], values[2]);
        }
    }
}
