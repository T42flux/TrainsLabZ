#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine
{
    public sealed partial class TrainzLabWindow
    {
        private const string SurveyorMapOptionsOpen98 = "minimap-display-options";
        private const float SurveyorMapOptionRow98 = 30;
        private static readonly (string Id, string Label)[] SurveyorMapOptions98 =
        [
            ("map-background", "Map Textures"),
            ("gradients", "Gradients"),
            ("junctions", "Junctions"),
            ("signals", "Signals"),
            ("triggers", "Triggers"),
            ("trackmarks", "Markers"),
            ("trackside-labels", "Trackside Labels"),
            ("terrain-objects", "Terrain Objects"),
            ("industry-names", "Industry Names"),
            ("named-objects", "Named Objects"),
            ("consist", "Consists")
        ];

        // DlgSurveyorMinimap uses 0x3b52a0 through its layout owner. It
        // enables Background and all normal flags except Gradients, then
        // reads the separate surveyor-minimap-options section (0x3b7ca0).
        private const ushort DefaultSurveyorMapOptionsMask98 = SurveyorPreferenceValues93.MiniMapDisplayMaskAll98 & ~(1 << 1);

        private static void InitializeSurveyorMapOptions98(SvDialog96 dialog, ushort? applied)
        {
            ushort bits = applied ?? DefaultSurveyorMapOptionsMask98;
            for (int option = 0; option < SurveyorMapOptions98.Length; option++)
            {
                string key = SurveyorMapOptions98[option].Id;
                if ((bits & (1 << option)) != 0) dialog.On.Add(key);
                else dialog.On.Remove(key);
            }
        }

        private void ToggleSurveyorMapOption98(SvDialog96 dialog, int option)
        {
            if (_surveyorEditor90?.Preferences93 is not { } owner) return;
            try
            {
                if (owner.PersistenceError98 is not null)
                {
                    owner = SurveyorPreferences93.Load(Path.Combine(PlayerDataLayout98.Settings(_options.StateDir), "preferences93.json"));
                    _surveyorEditor90.BindPreferences93(owner);
                }
                ushort bits = owner.Values.MiniMapDisplayMask98 ?? DefaultSurveyorMapOptionsMask98;
                owner.Apply(owner.Values with { MiniMapDisplayMask98 = (ushort)(bits ^ (1 << option)) });
                InitializeSurveyorMapOptions98(dialog, owner.Values.MiniMapDisplayMask98);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or
                InvalidOperationException or System.Text.Json.JsonException)
            {
                PlayerMessage("Surveyor Mini Map option could not be saved.");
                DebugLog.Add(DebugSeverity.Warning, "settings", error.Message);
            }
        }

        private static bool SurveyorMapOption98(SvDialog96 dialog, string option) => dialog.On.Contains(option);

        private static Vector4 SurveyorMapOptionsHeading98(Vector4 client, float density)
            => new(client.X + 3 * density, client.Y + 36 * density,
                (MiniMapLabelLeft98 + MiniMapLabelWidth98 - 3) * density, 23 * density);

        private static Vector4 SurveyorMapOptionsRows98(Vector4 client, float density)
            => new(client.X + 3 * density, client.Y + 59 * density, 172 * density,
                (SurveyorMapOptionsVisibleRows98(client, density) * SurveyorMapOptionRow98 + 6) * density);

        private static int SurveyorMapOptionsVisibleRows98(Vector4 client, float density)
            => Math.Clamp((int)((client.W / density - 68) / SurveyorMapOptionRow98), 1, SurveyorMapOptions98.Length);

        private static int SurveyorMapOptionsFirst98(SvDialog96 dialog, int visible)
            => Math.Clamp(dialog.Choice.GetValueOrDefault(SurveyorMapOptionsOpen98), 0, SurveyorMapOptions98.Length - visible);

        private static (Vector4 Previous, Vector4 Next) SurveyorMapScrollButtons98(Vector4 rows, float k)
            => (new(rows.X + rows.Z - 19 * k, rows.Y + 3 * k, 16 * k, 16 * k),
                new(rows.X + rows.Z - 19 * k, rows.Y + rows.W - 19 * k, 16 * k, 16 * k));

        private static void ScrollSurveyorMapOptions98(SvDialog96 dialog, int delta)
        {
            int visible = SurveyorMapOptionsVisibleRows98(SurveyorMiniMapClient98(dialog), dialog.K);
            dialog.Choice[SurveyorMapOptionsOpen98] = Math.Clamp(SurveyorMapOptionsFirst98(dialog, visible) + delta,
                0, SurveyorMapOptions98.Length - visible);
        }

        private bool HandleSurveyorMapOptionsWheel98(SvDialog96 dialog, Vector2 pointer, float delta)
        {
            var client = SurveyorMiniMapClient98(dialog);
            if (dialog.On.Contains(SurveyorMapOptionsOpen98) &&
                InsideSurveyorArrow97f11(pointer, SurveyorMapOptionsRows98(client, dialog.K)))
            {
                ScrollSurveyorMapOptions98(dialog, -Math.Sign(delta));
                return true;
            }
            return InsideSurveyorArrow97f11(pointer, SurveyorMapOptionsHeading98(client, dialog.K));
        }

        private void LayoutSurveyorMapOptions98(SvDialog96 dialog,
            Action<string, float, float, float, float, Action, bool> hit)
        {
            var client = SurveyorMiniMapClient98(dialog);
            var heading = SurveyorMapOptionsHeading98(client, dialog.K);
            void Toggle(string key)
            {
                if (!dialog.On.Remove(key)) dialog.On.Add(key);
            }
            hit("minimap-options", heading.X, heading.Y, heading.Z, heading.W,
                () => Toggle(SurveyorMapOptionsOpen98), true);
            if (!dialog.On.Contains(SurveyorMapOptionsOpen98)) return;
            var rows = SurveyorMapOptionsRows98(client, dialog.K);
            int visible = SurveyorMapOptionsVisibleRows98(client, dialog.K), first = SurveyorMapOptionsFirst98(dialog, visible);
            float rowHeight = SurveyorMapOptionRow98 * dialog.K;
            bool scrolling = visible < SurveyorMapOptions98.Length;
            hit("minimap-options-body", rows.X, rows.Y, rows.Z, rows.W, () => { }, true);
            for (int row = 0; row < visible; row++)
            {
                int option = first + row;
                string key = SurveyorMapOptions98[option].Id;
                hit("minimap-option-" + key, rows.X, rows.Y + 3 * dialog.K + row * rowHeight,
                    rows.Z - (scrolling ? 20 * dialog.K : 0), rowHeight, () => ToggleSurveyorMapOption98(dialog, option), true);
            }
            if (!scrolling) return;
            var (prev, next) = SurveyorMapScrollButtons98(rows, dialog.K);
            hit("minimap-options-prev", prev.X, prev.Y, prev.Z, prev.W, () => ScrollSurveyorMapOptions98(dialog, -1), first > 0);
            hit("minimap-options-next", next.X, next.Y, next.Z, next.W, () => ScrollSurveyorMapOptions98(dialog, 1), first < SurveyorMapOptions98.Length - visible);
        }

        private void DrawSurveyorMapOptionRows98(SvDialog96 dialog, Vector4 client)
        {
            if (!dialog.On.Contains(SurveyorMapOptionsOpen98)) return;
            var rows = SurveyorMapOptionsRows98(client, dialog.K);
            float k = dialog.K;
            float rowHeight = SurveyorMapOptionRow98 * k;
            int visible = SurveyorMapOptionsVisibleRows98(client, k), first = SurveyorMapOptionsFirst98(dialog, visible);
            var ui = _ui!;
            ui.Rect(rows.X, rows.Y, rows.Z, rows.W, new(190 / 255f, 206 / 255f, 213 / 255f, 1));
            ui.Rect(rows.X + 2 * k, rows.Y + 2 * k, rows.Z - 4 * k, rows.W - 4 * k,
                new(50 / 255f, 82 / 255f, 98 / 255f, 1));
            for (int row = 0; row < visible; row++)
            {
                var (key, label) = SurveyorMapOptions98[first + row];
                float y = rows.Y + 3 * k + row * rowHeight;
                float glyphSize = .8f * rowHeight;
                string glyph = SurveyorMapOption98(dialog, key) ? "hud_map_option_tick.png" : "hud_map_option_cross.png";
                if (Art(glyph) is { } image) ui.Image(image, rows.X + 8 * k, y + .1f * rowHeight, glyphSize, glyphSize, Vector4.One);
                ui.AndroidText(rows.X + 43 * k, y + .23f * rowHeight, label, Vector4.One, k);
            }
            if (visible == SurveyorMapOptions98.Length) return;
            var (prev, next) = SurveyorMapScrollButtons98(rows, k);
            DrawSurveyorScrollArrow350("editor-host:sv96dlg:minimap-options-prev", prev.X, prev.Y, prev.Z, prev.W, true);
            DrawSurveyorScrollArrow350("editor-host:sv96dlg:minimap-options-next", next.X, next.Y, next.Z, next.W, false);
        }

        private void DrawSurveyorMapOverlays98(SvDialog96 dialog, SurveyorEditorSession editor,
            (Vector2 Centre, float Bearing, float Scale) view, Vector2 middle, Vector4 client)
        {
            // Use the same effective scale ratio as the actual Surveyor map,
            // including camera zoom, rather than its bare wheel setting.
            float scale = view.Scale * MiniMapMetresPerUnit98 * MiniMapDefaultScale350 / dialog.K;
            bool labels = SurveyorMapOption98(dialog, "trackside-labels");
            float k = dialog.K;
            bool gradients = SurveyorMapOption98(dialog, "gradients");
            Vector2 Project(Vector2 point) => SurveyorMiniMapPoint98(point, view, middle);
            bool Inside(Vector2 point) => InsideSurveyorArrow97f11(point, client);
            float viewReach = MathF.Max(client.Z, client.W) / MathF.Max(view.Scale, .001f);
            foreach (var rail in editor.MiniMapRails98())
            {
                if (!editor.TrackmarkLayerVisible98(rail.Layer) || Vector2.Distance(rail.Midpoint, view.Centre) > viewReach + rail.Reach) continue;
                Vector2 previous = Project(rail.Points[0]);
                for (int i = 1; i < rail.Points.Length; i++)
                {
                    Vector2 next = Project(rail.Points[i]);
                    MapTrackLine96(previous, next, view.Scale);
                    previous = next;
                }
                Vector2 grade = Project(rail.Midpoint);
                if (gradients && scale > 450 && Inside(grade))
                    _ui!.AndroidText(grade.X, grade.Y, FormattableString.Invariant($"{rail.Grade:0.00}"), Vector4.One, .8f * k);
            }

            foreach (var actor in editor.MiniMapActors98())
            {
                if (!editor.TrackmarkLayerVisible98(actor.Layer)) continue;
                var point = Project(actor.Point);
                if (!Inside(point)) continue;
                switch (actor.Category)
                {
                    case "junctions" when scale > 150 && SurveyorMapOption98(dialog, "junctions"):
                        if (editor.MiniMapJunction98(actor) is { } junction && Art(junction.Sprite) is { } arrow)
                        {
                            var direction = Project(actor.Point + junction.Direction) - point;
                            var quad = SurveyorMiniMapJunctionQuad98(point, direction, scale, k);
                            _ui!.ImageQuadUv97f10(arrow, quad.TopLeft, quad.TopRight, quad.BottomRight, quad.BottomLeft, 0, 0, 1, 1, Vector4.One);
                        }
                        break;
                    case "signals" when scale > 150 && SurveyorMapOption98(dialog, "signals"):
                        if (Art(NativeMapSymbol.SignalSprite(0)) is { } stop) _ui!.Image(stop, point.X - 6 * k, point.Y - 6 * k, 12 * k, 12 * k, Vector4.One);
                        break;
                    case "triggers" when scale > 250 && SurveyorMapOption98(dialog, actor.Category):
                        DrawMapTrigger98(point, scale, k);
                        break;
                    case "trackmarks" when scale > 250 && SurveyorMapOption98(dialog, actor.Category):
                        Vector4 tint = NativeMapTrackmarkTint98(actor.SearchLimit);
                        if (editor.MiniMapTrackmarkTangent98(actor) is { } tangent)
                            DrawMapTrackmark98(point, tangent, MathF.PI - view.Bearing, scale, k, tint);
                        else MapMarker(point, tint, 7 * k);
                        break;
                    case "named-objects" when SurveyorMapOption98(dialog, "terrain-objects"):
                        float extent = Math.Clamp(3 * view.Scale, 1, 5);
                        _ui!.Rect(point.X - extent / 2, point.Y - extent / 2, extent, extent, new(.31f, .34f, .28f, .7f));
                        break;
                }
                string labelCategory = actor.Category == "trackmarks" && MapMarkerLabelOption98(4, actor.SearchLimit) == 8
                    ? "named-objects" : actor.Category;
                if (actor.Name.Length == 0 || !SurveyorMapOption98(dialog, labelCategory)) continue;
                bool trackside = labelCategory is "triggers" or "trackmarks" or "signals" or "junctions";
                if (trackside ? NativeMapSymbol.TracksideLabelVisible(scale, true, labels) : scale > 50)
                {
                    // Same 0x3c5a24 anchor and font scale as Driver. The local
                    // minimap retains its own viewport and camera projection.
                    float glyph = NativeMapSymbol.LabelScale(scale, 640) * 3 * k;
                    _ui!.AndroidText(point.X + 10 * k, point.Y, actor.Name, Vector4.One, 1,
                        glyph / 640, glyph / 480, 0x80u, snapNativeRaster:false);
                }
            }

            if (SurveyorMapOption98(dialog, "consist")) foreach (var car in editor.MiniMapVehicles98())
            {
                if (!editor.TrackmarkLayerVisible98(car.Layer) || !Inside(Project(car.Point))) continue;
                MapLine(Project(car.Point + car.HalfLength), Project(car.Point - car.HalfLength), MathF.Max(2 * k, 2.8f * view.Scale), MapCarGrey96);
            }
        }
        private static MapSymbolQuad SurveyorMiniMapJunctionQuad98(Vector2 centre, Vector2 screenDirection,
            float scale, float density)
        {
            // ANG1 0x3c6a20 normalizes the direction before composing with
            // the UI context. Undo that context on the Mini Map's projected
            // direction, then apply its separate horizontal and vertical scales.
            var direction = new Vector2(screenDirection.X, screenDirection.Y * .75f);
            var source = NativeMapSymbol.OrientedQuad(Vector2.Zero, direction, NativeMapProjection.JunctionHalfSize(scale));
            Vector2 Place(Vector2 p) => centre + new Vector2(p.X * (1f / 640f), p.Y * (1f / 480f)) * density;
            return new(Place(source.TopLeft), Place(source.TopRight), Place(source.BottomRight), Place(source.BottomLeft));
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        internal readonly record struct MiniMapActor98(Vector2 Point, string Category, byte Layer, string Name,
            NativeTrackCoordinate? Coordinate, bool SearchLimit, SurveyorActorKey Key);
        internal readonly record struct MiniMapRail98(byte Layer, Vector2[] Points, Vector2 Midpoint, float Reach, float Grade);
        internal readonly record struct MiniMapVehicle98(Vector2 Point, Vector2 HalfLength, byte Layer);
        private (long Route, long Session, MiniMapActor98[]? Rows) _miniMapActorCache98;
        private (SurveyorSourcePacket20? Source, MiniMapRail98[]? Rows) _miniMapRailCache98;
        private (NativeVehicleSceneProjection93? Projection, MiniMapVehicle98[]? Rows) _miniMapVehicleCache98;

        private static Vector2 MiniMapPoint98(Native.SurveyorNativeCoordinate position)
            => new((float)(position.SectorX * 720d + position.X), (float)(position.SectorY * 720d + position.Y));

        internal IReadOnlyList<MiniMapActor98> MiniMapActors98()
        {
            Ready(false);
            var cache = _miniMapActorCache98;
            if (cache.Rows is not null && cache.Route == _route.Generation && cache.Session == _session.Generation)
                return cache.Rows;
            var rows = new List<MiniMapActor98>();
            Collect("route/mapfile.obs", _route);
            Collect("session/profile.obs", _session);
            var result = rows.ToArray();
            _miniMapActorCache98 = (_route.Generation, _session.Generation, result);
            return result;

            void Collect(string member, SurveyorS1Source source)
            {
                foreach (var actor in NativeObsPopulation93.ReadBank93(member, source.Snapshot().Encode()))
                {
                    int marker = actor.Tag == SurveyorTrackside97.Trackside2 ? SurveyorTrackside97.MarkOrder98(actor.Resource) : -1;
                    bool searchLimit = marker == 2; // CRC-checked -3:10124 search-limit=1; this is not an authored TrackMark name.
                    string category = actor.Tag switch
                    {
                        0x6a6e4f62 => "junctions",
                        SurveyorTrackside97.Signal => "signals",
                        SurveyorTrackside97.Trackside2 when marker is 0 or 2 => "trackmarks",
                        SurveyorTrackside97.Trackside2 when marker == 1 => "triggers",
                        DriverIndustryRuntimeSource98.Tag => "industry-names",
                        0x6d4f424a or 0x6d6f6273 => "named-objects",
                        _ => ""
                    };
                    if (category.Length == 0) continue;
                    string name = actor.Name.Length > 0 ? actor.Name : category switch
                    {
                        "junctions" => NativeMapSymbol.FallbackName(NativeMapNameFamily.Junction, 0, actor.Key.Id),
                        "trackmarks" when !searchLimit => NativeMapSymbol.FallbackName(NativeMapNameFamily.Trackside, 0x10000, actor.Key.Id),
                        "triggers" => NativeMapSymbol.FallbackName(NativeMapNameFamily.Trackside, 0x4000, actor.Key.Id),
                        _ => ""
                    };
                    rows.Add(new(MiniMapPoint98(actor.Position), category, actor.Layer, name, actor.Coordinate,
                        searchLimit, new(member.StartsWith("session/", StringComparison.Ordinal), actor.Key.Id)));
                }
            }
        }

        internal (string Sprite, Vector2 Direction)? MiniMapJunction98(MiniMapActor98 actor)
        {
            var source = _routeTrack18.CurrentSource20;
            if (source?.Source is not { } raw || actor.Coordinate is not { Edge: >= 0 } coord ||
                !source.NativeCurves.TryGetValue((uint)coord.Edge, out var state) || state.Curve is not { } curve ||
                !NativeJunctionDisplay.TryResolveKnot(raw, (uint)coord.Edge, coord.Distance, coord.Flipped, state.TraversalLength, out uint knot) ||
                !NativeJunctionDisplay.TryCode(raw, knot, (uint)coord.Edge, coord.Flipped, ReadStockJunctionBranch98(actor.Key,knot), out int code)) return null;
            var facing = curve.PlanarTangentAt(coord.Flipped ? coord.Distance : state.TraversalLength - coord.Distance);
            Vector2 direction = new(facing.X, facing.Y);
            if (!coord.Flipped) direction = -direction;
            var point = raw.Knots[knot];
            int zero = 0, one = 0;
            for (int i = 0; i < point.Handles.Count; i++)
            {
                if (point.Handles[i] == uint.MaxValue) continue;
                if (point.Groups[i] == 0) zero++; else one++;
            }
            int count = one >= 2 ? one : zero;
            return (NativeMapSymbol.JunctionSprite(count, code), direction);
        }

        internal Vector3? MiniMapTrackmarkTangent98(MiniMapActor98 actor)
        {
            var source = _routeTrack18.CurrentSource20;
            if (actor.Coordinate is not { Edge: >= 0 } coordinate ||
                source?.NativeCurves.TryGetValue((uint)coordinate.Edge, out var state) != true ||
                state.Curve is null) return null;
            var curve = state.Cache.SamplingCurve();
            var tangent = curve.PlanarTangentAt(coordinate.Flipped ? coordinate.Distance : state.TraversalLength - coordinate.Distance);
            return coordinate.Flipped ? tangent : -tangent;
        }

        internal IReadOnlyList<MiniMapRail98> MiniMapRails98()
        {
            var source = _routeTrack18.CurrentSource20;
            if (source is null) return Array.Empty<MiniMapRail98>();
            if (ReferenceEquals(_miniMapRailCache98.Source, source) && _miniMapRailCache98.Rows is { } prior) return prior;
            var rows = new List<MiniMapRail98>();
            var assets = _actualScene18.Assets;
            foreach (var link in source.Links.Values)
            {
                if (link.IsDetached98 || !assets.SplineAssets.TryGetValue(link.Kuid, out var asset) ||
                    asset.VisibleOnMinimap98 == false || NativeTopologyGraph93.SourceClass93(assets, link, asset) != "rail" ||
                    !source.NativeCurves.TryGetValue(link.Id, out var state) || state.Curve is not { } curve || state.TraversalLength <= 0) continue;
                int steps = Math.Clamp((int)MathF.Ceiling(state.TraversalLength / 40), 1, 32);
                var points = new Vector2[steps + 1];
                float start = 0, end = 0, length = 0;
                for (int i = 0; i <= steps; i++)
                {
                    uint sector = state.Sector;
                    var point = curve.Evaluate((float)i / steps);
                    if (source.Projection is { } projection) point = projection.Projection.Project(link.Id, ref sector, point);
                    points[i] = new((short)sector * 720f + point.X, (short)(sector >> 16) * 720f + point.Y);
                    if (i == 0) start = point.Z;
                    else length += Vector2.Distance(points[i - 1], points[i]);
                    end = point.Z;
                }
                if (length <= .01f) continue;
                rows.Add(new(_routeTrack18.TrackLayer98(link.Id), points, points[steps / 2], length, 100 * (end - start) / length));
            }
            var result = rows.ToArray();
            _miniMapRailCache98 = (source, result);
            return result;
        }

        internal IReadOnlyList<MiniMapVehicle98> MiniMapVehicles98()
        {
            if (SurveyorTrainProjection98 is not { } projection) return Array.Empty<MiniMapVehicle98>();
            if (ReferenceEquals(_miniMapVehicleCache98.Projection, projection) &&
                _miniMapVehicleCache98.Rows is { } prior) return prior;
            var rows = new List<MiniMapVehicle98>(projection.Members.Count);
            foreach (var member in projection.Members)
            {
                // Reuse the pose resolved on the current rail for the 3D
                // preview; imported OBS and TRC headings can be older.
                var pose = projection.Consists[member.Consist].Vehicles[member.Vehicle];
                float yaw = MathHelper.DegreesToRadians(pose.WorldYawDeg);
                float length = VehicleLength96(member.Model.Offsets.FrontCoupler, member.Model.Offsets.RearCoupler);
                float half = MathF.Max(.25f, (length - MathF.Min(1.6f, length * .15f)) * .5f);
                rows.Add(new(new(pose.Position.X, -pose.Position.Z),
                    new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)) * half, member.Source.Layer));
            }
            var result = rows.ToArray();
            _miniMapVehicleCache98 = (projection, result);
            return result;
        }
    }
}
#endif
