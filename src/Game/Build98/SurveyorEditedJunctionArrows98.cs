#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine
{
    internal sealed record SurveyorJunctionArrowSource98(int Knot, sbyte State, bool Selected,
        int Count, int Rank, Vector3 Branch, Vector3 Position, Vector3 Transverse,
        JunctionOverlay.NamedJunction? Lever, string? Name = null);

    public sealed partial class JunctionOverlay
    {
        private readonly Dictionary<int, (string Name, Vector3 Anchor)> _surveyorJunctionLabels98 = new();

        internal void BuildSurveyorBranches98(SurveyorEditorSession editor, Camera camera, int width, int height)
        {
            Arrows.Clear();
            Labels.Clear();
            _labelAtVertex.Clear();
            _surveyorJunctionLabels98.Clear();
            _namesMapped = false;
            FocusVertex = FocusIncoming = -1;
            FocusFromTrain = false;
            HelperIconScale98 = 1f;
            var view = camera.ViewMatrix * camera.ProjectionMatrix(width / (float)height);
            foreach (var source in editor.SurveyorJunctionArrows98(Named))
            {
                if ((source.Position - camera.Position).LengthSquared > ShowDistance97f2 * ShowDistance97f2)
                    continue;
                var arrow = BuildBranchArrow98(camera, view, width, height, source.Knot, -1,
                    source.State, -1, source.Selected, source.Position, source.Transverse,
                    source.Branch, source.Count, source.Rank, source.State);
                if (arrow is null) continue;
                Arrows.Add(arrow);
                if (source.Lever is { } lever) _labelAtVertex.TryAdd(source.Knot, lever);
                if ((source.Name ?? source.Lever?.Name) is { Length: > 0 } name)
                    _surveyorJunctionLabels98.TryAdd(source.Knot, (name, arrow.BaseAnchor));
            }
            foreach (var (knot, label) in _surveyorJunctionLabels98)
                BuildLabelAt98(camera, knot, label.Name, false, view, width, height, label.Anchor);
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        private (long Route, long Session, object? Factory, SurveyorProtectedJunction28[] Rows)? _stockJunctionRows98;

        private IReadOnlyList<SurveyorProtectedJunction28> StockJunctionRows98()
        {
            if (_stockJunctionRows98 is { } prior && prior.Route == _route.Generation &&
                prior.Session == _session.Generation && ReferenceEquals(prior.Factory, _junctionRecovery28))
                return prior.Rows;
            var rows = _route.ProtectedJunctions28(false).Concat(_session.ProtectedJunctions28(true)).ToArray();
            _stockJunctionRows98 = (_route.Generation, _session.Generation, _junctionRecovery28, rows);
            return rows;
        }

        private (long Revision, TrainzLab.Engine.Surveyor.Backend20.SurveyorSourcePacket20 Packet,
            IReadOnlyList<JunctionOverlay.NamedJunction> Names, SurveyorJunctionArrowSource98[] Arrows)? _junctionArrows98;

        internal IReadOnlyList<SurveyorJunctionArrowSource98> SurveyorJunctionArrows98(
            IReadOnlyList<JunctionOverlay.NamedJunction> names)
        {
            Thread();
            // A live terrain stroke updates the height and paint preview before
            // publishing a new track packet. Keep arrows on the visible track.
            var visibleTrack = _strokeDomain == Domain.Terrain && _terrain.InStroke
                ? _currentTrack18
                : CurrentSource20;
            if (visibleTrack is not { Source: { } route } packet) return Array.Empty<SurveyorJunctionArrowSource98>();
            if (_junctionArrows98 is { } prior && prior.Revision == Revision &&
                ReferenceEquals(prior.Packet, packet) && ReferenceEquals(prior.Names, names))
                return prior.Arrows;
            var arrows = EnumerateJunctionArrows98(names, packet, route).ToArray();
            _junctionArrows98 = (Revision, packet, names, arrows);
            return arrows;
        }

        private IEnumerable<SurveyorJunctionArrowSource98> EnumerateJunctionArrows98(
            IReadOnlyList<JunctionOverlay.NamedJunction> names,
            TrainzLab.Engine.Surveyor.Backend20.SurveyorSourcePacket20 packet, AuthoredRouteData route)
        {
            var labels = _junctionActors27.Count == 0 ? null :
                MiniMapActors98().Where(row => row.Category == "junctions").ToDictionary(row => row.Key, row => row.Name);
            foreach (var (key, actor) in _junctionActors27)
            {
                if ((LayerFlagsCached97f10(actor.Layer) & 4) != 0) continue;
                string name = labels?.GetValueOrDefault(key) ??
                    NativeMapSymbol.FallbackName(NativeMapNameFamily.Junction, 0, key.Id);
                foreach (var arrow in BuildJunctionBranches98(packet, route, actor.Knot, actor.Handle, actor.Forward,
                    actor.Model.Row3.Xyz, actor.Model.Row0.Xyz, null, ReadStockJunctionBranch98(key,actor.Knot)))
                    yield return arrow with { Name = name };
            }

            if (_highlandJunctions98 is { } highland)
                foreach (var lever in highland.Targets.Values)
                {
                    if ((LayerFlagsCached97f10(lever.Layer) & 4) != 0) continue;
                    string name = lever.Name.Length != 0 ? lever.Name : NativeMapSymbol.FallbackName(NativeMapNameFamily.Junction, 0, lever.Actor);
                    var state = highland.Read(lever.Actor, HighlandJunctionScope98());
                    foreach (var arrow in BuildJunctionBranches98(packet, route, lever.Knot, lever.Handle, lever.Forward,
                        lever.Position, lever.Axis, null, state)) yield return arrow with { Name = name };
                }

            var named = names.Where(row => row.SourceRecordId89.HasValue)
                .ToDictionary(row => (row.SourceSession98, row.SourceRecordId89!.Value));
            foreach (var actor in StockJunctionRows98())
            {
                if (HighlandJunctionTarget98(new(actor.Session, actor.Id)) is not null ||
                    (LayerFlagsCached97f10(actor.Layer) & 4) != 0 || IsPassiveStockJunctionMove98(actor) ||
                    !named.TryGetValue((actor.Session, actor.Id), out var lever) ||
                    lever.Kuid != $"{unchecked((int)actor.Asset.PackedUser)}:{actor.Asset.Content}" ||
                    !TryResolveStockJunctionKnot98(packet, route, actor, out uint knot))
                    continue;
                var model = _actualScene18.SurveyorSceneryPartAt97f11(lever.SourcePlacement98);
                Vector3 position = model?.Base.Row3.Xyz ?? lever.Position;
                Vector3 axis = model?.Base.Row0.Xyz ?? lever.TransverseAxis ?? Vector3.Zero;
                var owner = Source(actor.Session);
                if (owner.WasDirectStockJunctionMoved98(actor.Id) &&
                    owner.TryDirectStockJunctionMotion98(actor.Id,out var moved,out var coordinate))
                {
                    position=SurveyorSourcePacketView96.World(moved.Position);
                    uint yaw=NativeTracksideHeading98.Resolve(packet,coordinate,moved.YawBits);
                    axis=Matrix4.CreateRotationY(BitConverter.UInt32BitsToSingle(yaw)).Row0.Xyz;
                }
                axis.Y = 0;
                if (axis.LengthSquared == 0f) continue;
                foreach (var arrow in BuildJunctionBranches98(packet, route, knot, actor.Handle, actor.Forward,
                    position, axis, lever, ReadStockJunctionBranch98(new(actor.Session,actor.Id),knot)))
                    yield return arrow;
            }
        }

        private static bool TryResolveStockJunctionKnot98(
            TrainzLab.Engine.Surveyor.Backend20.SurveyorSourcePacket20 packet, AuthoredRouteData route,
            SurveyorProtectedJunction28 actor, out uint knot)
        {
            knot = 0;
            return packet.NativeCurves.TryGetValue(actor.Handle, out var curve) &&
                NativeJunctionDisplay.TryResolveKnot(route, actor.Handle,
                    BitConverter.UInt32BitsToSingle(actor.DistanceBits), actor.Forward, curve.TraversalLength, out knot);
        }

        internal static IEnumerable<SurveyorJunctionArrowSource98> BuildJunctionBranches98(
            TrainzLab.Engine.Surveyor.Backend20.SurveyorSourcePacket20 packet, AuthoredRouteData route,
            uint point, uint handle, bool forward, Vector3 position, Vector3 axis,
            JunctionOverlay.NamedJunction? lever, sbyte selectedState)
        {
            if (!route.Knots.TryGetValue(point, out var knot) || !route.Links.ContainsKey(handle)) yield break;
            var ports = Enumerable.Range(0, 4).Where(slot => knot.Handles[slot] != uint.MaxValue).ToArray();
            int ones = ports.Count(slot => knot.Groups[slot] == 1);
            byte branchGroup = ones >= 2 ? (byte)1 : (byte)0;
            int count = branchGroup == 1 ? ones : ports.Length - ones;
            if (count is < 2 or > 3 || ports.Length == count) yield break;
            uint stem = knot.Handles[ports.First(slot => knot.Groups[slot] != branchGroup)];
            Vector3 transverse = axis.Normalized();
            for (sbyte state = 0; state < count; state++)
            {
                if (!NativeJunctionDisplay.TryCode(route, point, handle, forward, state, out int code) ||
                    NativeJunctionController.SelectExit(knot, state, stem) is not uint exit ||
                    !packet.NativeCurves.TryGetValue(exit, out var curve)) continue;
                bool outward = route.Links[exit].Start == point;
                var tangent = curve.Cache.SamplingCurve().PlanarTangentAt(outward ? 0 : curve.TraversalLength);
                var branch = new Vector3(tangent.X, 0, -tangent.Y);
                if (!outward) branch = -branch;
                yield return new(checked((int)point), state, state == selectedState,
                    count, code == 0 ? 0 : code == 2 ? count - 1 : 1, branch,
                    position, transverse, lever);
            }
        }
    }
}
#endif
