#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.Backend20
{
    public sealed partial class SurveyorTrackGraph20
    {
        internal void SetSplineElevation98(IReadOnlyList<uint> handles, bool elevated,
            IReadOnlyList<(uint Knot, SurveyorNativeCoordinate Position)> knots)
        {
            Change((model, _, _) =>
            {
                foreach (uint handle in handles)
                {
                    var row = Link(model, handle);
                    int at = BaseOffset20(row) + 16;
                    uint flags = NativeBytes.U32(row, at);
                    NativeBytes.U32(row, at, elevated ? flags | 0x10u : flags & ~0x10u);
                }
                foreach (var (knot, position) in knots)
                {
                    MutablePoint(model, knot);
                    Position(position);
                    position.Bytes().CopyTo(Point(model, knot), 24);
                }
            });
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        private uint[] ElevationLinks98(uint knot) => _routeTrack18.PointPorts20(knot).Select(port => port.Handle).ToArray();

        private bool CanChangeElevationLink98(AuthoredRouteLink link) =>
            link.Kind == "tSkt" && (link.Flags & 4) == 0 && !CurrentSource20.Source!.CompositeParents.ContainsKey(link.Id);

        internal bool HasMainSplineHeightOwner98(uint knot) =>
            ElevationLinks98(knot).Any(id => CurrentSource20.Links[id].Kind == "rBkt");

        internal uint[] RequireSplineHeightKnot98(uint knot)
        {
            CheckPointMovable96(knot);
            RequireUnoccupiedSplinePoint98(knot);
            var links = ElevationLinks98(knot);
            if (!HasMainSplineHeightOwner98(knot) &&
                (links.Length == 0 || links.Any(id => !CanChangeElevationLink98(CurrentSource20.Links[id]))))
                throw new InvalidOperationException("Choose a spline knot with adjustable height.");
            return links;
        }

        private void CheckElevationLinks98(IEnumerable<uint> handles)
        {
            foreach (uint handle in handles)
            {
                var link = CurrentSource20.Links[handle];
                AssemblyEditable20(handle);
                RequireUnoccupiedSplinePoint98(link.Start);
                RequireUnoccupiedSplinePoint98(link.End);
            }
        }

        internal void MoveHeightPointInStroke98(uint knot, SurveyorNativeCoordinate position)
        {
            Ready(false);
            if (_strokeDomain != Domain.TrackFactory27 && _strokeDomain != Domain.Track18)
                throw new InvalidOperationException("No open track stroke.");
            var incident = RequireSplineHeightKnot98(knot);
            if (HasMainSplineHeightOwner98(knot))
            {
                MovePointInStrokeCore98(knot, position, refreshPlain: false);
                return;
            }
            uint[] enable = incident.Any(id => (CurrentSource20.Links[id].Flags & 0x10) != 0) ? [] : incident;
            CheckElevationLinks98(enable);
            LoadedPosition(position);
            try
            {
                SetPlainSplineElevationAndAttachments98(enable, true, [(knot, position)]);
                SynchronizeJunctionPoses28();
                Observe(Capture());
            }
            catch (Exception error) { _fault = error; _retryPublication = false; throw; }
            Publish();
        }

        internal void EditSplineElevation98(string label, byte layer, uint? knot, uint? span, float? height)
        {
            var packet = CurrentSource20;
            if (span is uint handle && !CanChangeElevationLink98(packet.Links[handle]))
                throw new InvalidOperationException("Choose a spline span with adjustable gradient.");
            uint[] incident = knot is uint id ? RequireSplineHeightKnot98(id) : [];
            if (span is null && knot is uint owner && height is float ownerHeight && HasMainSplineHeightOwner98(owner))
            {
                var position = packet.Points[owner] with { ZBits = BitConverter.SingleToUInt32Bits(ownerHeight) };
                LoadedPosition(position);
                SplineTransaction96(label, layer, () => MoveSplineKnotSourceCore98(owner, position, refreshPlain: false), owner);
                return;
            }
            uint[] flags = span is uint linkId ? [linkId] : incident;
            bool elevate = height.HasValue;
            if (span is null && elevate && flags.Any(link => (packet.Links[link].Flags & 0x10) != 0)) flags = [];
            flags = flags.Where(link => ((packet.Links[link].Flags & 0x10) != 0) != elevate).ToArray();
            CheckElevationLinks98(flags);
            var removed = flags.ToHashSet();
            uint[] endpoints = knot is uint point ? [point] : [packet.Links[span!.Value].Start, packet.Links[span.Value].End];
            var moves = new List<(uint Knot, SurveyorNativeCoordinate Position)>();
            foreach (uint endpoint in endpoints)
            {
                float? target = height;
                if (!elevate)
                {
                    if ((packet.Projection is { } projection && (projection.KnotFlags[endpoint] & 2) != 0) ||
                        ElevationLinks98(endpoint).Any(link => !removed.Contains(link) && (packet.Links[link].Flags & 0x10) != 0)) continue;
                    var current = packet.Points[endpoint];
                    uint sector = (ushort)current.SectorX | ((uint)(ushort)current.SectorY << 16);
                    if (TerrainForDesktop.Current.NativeBoards.TryGetValue(sector, out var board))
                        target = board.Height(current.X, current.Y);
                }
                if (target is not float value) continue;
                CheckPointMovable96(endpoint);
                RequireUnoccupiedSplinePoint98(endpoint);
                var position = packet.Points[endpoint] with { ZBits = BitConverter.SingleToUInt32Bits(value) };
                LoadedPosition(position);
                moves.Add((endpoint, position));
            }
            SplineTransaction96(label, layer, () => SetPlainSplineElevationAndAttachments98(flags, elevate, moves),
                moves.Select(move => move.Knot).ToArray());
        }

        private void SetPlainSplineElevationAndAttachments98(IReadOnlyList<uint> handles, bool elevate,
            IReadOnlyList<(uint Knot, SurveyorNativeCoordinate Position)> moves)
        {
            var before = CurrentSource20;
            _routeTrack18.SetSplineElevation98(handles, elevate, moves);
            var after = CurrentSource20;
            var refits = new Dictionary<uint,List<NativePortCurveState>>();
            foreach (var (knot, _) in moves)
                CollectPlainRailRefresh98(before, after, knot, refits);
            // A projection flag can change the curve's sampled elevation even
            // when neither endpoint's raw coordinate changes.
            foreach (uint handle in handles)
                if (after.NativeCurves.TryGetValue(handle,out var curve))
                    refits.TryAdd(handle,[curve]);
            RefreshSplineAttachmentPoses98(before,after,refits,bridgeJunctions:false,stockJunctions:true);
        }

        internal float SplineEndpointHeight98(uint handle, float arc) => SplineSampler98(CurrentSource20, handle, nativeArc: true)(arc).Y;
    }

    public sealed partial class SurveyorEditorDesktop
    {
        private void GradeSpline98(string tool, SurveyorWorldRay ray, SurveyorTerrainHit? terrainHit)
        {
            if ((tool is "ORGR" or "CGRA") && PickPoint96() is uint knot && !_editor.HasMainSplineHeightOwner98(knot))
            {
                _editor.EditSplineElevation98("Remove gradient", ActiveLayer, knot, null, null);
                return;
            }
            if (terrainHit?.Position is not { } query || _viewCamera90 is not { } camera || _viewSize90.X <= 0 || _viewSize90.Y <= 0)
            {
                Status = "Touch a spline.";
                return;
            }
            var matrix = camera.ViewMatrix * camera.ProjectionMatrix(_viewSize90.X / _viewSize90.Y);
            Vector2? Project(Vector3 point)
            {
                var clip = Vector4.TransformRow(new Vector4(point, 1), matrix);
                if (clip.W <= 0) return null;
                float x = (1 + clip.X / clip.W) * .5f;
                float y = (1 - clip.Y / clip.W) * .5f;
                return x is > 0 and < 1 && y is > 0 and < 1 ? new Vector2(x, y) : null;
            }
            var packet = _editor.CurrentSource20;
            bool tracks = ActiveGroup93?.Com == "M_TK";
            var owners = packet.Links.Keys.Where(handle=>_editor.SplineSpanMatchesScope98(handle,tracks));
            if (_editor.PickProjectedSpline98(query, camera.Position, Project, owners) is not { } hit)
            {
                Status = "Touch a spline.";
                return;
            }
            var span = packet.Links[hit.Owner];
            if (span.Kind == "rBkt" || _editor.HasMainSplineHeightOwner98(span.Start) || _editor.HasMainSplineHeightOwner98(span.End))
            {
                Gradient96Tool(tool, ray, terrainHit);
                return;
            }
            float length = packet.NativeCurves[span.Id].TraversalLength;
            if (tool == "GEGR")
            {
                float start = _editor.SplineEndpointHeight98(span.Id, 0);
                float end = _editor.SplineEndpointHeight98(span.Id, length);
                Gradient96 = (hit.Arc <= length * .5f ? end - start : start - end) / length * 100f;
                Status = "Gradient: " + Gradient96.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "%";
            }
            else if (tool == "APGR")
            {
                bool startNear = hit.Arc < length * .5f;
                uint near = startNear ? span.Start : span.End;
                uint far = startNear ? span.End : span.Start;
                float height = packet.Points[near].Z + Gradient96 * length / 100f;
                _editor.EditSplineElevation98("Apply gradient", ActiveLayer, far, span.Id, height);
            }
            else _editor.EditSplineElevation98("Remove gradient", ActiveLayer, null, span.Id, null);
        }
    }
}
#endif
