using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Driver switch controls. Recovered arrow artwork is drawn as
/// an axis-constrained billboard pair at the authored lever transform. Branch
/// identity is independent of selected colour. Native geometry: ang1gs 0x3660dc
/// and quad helper 0x28fd14; see artifacts/bugfix-20261022/junctions.</summary>
public sealed partial class JunctionOverlay : IDisposable
{
    /// <summary>Overlays are not drawn beyond this camera distance (bounded
    /// per-frame work, no far-map arrow soup).</summary>
    public const float MaxDrawDistance = 300f;
    /// <summary>build97-fix2: original 0x3660dc draws the arrows with the junction object, so they show as far as the
    /// world is drawn. The window sets this to the renderer's draw distance every frame (never below 300 m).</summary>
    public static float ShowDistance97f2 { get; set; } = MaxDrawDistance;
    /// <summary>build97-fix2: original 0x3660dc label window: drawn while 1/depth > 0.003, alpha (1/depth-0.003)/0.002
    /// capped at 1 (~333 m -> 200 m).</summary>
    public static float LabelAlpha97f2(float depth) => depth <= 1e-3f ? 1f : Math.Clamp((1f / depth - .003f) / .002f, 0f, 1f);
    /// <summary>build97-fix2: every junction in view gets its arrows (the original has no count limit); this only bounds
    /// per-frame work in the largest yards.</summary>
    public const int MaxDrawnJunctions97f2 = 96; // build97-fix3: nearest first (was 64, screen-centre order)
    /// <summary>build97-fix3: radius around the lever (2.1 m up) that holds its arrows (side arrows reach 7.9 m, +-2.6 m high).</summary>
    public const float ClusterRadius97f3 = 9f;
    private TrackNetwork? switchNetwork97f3; private long switchRevision97f3 = -1; private int switchCount97f3 = -1;
    private int[] switches97f3 = Array.Empty<int>();
    /// <summary>build97-fix3: the network's junction vertices, listed once per network/topology/routing revision.</summary>
    private int[] SwitchVertices97f3(TrackNetwork network)
    {
        if (ReferenceEquals(switchNetwork97f3, network) && switchRevision97f3 == network.RoutingRevision83 &&
            switchCount97f3 == network.VertexCount) return switches97f3;
        var list = new List<int>();
        for (int v = 0; v < network.VertexCount; v++) if (network.IsSwitch(v)) list.Add(v);
        switches97f3 = list.ToArray(); switchNetwork97f3 = network;
        switchRevision97f3 = network.RoutingRevision83; switchCount97f3 = network.VertexCount;
        return switches97f3;
    }

    /// <summary>Native default side: 3.5 * 1.5 * interface factor (default 1).
    /// The native setter clamps the factor to .5..1; the captured phone's live
    /// factor remains unverified. The former 10.5 m exceeded even the upper bound.</summary>
    public const float BillboardWidth = 5.25f;
    internal float HelperIconScale98 { get; private set; } = 1f;
    internal static (float HalfExtent,float CentreHeight) HelperDimensions98(float factor)
    {
        float scale = factor * 1.5f;
        return (1.75f * scale,1.4f * scale);
    }

    internal static (float Scale,float Height) HelperName98(float inverseDepth,float factor)
    {
        float distanceScale = inverseDepth > .01f ? .01f/inverseDepth :
            inverseDepth < .005f ? .005f/inverseDepth : 1f;
        float size = distanceScale * factor;
        return (size,size*3f+2f);
    }

    /// <summary>The native helper receives a square, not a stretched sprite.</summary>
    public const float BillboardHeight = 5.25f;
    public const float NativeCentreHeight = 2.10f;

    /// <summary>Visible length of the arrow art (29/32 of the quad width).</summary>
    public const float VisibleArrowLength = BillboardWidth * 29f / 32f;

    /// <summary>Visible head width across the arrow (24/32 of the quad height).</summary>
    public const float ArrowHeadWidth = BillboardHeight * 24f / 32f;

    /// <summary>Visible shaft width across the arrow (10/32 of the quad height),
    /// the source texture's slim ~1:3 shaft against <see cref="VisibleArrowLength"/>.</summary>
    public const float ArrowShaftWidth = BillboardHeight * 10f / 32f;

    /// <summary>Native square quad aspect before perspective foreshortening.</summary>
    public static float BillboardAspect => BillboardWidth / BillboardHeight;

    /// <summary>Unprojected recovered-art aspect; camera angle changes its screen aspect.</summary>
    public static float VisibleArrowAspect => VisibleArrowLength / ArrowHeadWidth;

    /// <summary>Compatibility value: no invented lift is added to the saved lever pivot.</summary>
    public const float GroundClearance = 0f;

    /// <summary>Samples along each billboard for projection and picking.</summary>
    public const int ArrowSteps = 8;

    /// <summary>Fraction of the visible arrow width used for the click lane.
    /// The billboard is opaque enough inside its art silhouette that the full
    /// half-width is used; kept as a named constant so a future frame can slim
    /// it without touching the hit test.</summary>
    public const float HitHalfWidthFactor = 1f;

    /// <summary>Most junctions built in one frame. The reference shows up to
    /// four labelled junctions at once (c01_018); eight leaves headroom without
    /// unbounded per-frame work.</summary>
    public const int MaxDrawnJunctions = 8;

    /// <summary>Pixels between the arrow-cluster top and the label's top when
    /// the label's own glyph height is included (see <see cref="Label"/>).</summary>
    public const float LabelGapPixels = 10f; // historical API; not a placement rule
    // Yard 2 ink centre (330.5 - 220) / (537 - 220) = .349 at 1600x763.
    public const float LabelClusterFraction = .35f;

    /// <summary>Label glyph scale used by the HUD pass (24 px glyph cell).
    /// WORLD-FIX-1: the reference "Crossover" label is 118x14 px at 3200
    /// (0.97 % of viewport height); 0.50 gives a 12 px cell and a ~9 px cap at
    /// 1600x900, matching that height (was 0.75 / 18 px cell / 1.44 %H).</summary>
    public const float LabelTextScale = 0.50f;
    public const float LabelTextHeight = 24f * LabelTextScale;

    /// <summary>Ordinary ANG1 unselected vertex alpha at close range, before fade.</summary>
    public const float ArrowAlpha = 0.6f;

    internal static float ArrowOpacity98(float inverseDepth, bool selected)
    {
        // MOJunction 0x3660dc uses signed projected inverse depth at the lever.
        float depthAlpha = Math.Clamp(1f / ((-.003f + inverseDepth) / .002f), ArrowAlpha, .8f);
        return selected ? depthAlpha * .5f : depthAlpha;
    }

    // ANG1 0xa5c100 packs 8-bit vertex alpha before multiplying texture alpha.
    internal static float PackArrowOpacity98(float alpha) => (int)(alpha * 255f) / 255f;
    /// <summary>The original overlay pass is painted after the scene without a
    /// depth test (it is visible over a building in front of the junction).</summary>
    public const bool DepthTested = false;
    /// <summary>The consolidated reference has no drawn arrow outline.</summary>
    public const bool Outlined = false;
    /// <summary>Label text is clipped to the viewport by the HUD pass.</summary>
    public const bool LabelClipped = true;

    /// <summary>Route-walk budget used to find the active train's arrival edge
    /// at every junction ahead of it.</summary>
    public const float ArrivalLookaheadMetres = 2500f;

    /// <summary>Nearest named source record within this distance labels a
    /// switch vertex (source switch levers sit beside their frog).</summary>
    public const float NameMatchRadius = 25f;

    public sealed class Arrow
    {
        public int Vertex { get; init; }
        public int Incoming { get; init; }
        public int BranchIndex { get; init; }
        public int Edge { get; init; }
        public sbyte? PointState { get; init; }
        internal bool CycleLever98 { get; init; }
        public bool Selected { get; set; }
        public bool PlayerLocked93 { get; set; }
        /// <summary>Authored lever pivot (fallback: fitted switch vertex in a label-free fixture).
        /// Historical name retained; this is not the lower edge of the sprite.</summary>
        public Vector3 BaseAnchor;
        internal Vector3 Transverse98 { get; init; }
        public Vector3 Tail;
        public Vector3 Tip;
        public Vector3 Direction;
        /// <summary>Drawn opacity: the presented billboard is ~50% over the
        /// scene, matching the measured reference.</summary>
        public float Alpha = ArrowAlpha;
        public float Depth;
        /// <summary>Constrained billboard corners: 0 tail-bottom, 1 tail-top,
        /// 2 tip-top, 3 tip-bottom. The width axis stays on the authored lever
        /// transverse axis; the perpendicular axis turns towards the camera.</summary>
        public Vector3[] Quad = new Vector3[4];
        /// <summary>Projected quad corners in the same order as <see cref="Quad"/>.</summary>
        public Vector2[] ScreenQuad = Array.Empty<Vector2>();
        /// <summary>Clip W at each corner for perspective-correct alpha picking.</summary>
        public float[] ScreenDepths = Array.Empty<float>();
        /// <summary>Native helper UV handedness; unaffected by selected state.</summary>
        public bool MirrorU;
        internal bool ThreeWay97f11;
        /// <summary>Rail-bed height at the tail and tip (before the lift).</summary>
        public float TailGroundY;
        public float TipGroundY;
        /// <summary>World dimensions of the drawn billboard quad and its art
        /// (length along the branch, height against the camera up axis).</summary>
        public float Length = BillboardWidth;
        public float Width = BillboardHeight;
        public float ShaftWidth = ArrowShaftWidth;
        public float HeadWidth = ArrowHeadWidth;
        /// <summary>World samples along the art centreline (tail..tip) and the
        /// camera up axis at each sample.</summary>
        public Vector3[] Centers = Array.Empty<Vector3>();
        public Vector3[] Laterals = Array.Empty<Vector3>();
        /// <summary>Projected art-centreline samples and the local hit half-width.</summary>
        public Vector2[] ScreenCenters = Array.Empty<Vector2>();
        public float[] ScreenHalfWidths = Array.Empty<float>();
        public Vector2 Centroid;
        /// <summary>Arrow direction in screen space (radians, y down): the
        /// billboard is rotated so the art's up axis points this way.</summary>
        public float ScreenAngle;
        /// <summary>Projected authored lever pivot, separate from the sprite's lower edge.</summary>
        public Vector2 ScreenBase;
        /// <summary>Projected ends of the art centreline (quad centre line).</summary>
        public Vector2 ScreenTail;
        public Vector2 ScreenTip;

        /// <summary>Distance to the projected art centreline, so two arrows of
        /// one junction never both claim a click.</summary>
        public float CenterlineDistance(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < ScreenCenters.Length; i++)
            {
                Vector2 a = ScreenCenters[i], b = ScreenCenters[i + 1];
                Vector2 ab = b - a;
                float lengthSq = ab.LengthSquared;
                float t = lengthSq > 1e-6f
                    ? Math.Clamp(Vector2.Dot(p - a, ab) / lengthSq, 0f, 1f)
                    : 0f;
                best = MathF.Min(best, (p - (a + ab * t)).Length);
                if (best <= 0f)
                    break;
            }
            return best;
        }

        /// <summary>Discriminating click point: 70% along the arrow, clear of
        /// the shared frog end where the pair's quads touch.</summary>
        public Vector2 HitPoint
        {
            get
            {
                if (ScreenCenters.Length == 0)
                    return Centroid;
                int at = Math.Clamp(
                    (int)MathF.Round(0.7f * (ScreenCenters.Length - 1)), 0,
                    ScreenCenters.Length - 1);
                return ScreenCenters[at];
            }
        }

        /// <summary>Effective hit half-width at a billboard sample.</summary>
        public float HalfWidthAt(int sample) =>
            ScreenHalfWidths[Math.Clamp(sample, 0,
                ScreenHalfWidths.Length - 1)];

        /// <summary>True when the point is inside the projected billboard quad
        /// (point-in-convex-polygon; the art silhouette is close to it).</summary>
        public bool Hits(Vector2 p) => Hits(p, includeLocked: false);

        internal bool Hits(Vector2 p, bool includeLocked)
        {
            if (!includeLocked && PlayerLocked93) return false;
            if (ScreenQuad.Length != 4)
                return false;
            bool positive = false, negative = false;
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = ScreenQuad[i];
                Vector2 b = ScreenQuad[(i + 1) % 4];
                float cross = (b.X - a.X) * (p.Y - a.Y) -
                              (b.Y - a.Y) * (p.X - a.X);
                if (cross > 1e-4f) positive = true;
                else if (cross < -1e-4f) negative = true;
                if (positive && negative)
                    return false;
            }
            // Match the GPU's two triangles and perspective UV interpolation.
            // The old affine inverse was valid only for a camera-plane quad.
            if (!Uv(0, 1, 2, out Vector2 uv) && !Uv(0, 2, 3, out uv))
                return false;
            if (MirrorU) uv.X = 1f-uv.X;
            ImageResult? art = HitArt.Value;
            if (art is null) return false;
            int x = Math.Clamp((int)(uv.X * art.Width), 0, art.Width - 1);
            int y = Math.Clamp((int)(uv.Y * art.Height), 0, art.Height - 1);
            return art.Data[(y * art.Width + x) * 4 + 3] >= 32;

            bool Uv(int ia, int ib, int ic, out Vector2 uvAt)
            {
                uvAt = default;
                Vector2 a = ScreenQuad[ia], b = ScreenQuad[ib], c = ScreenQuad[ic];
                float det = (b.Y-c.Y)*(a.X-c.X)+(c.X-b.X)*(a.Y-c.Y);
                if (MathF.Abs(det) < 1e-6f) return false;
                float wa = ((b.Y-c.Y)*(p.X-c.X)+(c.X-b.X)*(p.Y-c.Y))/det;
                float wb = ((c.Y-a.Y)*(p.X-c.X)+(a.X-c.X)*(p.Y-c.Y))/det;
                float wc = 1f-wa-wb;
                if (wa < -.0001f || wb < -.0001f || wc < -.0001f) return false;
                if (ScreenDepths.Length == 4)
                { wa /= ScreenDepths[ia]; wb /= ScreenDepths[ib]; wc /= ScreenDepths[ic]; }
                Vector2[] tex = [new(0,1), new(1,1), new(1,0), new(0,0)];
                uvAt = (tex[ia]*wa+tex[ib]*wb+tex[ic]*wc)/(wa+wb+wc);
                return true;
            }
        }
    }

    // Keep the widened touch silhouette for pointer input, including its transparent corners.
    private static readonly Lazy<ImageResult?> HitArt = new(() =>
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "ui");
        string path = Path.Combine(dir, "hud_junction_arrow_on_feathered.png");
        if (!File.Exists(path)) path = Path.Combine(dir, "hud_junction_arrow_on.png");
        if (!File.Exists(path)) return null;
        using FileStream stream = File.OpenRead(path);
        return ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
    });

    public sealed class Label
    {
        public int Vertex { get; init; }
        public string Text { get; init; } = "";
        public Vector3 Anchor;
        /// <summary>Centre X and top Y (window pixels); the HUD pass centres
        /// the text on <see cref="Screen"/>'s X and starts glyphs at its Y.</summary>
        public Vector2 Screen;
        public bool Locked;
        public float Distance;
        public bool Visible;
        /// <summary>build97-fix2: original label fade (see <see cref="LabelAlpha97f2"/>).</summary>
        public float Alpha97f2 = 1f;
        /// <summary>Top of the projected arrow cluster and its centre X; the
        /// label is placed above this with <see cref="GapPixels"/>.</summary>
        public float ArrowTop;
        public float ArrowCenterX;
        public float TextHeight = LabelTextHeight;
        public float GapPixels = LabelGapPixels;
        public float Gap => ArrowTop - (Screen.Y + TextHeight);
    }

    public sealed class NamedJunction
    {
        public string Name { get; init; } = "";
        public string Kuid {get;init;}="";
        public Vector3 Position { get; init; }
        public Vector3? TransverseAxis { get; init; }
        public uint? SourceHandle { get; init; }
        public uint? SourceRecordId89 {get;init;}
        internal bool SourceSession98 { get; init; }
        internal int SourcePlacement98 { get; init; } = -1;
        internal bool Hidden98 { get; init; }
        internal int? PreparedVertex98 { get; init; }
        public float? SourceDistance { get; init; }
        public bool? SourceForward { get; init; }
        public int MappedVertex { get; set; } = -1;
        public float MappedDistance { get; set; } = float.MaxValue;
    }

    private readonly List<NamedJunction> _named = new();
    private readonly Dictionary<int, NamedJunction> _labelAtVertex = new();
    private bool _namesMapped;
    private readonly AuthoredRouteData? _nativeRoute;
    private readonly string? _mapId89;

    public IReadOnlyList<NamedJunction> Named => _named;
    public List<Arrow> Arrows { get; } = new();
    public List<Label> Labels { get; } = new();
    public string SourcePath { get; private set; } = "";

    /// <summary>The one junction selected for this frame, or -1.</summary>
    public int FocusVertex { get; private set; } = -1;
    /// <summary>True when the focus came from the active train's route rather
    /// than the no-train camera fallback.</summary>
    public bool FocusFromTrain { get; private set; }
    /// <summary>Approach edge used to list the focus junction's branches.</summary>
    public int FocusIncoming { get; private set; } = -1;
    /// <summary>Distinct junction vertices actually drawn this frame.</summary>
    public int DrawnJunctionCount
    {
        get
        {
            if (Arrows.Count == 0)
                return 0;
            int count = 1;
            for (int i = 1; i < Arrows.Count; i++)
            {
                bool seen = false;
                for (int j = 0; j < i; j++)
                    if (Arrows[j].Vertex == Arrows[i].Vertex)
                    {
                        seen = true;
                        break;
                    }
                if (!seen)
                    count++;
            }
            return count;
        }
    }

    private int _texArrowOn, _texArrowOff, _texLock, _texSpot;
    private Shader? _shader;
    private int _vao, _vbo;
    private readonly List<float> _vertices = new();
    private float[] _uploadVertices83=Array.Empty<float>();

    public JunctionOverlay(SceneAssets assets)
    {
        _nativeRoute = assets.AuthoredRoute;
        SourcePath = Path.Combine(assets.AssetsDir, "maps", assets.MapId,
            "source_attachments.json");
        _mapId89=assets.MapId;
        LoadNames(assets, SourcePath);
    }

    /// <summary>Label-free instance for synthetic network checks (and tests
    /// that build overlays without a route).</summary>
    public JunctionOverlay()
    {
    }

    // ------------------------------------------------------------ name source

    private void LoadNames(SceneAssets assets, string path)
    {
        if (ReadJunctionDocuments98(assets, path) is not { } documents) return;
        using var doc = JsonDocument.Parse(documents.Attachments);
        if (doc.RootElement.TryGetProperty("schema", out JsonElement schema) &&
            schema.GetString() != "native-source-attachments/1")
            throw new InvalidDataException($"{path}: unsupported attachment schema");
        var sourceIds89 = LoadSourceLeverRecordIds89(documents.Scenery);
        bool highland = assets.MapId == HighlandCompoundDriver98.Map && _nativeRoute?.Sha256 == HighlandProfile4Placement98.TrackSha;
        bool northbay = assets.MapId == NorthbayFreeDrive98.MapId;
        var importedNames = !documents.Edited && (highland || northbay)
            ? NativeMapNameSource.Load(Path.GetDirectoryName(path)!) : null;
        // fix8 (user report 7 Nov 2026): Rosworth's imported lever records all carry yaw 0, so every arrow pair was
        // drawn along world X whatever way the track ran. The lever MODELS already use the presentation yaw from
        // trackside_orientation926.json (saved TrackCoordinate tangent; the same formula reproduces the original
        // routes' lever yaws to 0.0 degrees). The arrows now use that same yaw, so they lie across the actual track.
        string directory = Path.GetDirectoryName(path)!;
        // Edited documents have rebased OBS offsets. Baked stock yaws are
        // joined by their audited placement slots in the same way as Scene.
        var presentation929 = documents.Edited ? new() :
            LoadPresentationYaws929(Path.Combine(directory, "trackside_orientation926.json"));
        var placementYaws = documents.Edited
            ? TracksideOrientation.LoadPresentationOrientations926(directory, assets.Placements) : new();
        var scenery = assets.NativeRemainingPlan93?.Scenery;
        var completion = assets.NativeCompletion93 is null ? null : NativeCompletionBindings93.Require(assets);
        foreach (JsonElement row in doc.RootElement.GetProperty("instances")
                     .EnumerateArray())
        {
            if (!row.TryGetProperty("tag", out JsonElement tag) ||
                tag.GetString() != "bOnj")
                continue;
            string name = row.TryGetProperty("name", out JsonElement n)
                ? n.GetString() ?? "" : "";
            if (!row.TryGetProperty("resolvedPosition", out JsonElement pos) &&
                !row.TryGetProperty("position", out pos))
                continue;
            Vector3? transverse = null;
            float? leverYaw929 = row.TryGetProperty("recordOffset", out var leverOffset929) &&
                presentation929.TryGetValue(leverOffset929.GetInt32(), out float presented929) ? presented929 :
                row.TryGetProperty("yaw", out JsonElement yaw) ? yaw.GetSingle() : null;
            bool session = SessionLeverBank98(row);
            uint? sourceId = row.TryGetProperty("recordOffset", out var offset89) &&
                sourceIds89.TryGetValue((session, offset89.GetInt32()), out uint id89) ? id89 : null;
            if (importedNames is not null && !session && sourceId is uint actor &&
                importedNames.TryActor("route:native:route:" + actor, out var original) &&
                original.Family == NativeMapNameFamily.Junction)
            {
                name = original.AuthoredName.Length == 0 ? "Unnamed junction" : original.AuthoredName;
                if (highland)
                    leverYaw929 = MathHelper.RadiansToDegrees(row.GetProperty("rotation").GetSingle());
            }
            int placement = row.TryGetProperty("placementIndices", out var placements) &&
                placements.GetArrayLength() == 1 ? placements[0].GetInt32() : -1;
            Vector3 position = new(pos[0].GetSingle(), pos[1].GetSingle(), pos[2].GetSingle());
            if (documents.Edited && (uint)placement < (uint)assets.Placements.Count)
            {
                var placed = assets.Placements[placement];
                position = placed.Position;
                leverYaw929 = scenery?.MovedTracksidePlacements98.Contains(placement) != true &&
                    placementYaws.TryGetValue(placement, out float bakedYaw) ? bakedYaw : placed.YawDeg;
            }
            if (leverYaw929 is float leverDegrees929)
            {
                float angle = MathHelper.DegreesToRadians(leverDegrees929);
                transverse = new Vector3(MathF.Cos(angle), 0f, -MathF.Sin(angle));
            }
            uint? sourceHandle = row.TryGetProperty("resolvedHandle", out var handle) ? handle.GetUInt32() : null;
            float? sourceDistance = row.TryGetProperty("resolvedDistance", out var distance) ? distance.GetSingle() : null;
            bool? sourceForward = row.TryGetProperty("resolvedForward", out var facing) ? facing.GetBoolean() : null;
            uint? attachmentHandle = sourceHandle ??
                (row.TryGetProperty("handle", out var rawHandle) ? rawHandle.GetUInt32() : null);
            if (documents.Edited && attachmentHandle is uint saved &&
                _nativeRoute?.SerializedLinks98.GetValueOrDefault(saved)?.IsDetached98 == true)
                continue;
            int? preparedVertex = null;
            if (completion is not null && _nativeRoute is not null &&
                sourceHandle is uint span && sourceDistance is float metres && sourceForward is bool forward &&
                completion.Geometry.NativeCurves.TryGetValue(span, out var curve) &&
                NativeJunctionDisplay.TryResolveKnot(_nativeRoute, span, metres, forward, curve.TraversalLength, out uint knot) &&
                completion.Rail.KnotVertices.TryGetValue(knot, out int vertex))
                preparedVertex = vertex;
            _named.Add(new NamedJunction
            {
                Name = name,
                SourceSession98 = session,
                SourcePlacement98 = placement,
                SourceRecordId89 = sourceId,
                Kuid = row.TryGetProperty("kuid",out var kuid)?kuid.GetString()??"":"",
                Position = position,
                TransverseAxis = transverse,
                SourceHandle = sourceHandle,
                SourceDistance = sourceDistance,
                SourceForward = sourceForward,
                Hidden98 = scenery?.HiddenPlacements.Contains(placement) == true,
                PreparedVertex98 = preparedVertex,
            });
        }
    }

    private static Dictionary<int, float> LoadPresentationYaws929(string path)
    {
        var result = new Dictionary<int, float>();
        if (!File.Exists(path)) return result;
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllBytes(path));
        foreach (JsonElement row in doc.RootElement.GetProperty("instances").EnumerateArray())
        {
            float yaw = row.GetProperty("yaw").GetSingle();
            if (float.IsFinite(yaw)) result[row.GetProperty("recordOffset").GetInt32()] = yaw;
        }
        return result;
    }

    /// <summary>Bind native levers through their saved coordinate's original
    /// endpoint resolver, then the controller's authored knot/vertex join.
    /// Detached fixtures without a native owner retain the proximity mapping.</summary>
    public void MapNames(TrackNetwork network)
    {
        _namesMapped = true;
        if (_named.Count == 0)
            return;
        if (network.JunctionController is { } owner && _nativeRoute is not null)
        {
            var vertices = new Dictionary<uint, int>();
            foreach (int vertex in owner.MappedVertices)
                if (owner.TryGetPointControl(vertex, out var point, out _))
                    vertices.Add(point.Knot, vertex);
            if (_nativeRoute.Sha256 == HighlandProfile4Placement98.TrackSha &&
                ReferenceEquals(network.AuthoredRoute, _nativeRoute))
            {
                var levers = _named.Where(lever => !lever.SourceSession98 && lever.SourceRecordId89.HasValue)
                    .ToDictionary(lever => "native:route:" + lever.SourceRecordId89.GetValueOrDefault(), StringComparer.Ordinal);
                foreach (var record in owner.Records)
                {
                    if (!vertices.TryGetValue(record.Knot, out int vertex) || !levers.TryGetValue(record.Id, out var lever))
                        continue;
                    lever.MappedVertex = vertex;
                    lever.MappedDistance = (network.Vertex(vertex) - lever.Position).Length;
                    if (!_labelAtVertex.TryAdd(vertex, lever) && !ReferenceEquals(_labelAtVertex[vertex], lever))
                        throw new InvalidDataException("Multiple Highland lever actors own one fitted vertex.");
                }
                return;
            }
            foreach (NamedJunction named in _named.OrderBy(n => n.Hidden98).ThenBy(n => n.Name.Length == 0))
            {
                if (named.SourceHandle is not uint handle || named.SourceDistance is not float distance ||
                    named.SourceForward is not bool facing ||
                    !owner.TryResolveLeverKnot(handle, distance, facing, out uint knot) ||
                    !vertices.TryGetValue(knot, out int vertex) || _labelAtVertex.ContainsKey(vertex)) continue;
                named.MappedVertex = vertex;
                named.MappedDistance = (network.Vertex(vertex) - named.Position).Length;
                _labelAtVertex.Add(vertex, named);
            }
            return;
        }
        var candidates = new List<(float D, int V)>();
        foreach (NamedJunction named in _named.OrderBy(n => n.Hidden98).ThenBy(n => n.Name.Length == 0))
        {
            if (ReferenceEquals(network.AuthoredRoute, _nativeRoute) && named.PreparedVertex98 is int prepared)
            {
                int vertex = network.CanonicalTrackVertex(prepared);
                if (_labelAtVertex.TryAdd(vertex, named))
                {
                    named.MappedVertex = vertex;
                    named.MappedDistance = (network.Vertex(vertex) - named.Position).Length;
                }
                continue;
            }
            candidates.Clear();
            for (int v = 0; v < network.VertexCount; v++)
            {
                if (!network.IsSwitch(v))
                    continue;
                float d = (network.Vertex(v) - named.Position).Length;
                if (d <= NameMatchRadius)
                    candidates.Add((d, v));
            }
            candidates.Sort((a, b) => a.D.CompareTo(b.D));
            foreach ((float d, int v) in candidates)
            {
                if (_labelAtVertex.ContainsKey(v))
                    continue;
                named.MappedVertex = v;
                named.MappedDistance = d;
                _labelAtVertex[v] = named;
                break;
            }
        }
    }

    public string? NameAt(int vertex) =>
        _labelAtVertex.TryGetValue(vertex, out NamedJunction? named)
            ? named.Name : null;

    public Vector3 VisualOrigin(TrackNetwork network, int vertex) =>
        _labelAtVertex.TryGetValue(vertex, out NamedJunction? lever)
            ? lever.Position : network.Vertex(vertex);

    public Vector3 VisualAxis(TrackNetwork network, int vertex, int incoming)
    {
        if (_labelAtVertex.TryGetValue(vertex, out NamedJunction? lever) &&
            lever.TransverseAxis is Vector3 axis) return axis;
        // Label-free synthetic networks have no attachment transform. Preserve a
        // world-fixed transverse stem axis; never substitute camera.Right.
        Vector3 stem = BranchDirection(network, vertex, incoming);
        Vector3 fallback = Vector3.Cross(stem, Vector3.UnitY);
        return fallback.LengthSquared > 1e-8f ? Vector3.Normalize(fallback) : Vector3.UnitX;
    }

    // ------------------------------------------------------- routing helpers

    /// <summary>Direction leaving <paramref name="vertex"/> along an edge.</summary>
    public static Vector3 OutDirection(TrackNetwork network, int edge, int vertex)
    {
        TrackNetwork.EdgeInfo info = network.Edge(edge);
        int far = info.A == vertex ? info.B : info.A;
        Vector3 d = network.Vertex(far) - network.Vertex(vertex);
        return d.LengthSquared > 1e-12f ? Vector3.Normalize(d) : Vector3.UnitZ;
    }

    /// <summary>Rendered tangent of a branch at the vertex (the smooth curve
    /// the train and the track repetition use), pointing away from the
    /// vertex.</summary>
    public static Vector3 BranchDirection(TrackNetwork network, int vertex,
        int edge)
    {
        TrackNetwork.EdgeInfo info = network.Edge(edge);
        float s = info.A == vertex ? 0f : info.Length;
        Vector3 d = network.TangentAt(edge, s);
        if (info.B == vertex)
            d = -d;
        return d.LengthSquared > 1e-12f ? Vector3.Normalize(d) : Vector3.UnitZ;
    }

    /// <summary>Canonical display approach for a junction the active train is
    /// not heading for: the edge whose arrival direction pairs most directly
    /// with another outgoing edge (the through route). This mirrors the
    /// original "single track end" view without hardcoding left/right.</summary>
    public static int CanonicalIncoming(TrackNetwork network, int vertex)
    {
        ReadOnlySpan<int> incident = network.IncidentEdges(vertex);
        int best = -1;
        float bestDot = -2f;
        foreach (int a in incident)
        {
            if (!network.IsDrivable(a))
                continue;
            Vector3 inDir = -OutDirection(network, a, vertex);
            foreach (int b in incident)
            {
                if (b == a || !network.IsDrivable(b))
                    continue;
                float dot = Vector3.Dot(inDir, OutDirection(network, b, vertex));
                if (dot > bestDot)
                {
                    bestDot = dot;
                    best = a;
                }
            }
        }
        if (best >= 0)
            return best;
        foreach (int a in incident)
            if (network.IsDrivable(a))
                return a;
        return -1;
    }

    /// <summary>Walk the route ahead of a train with the live switch states and
    /// record the edge each switch will be entered from. This is the approach
    /// the arrows must describe, so a reversed or multi-branch approach is
    /// measured from the graph, never from a screen side.</summary>
    public static Dictionary<int, int> ArrivalEdges(TrackNetwork network,
        Train train, float maxMetres = ArrivalLookaheadMetres)
    {
        var arrivals = new Dictionary<int, int>();
        TrackPose pose = train.FrontPose;
        int travelSign = train.FrontPoseTravelSign;
        float budget = maxMetres;
        for (int guard = 0; guard < 4096 && budget > 0f; guard++)
        {
            TrackNetwork.EdgeInfo edge = network.Edge(pose.Edge);
            bool forwardEdge = travelSign * pose.Dir > 0;
            float toEnd = forwardEdge ? edge.Length - pose.S : pose.S;
            budget -= toEnd;
            int vertex = forwardEdge ? edge.B : edge.A;
            if (network.IsSwitch(vertex))
                arrivals.TryAdd(vertex, pose.Edge);
            if (!network.TryChooseNext(vertex, pose.Edge, out int next, out _))
                break;
            TrackNetwork.EdgeInfo nextInfo = network.Edge(next);
            bool movingForwardSpine = travelSign > 0;
            bool dirPositive = movingForwardSpine
                ? nextInfo.A == vertex : nextInfo.B == vertex;
            pose = new TrackPose
            {
                Edge = next,
                Dir = dirPositive ? (sbyte)1 : (sbyte)-1,
                S = dirPositive
                    ? (movingForwardSpine ? 0f : nextInfo.Length)
                    : (movingForwardSpine ? nextInfo.Length : 0f),
            };
        }
        return arrivals;
    }

    /// <summary>Predecessor edge of the route that leads into
    /// <paramref name="towardEdge"/> at a vertex (used to back a train up the
    /// approach chain when the immediate TLTR edge is shorter than the needed
    /// TrackCircuitBlock clearance).</summary>
    public static int FindApproach(TrackNetwork network, int vertex,
        int towardEdge)
    {
        ReadOnlySpan<int> incident = network.IncidentEdges(vertex);
        foreach (int p in incident)
        {
            if (p == towardEdge || !network.IsDrivable(p))
                continue;
            if (network.TryChooseNext(vertex, p, out int next, out _) &&
                next == towardEdge)
                return p;
        }
        return -1;
    }

    /// <summary>Length of the drivable approach chain behind an incoming edge
    /// (TLTR edges are short; a train needs more than one to stand clear of a
    /// switch for the TrackCircuitBlock check).</summary>
    public static float ApproachDepth(TrackNetwork network, int vertex,
        int incoming)
    {
        float total = 0f;
        int cur = vertex, edge = incoming;
        for (int guard = 0; guard < 512; guard++)
        {
            total += network.Edge(edge).Length;
            if (total >= 60f)
                return total;
            TrackNetwork.EdgeInfo info = network.Edge(edge);
            int far = info.A == cur ? info.B : info.A;
            int prev = FindApproach(network, far, edge);
            if (prev < 0)
                return total;
            cur = far;
            edge = prev;
        }
        return total;
    }

    /// <summary>Place the train's front coupler <paramref name="frontBack"/>
    /// metres before <paramref name="vertex"/> by walking the approach chain,
    /// travelling toward the vertex with the live switch states.</summary>
    public static void PlaceApproach(Train train, TrackNetwork network,
        int vertex, int incoming, float frontBack)
    {
        float remaining = frontBack;
        int cur = vertex, edge = incoming;
        for (int guard = 0; guard < 512; guard++)
        {
            TrackNetwork.EdgeInfo info = network.Edge(edge);
            if (info.Length >= remaining || guard == 511)
                break;
            remaining -= info.Length;
            int far = info.A == cur ? info.B : info.A;
            int prev = FindApproach(network, far, edge);
            if (prev < 0)
            {
                remaining = info.Length - 0.05f;
                break;
            }
            cur = far;
            edge = prev;
        }
        TrackNetwork.EdgeInfo place = network.Edge(edge);
        bool vertexIsB = place.B == cur;
        int wantDirection = vertexIsB ? 1 : -1;
        while (train.Direction != wantDirection)
            train.Reverse();
        float back = Math.Clamp(remaining, 0.05f,
            MathF.Max(0.05f, place.Length - 0.05f));
        float s = vertexIsB ? place.Length - back : back;
        train.PlaceFrontAt(new TrackPose { Edge = edge, S = s, Dir = 1 });
        train.Throttle = false;
        train.Brake = true;
    }

    // ----------------------------------------------------------- switch path

    /// <summary>True when the edge really is one of the vertex's incident
    /// edges; overlay state can go stale for one frame around a scene/train
    /// change and must never reach the core network with a bad index.</summary>
    public static bool ValidApproach(TrackNetwork network, int vertex,
        int incoming)
    {
        if (vertex < 0 || vertex >= network.VertexCount ||
            incoming < 0 || incoming >= network.EdgeCount)
            return false;
        foreach (int edge in network.IncidentEdges(vertex))
            if (edge == incoming)
                return true;
        return false;
    }

    /// <summary>The one switch consumer for overlay clicks: same lock gate and
    /// same <see cref="TrackNetwork.SetSwitchDirection"/> the J key
    /// (<see cref="TrackNetwork.ToggleJunction"/>) and the VM lever path use.
    /// Returns the actual refusal reason on failure.</summary>
    public static bool TrySwitch(TrackNetwork network, TrainSim? sim,
        Arrow arrow, out string reason)
    {
        if (network.JunctionController is { } owner)
            return arrow.PointState is { } state
                ? owner.TrySet(arrow.Vertex, state, sim, out reason)
                : owner.TryFittedRequest(arrow.Vertex, arrow.Incoming, arrow.BranchIndex, sim, out reason);
        if (!ValidApproach(network, arrow.Vertex, arrow.Incoming))
        {
            reason = "no junction branch at this overlay";
            return false;
        }
        if (sim is not null &&
            sim.IsVertexLockedByCurrentMembers93(arrow.Vertex))
        {
            reason = $"{network.JunctionLabel(arrow.Vertex)} locked by a train " +
                     "(TrackCircuitBlock)";
            return false;
        }
        List<int> branches = network.Branches(arrow.Vertex, arrow.Incoming);
        int count = branches.Count;
        if (count <= 0)
        {
            reason = $"{network.JunctionLabel(arrow.Vertex)} has no drivable " +
                     "branch from this approach";
            return false;
        }
        int wanted = ((arrow.BranchIndex % count) + count) % count;
        network.SetSwitchDirection(arrow.Vertex, arrow.Incoming, wanted);
        int after = network.GetSwitchDirection(arrow.Vertex, arrow.Incoming);
        if (after != wanted)
        {
            reason = $"{network.JunctionLabel(arrow.Vertex)} refused branch " +
                     $"{wanted + 1}/{count}";
            return false;
        }
        reason = $"{network.JunctionLabel(arrow.Vertex)} -> " +
                 $"{network.SwitchLabel(arrow.Vertex, arrow.Incoming)}";
        return true;
    }

    /// <summary>Activate the arrow the user clicked: an unselected arrow sets
    /// its own branch; the already-selected (green) arrow advances to the next
    /// branch, which is the original UserRequestToggle/ToggleJunction cycle.
    /// </summary>
    public static bool Activate(TrackNetwork network, TrainSim? sim,
        Arrow arrow, out string reason)
    {
        if (network.JunctionController is { } owner)
        {
            if (arrow.PointState is { } state)
            {
                if (!owner.TryGetPointControl(arrow.Vertex, out var point, out reason)) return false;
                return owner.Branch(point.Knot) == state
                    ? owner.TryCycle(arrow.Vertex, sim, out reason)
                    : owner.TrySet(arrow.Vertex, state, sim, out reason);
            }
            return owner.TryFittedRequest(arrow.Vertex, arrow.Incoming, arrow.BranchIndex, sim, out reason);
        }
        if (!ValidApproach(network, arrow.Vertex, arrow.Incoming))
        {
            reason = "no junction branch at this overlay";
            return false;
        }
        if (network.GetSwitchDirection(arrow.Vertex, arrow.Incoming) == arrow.BranchIndex)
        {
            if (sim is not null && sim.IsVertexLockedByCurrentMembers93(arrow.Vertex))
            {
                reason = $"{network.JunctionLabel(arrow.Vertex)} locked by a " +
                         "train (TrackCircuitBlock)";
                return false;
            }
            int next = network.ToggleJunction(arrow.Vertex, arrow.Incoming);
            if (next < 0)
            {
                reason = $"{network.JunctionLabel(arrow.Vertex)} has no branch " +
                         "to toggle";
                return false;
            }
            reason = $"{network.JunctionLabel(arrow.Vertex)} -> " +
                     $"{network.SwitchLabel(arrow.Vertex, arrow.Incoming)}";
            return true;
        }
        return TrySwitch(network, sim, arrow, out reason);
    }

    // ---------------------------------------------------------------- build

    /// <summary>Rebuild the visible arrow/label set for one frame. Every
    /// junction of the active train's live route ahead that is in front of the
    /// camera, inside <see cref="MaxDrawDistance"/> and on screen is drawn (the
    /// original frames show 2-4 labelled junctions at once), each with one name
    /// label above its pair. Safe to call without a GL context (the headless
    /// check uses it); GL textures are created lazily in <see cref="Draw"/>.</summary>
    public void Build(TrackNetwork? network, TrainSim? sim, Train? activeTrain,
        Camera? camera, int width, int height, bool visible)
    {
        HelperIconScale98=sim?.WorldSettings.HelperIconScale98 ?? 1f;
        Arrows.Clear();
        Labels.Clear();
        FocusVertex = -1;
        FocusIncoming = -1;
        FocusFromTrain = false;
        if (!visible || network is null || camera is null ||
            width <= 0 || height <= 0)
            return;
        if (!_namesMapped)
            MapNames(network);
        Matrix4 viewProj = camera.ViewMatrix *
            camera.ProjectionMatrix(width / (float)height);
        var candidates = new List<(int Vertex, int Incoming, float Score, float Focus)>();
        bool fromTrain = activeTrain is not null;
        // build97-fix3: every junction in view gets its arrows whether or not an application Train is active (a route-placed
        // consist driven as a native manager has none; the old single nearest-the-centre fallback made the arrows jump between
        // junctions as the camera moved). The arrival edge still comes from the active train when there is one.
        Dictionary<int, int>? arrivals = activeTrain is not null ? ArrivalEdges(network, activeTrain) : null;
        Vector2 centre = new(width * 0.5f, height * 0.5f);
        foreach (int vertex in SwitchVertices97f3(network)) // build97-fix3: junctions only (was every track vertex)
        {
            if (!InView(network, camera, viewProj, width, height, vertex, 0f, out Vector2 screen))
                continue;
            int incoming = arrivals is not null && arrivals.TryGetValue(vertex, out int approach)
                ? approach : CanonicalIncoming(network, vertex);
            float distance = (VisualOrigin(network, vertex) - camera.Position).Length;
            candidates.Add((vertex, incoming, distance, (screen - centre).LengthSquared + distance * .01f));
        }
        if (candidates.Count == 0)
            return;
        // build97-fix3: the per-frame cap keeps the NEAREST junctions (the farthest are a few pixels); the screen-centre order
        // dropped near junctions at the screen edges and they popped back as the view turned.
        candidates.Sort((a, b) => a.Score.CompareTo(b.Score));
        float bestFocus97f3 = float.MaxValue;
        int drawnJunctions = 0;
        foreach ((int Vertex, int Incoming, float Score, float Focus) candidate in candidates)
        {
            if (drawnJunctions >= MaxDrawnJunctions97f2) // build97-fix2: was 8
                break;
            int vertex = candidate.Vertex;
            if (_labelAtVertex.TryGetValue(vertex, out var placement) && placement.Hidden98) continue;
            int incoming = candidate.Incoming;
            NativePointControl? point = null;
            if (network.JunctionController is { } owner)
            {
                if (!owner.TryGetPointControl(vertex, out point, out _)) continue;
                incoming = point.Incoming;
            }
            if (incoming < 0 || !ValidApproach(network, vertex, incoming))
            {
                incoming = CanonicalIncoming(network, vertex);
                if (incoming < 0)
                    continue;
            }
            List<int> branches = point is null ? network.Branches(vertex, incoming)
                : point.Positions.Select(p => p.Edge).ToList();
            if (branches.Count == 0)
                continue;
            int selected = point is null ? network.GetSwitchDirection(vertex, incoming)
                : point.Positions.ToList().FindIndex(p => p.State == network.JunctionController!.Branch(point.Knot));
            if (selected < 0 || selected >= branches.Count)
                selected = 0;
            bool playerLocked93=IsPlayerPointLocked93(network,sim,vertex);
            int built = 0;
            for (int k = 0; k < branches.Count; k++)
            {
                int? displayCode = null;
                if (point is not null)
                {
                    if (_nativeRoute is null || !_labelAtVertex.TryGetValue(vertex, out var lever) ||
                        lever.SourceHandle is not uint handle || lever.SourceForward is not bool facing ||
                        !NativeJunctionDisplay.TryCode(_nativeRoute, point.Knot, handle, facing,
                            point.Positions[k].State, out int code)) continue;
                    displayCode = code;
                }
                Arrow? arrow = BuildArrow(network, camera, viewProj, width,
                    height, vertex, incoming, point?.Positions[k].FittedDirection ?? k,
                    branches[k], k == selected, VisualOrigin(network, vertex),
                    VisualAxis(network, vertex, incoming),
                    point is null ? null : branches, point?.Positions[k].State, displayCode);
                if (arrow is not null)
                {
                    arrow.PlayerLocked93=playerLocked93;
                    Arrows.Add(arrow);
                    built++;
                }
            }
            // Unmapped/undrawable candidates must not consume a visible slot
            // or become the keyboard focus while another usable lever is hidden.
            if (built == 0)
                continue;
            drawnJunctions++;
            if (NameAt(vertex) is string text && text.Length > 0)
                BuildLabel(network, camera, vertex, text, playerLocked93,viewProj,width,height);
            if (candidate.Focus < bestFocus97f3) // build97-fix3: focus = the drawn junction nearest the view centre
            {
                bestFocus97f3 = candidate.Focus;
                FocusVertex = vertex;
                FocusIncoming = incoming;
                FocusFromTrain = fromTrain;
            }
        }
    }

    /// <summary>Billboard visibility filter shared by the route-ahead and
    /// fallback selection: in front of the camera, inside
    /// <see cref="MaxDrawDistance"/> and inside the viewport margin.</summary>
    private bool InView(TrackNetwork network, Camera camera,
        Matrix4 viewProj, int width, int height, int vertex, float minForward,
        out Vector2 screen)
    {
        screen = default;
        Vector3 position = VisualOrigin(network, vertex);
        Vector3 to = position - camera.Position;
        float distance = to.Length;
        if (distance > ShowDistance97f2 || distance <= 1e-3f)
            return false;
        // build97-fix3: test the whole arrow cluster, not just the lever point: arrows of a junction at the screen edge or
        // right beside the camera vanished while still on screen. The original draws them with the junction object.
        Vector3 cluster = position + Vector3.UnitY * HelperDimensions98(HelperIconScale98).CentreHeight;
        float ahead = Vector3.Dot(cluster - camera.Position, camera.Forward);
        if (ahead <= -ClusterRadius97f3)
            return false;
        if (ahead < ClusterRadius97f3)
        {
            // camera inside/beside the cluster: keep it; BuildArrow drops the arrows that are wholly behind the camera
            screen = new Vector2(width * .5f, height * .5f);
            return true;
        }
        if (!TryProject(viewProj, cluster, width, height, out screen, out _))
            return false;
        float focal = height * .5f / MathF.Tan(MathHelper.DegreesToRadians(camera.EffectiveFovDegrees) * .5f);
        float margin = MathF.Max(40f, ClusterRadius97f3 * focal / ahead);
        return screen.X >= -margin && screen.X <= width + margin &&
               screen.Y >= -margin && screen.Y <= height + margin;
    }

    /// <summary>No-train fallback: the junction nearest the view centre that
    /// is in front of the camera and inside the draw distance.</summary>
    private int NearestJunctionToCamera(TrackNetwork network,
        Camera camera, Matrix4 viewProj, int width, int height)
    {
        int best = -1;
        float bestScore = float.MaxValue;
        Vector2 centre = new(width * 0.5f, height * 0.5f);
        for (int v = 0; v < network.VertexCount; v++)
        {
            if (!network.IsSwitch(v))
                continue;
            Vector3 vertex = VisualOrigin(network, v);
            Vector3 to = vertex - camera.Position;
            float distance = to.Length;
            if (distance > ShowDistance97f2 || distance <= 1e-3f)
                continue;
            if (Vector3.Dot(Vector3.Normalize(to), camera.Forward) <= 0.25f)
                continue;
            if (!TryProject(viewProj, vertex, width, height, out Vector2 screen,
                    out _))
                continue;
            if (screen.X < -40f || screen.X > width + 40f ||
                screen.Y < -40f || screen.Y > height + 40f)
                continue;
            float score = (screen - centre).LengthSquared + distance * 0.01f;
            if (score < bestScore)
            {
                bestScore = score;
                best = v;
            }
        }
        return best;
    }

    /// <summary>Native axis-constrained billboard: local transverse x stays
    /// fixed to the lever, while the other axis turns towards the camera.
    /// This preserves the slant and foreshortening seen during the original
    /// junction clip's camera orbit. Selection never changes geometry.</summary>
    private Arrow? BuildArrow(TrackNetwork network, Camera camera,
        Matrix4 viewProj, int width, int height, int vertex, int incoming,
        int branchIndex, int edge, bool selected, Vector3 origin, Vector3 transverse,
        IReadOnlyList<int>? pointEdges = null, sbyte? pointState = null,
        int? nativeDisplayCode = null)
    {
        Vector3 branch = BranchDirection(network, vertex, edge);
        // Assign branches to authored world sides, never camera sides. Camera
        // movement may project those sides in reverse; it cannot reassign them.
        int count = pointEdges?.Count ?? network.Branches(vertex, incoming).Count;
        int rank;
        if (nativeDisplayCode is int code)
            rank = code == 0 ? 0 : code == 2 ? count - 1 : 1;
        else
            rank = (pointEdges ?? network.Branches(vertex, incoming))
                .OrderBy(e => Vector3.Dot(BranchDirection(network, vertex, e), transverse))
                .ThenBy(e => e).ToList().IndexOf(edge);
        return BuildBranchArrow98(camera, viewProj, width, height, vertex, incoming, branchIndex, edge,
            selected, origin, transverse, branch, count, rank, pointState);
    }

    private Arrow? BuildBranchArrow98(Camera camera, Matrix4 viewProj, int width, int height,
        int vertex, int incoming, int branchIndex, int edge, bool selected, Vector3 origin,
        Vector3 transverse, Vector3 branch, int count, int rank, sbyte? pointState)
    {
        Vector3 baseAnchor = origin;
        bool baseProjected97f3 = TryProject(viewProj, baseAnchor, width, height,
            out Vector2 baseScreen, out float depth);
        float alpha = ArrowOpacity98(depth > 0f ? 1f / depth : 0f, selected);
        bool threeWay = count == 3;
        bool centreArrow = threeWay && rank == 1;
        float lane = rank - (count - 1) * 0.5f;
        if (threeWay && !centreArrow) lane = rank == 0 ? -0.5f : 0.5f;
        float sign = lane < 0f ? -1f : 1f;
        // Space the three controls slightly farther from their shared origin.
        // Ordinary two-way arrows keep their native dimensions and layout.
        var dimensions = HelperDimensions98(HelperIconScale98);
        float arrowSize = 2f*dimensions.HalfExtent;
        float gap = threeWay ? arrowSize * 0.1f : 0f;
        float laneCentre = lane * arrowSize + sign * gap;
        Vector3 forward = camera.Forward;
        Vector3 up = Vector3.Cross(transverse, forward);
        // Exact end-on viewing can collapse a cylindrical billboard. A stable
        // vertical fallback avoids NaNs; it does not rotate the authored axis.
        if (up.LengthSquared < 1e-8f) up = Vector3.UnitY;
        else up = Vector3.Normalize(up);
        bool upReversed = up.Y < 0f;
        if (upReversed) up = -up;
        Vector3 along = transverse * sign;
        // Native slot 1 is the straight branch. Keep its world-upright
        // billboard for ordinary views, and tilt toward screen up near overhead
        // so the rendered arrow and its pick surface still have usable area.
        if (centreArrow)
        {
            Vector3 across = Vector3.Cross(Vector3.UnitY, forward);
            if (across.LengthSquared < 1e-8f)
                across = Vector3.Cross(camera.Up, forward);
            if (across.LengthSquared < 1e-8f) across = transverse;
            up = Vector3.Normalize(across);
            Vector3 screenUp = Vector3.Normalize(Vector3.Cross(forward, up));
            float overhead = Math.Clamp((MathF.Abs(forward.Y) - 0.75f) / 0.25f, 0f, 1f);
            along = Vector3.Normalize(Vector3.Lerp(Vector3.UnitY, screenUp, overhead));
            upReversed = false;
        }
        if (!float.IsFinite(along.X) || !float.IsFinite(along.Y) ||
            !float.IsFinite(along.Z) || along.LengthSquared < 1e-6f)
            return null;
        float z = Vector3.Dot(baseAnchor - camera.Position, forward);
        Vector3 halfWidth = along * dimensions.HalfExtent;
        Vector3 halfHeight = up * dimensions.HalfExtent;
        Vector3 centreLineStart = origin + Vector3.UnitY * dimensions.CentreHeight +
            (centreArrow ? along * gap : transverse * (laneCentre - sign * dimensions.HalfExtent));
        Vector3 centre = centreLineStart + halfWidth;
        Vector3[] quad =
        {
            centre - halfWidth - halfHeight, // 0 tail-bottom
            centre - halfWidth + halfHeight, // 1 tail-top
            centre + halfWidth + halfHeight, // 2 tip-top
            centre + halfWidth - halfHeight, // 3 tip-bottom
        };
        var screenQuad = new Vector2[4];
        var screenDepths = new float[4];
        bool projected97f3 = baseProjected97f3 && z > 0.05f;
        float nearest97f3 = float.MaxValue, farthest97f3 = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            float along97f3 = Vector3.Dot(quad[i] - camera.Position, forward);
            nearest97f3 = MathF.Min(nearest97f3, along97f3); farthest97f3 = MathF.Max(farthest97f3, along97f3);
            if (!TryProject(viewProj, quad[i], width, height,
                    out screenQuad[i], out float d))
            { projected97f3 = false; continue; }
            depth = MathF.Min(depth, d);
            screenDepths[i] = d;
        }
        if (!projected97f3)
        {
            // build97-fix3: partly behind the camera = draw-only (no screen data, not tappable); wholly behind = nothing.
            if (farthest97f3 <= 0.05f)
                return null;
            return new Arrow
            {
                Vertex = vertex, Incoming = incoming, BranchIndex = branchIndex, Edge = edge, PointState = pointState,
                Selected = selected, BaseAnchor = baseAnchor, Transverse98 = transverse, Tail = quad[0], Tip = quad[3], Direction = branch,
                Alpha = alpha, Depth = MathF.Max(.05f, nearest97f3), Quad = quad,
                Length=arrowSize,Width=arrowSize,HeadWidth=ArrowHeadWidth*HelperIconScale98,ShaftWidth=ArrowShaftWidth*HelperIconScale98,
                MirrorU = (sign < 0f) != upReversed, TailGroundY = origin.Y, TipGroundY = origin.Y,
            };
        }
        float minX = MathF.Min(MathF.Min(screenQuad[0].X, screenQuad[1].X),
            MathF.Min(screenQuad[2].X, screenQuad[3].X));
        float maxX = MathF.Max(MathF.Max(screenQuad[0].X, screenQuad[1].X),
            MathF.Max(screenQuad[2].X, screenQuad[3].X));
        float minY = MathF.Min(MathF.Min(screenQuad[0].Y, screenQuad[1].Y),
            MathF.Min(screenQuad[2].Y, screenQuad[3].Y));
        float maxY = MathF.Max(MathF.Max(screenQuad[0].Y, screenQuad[1].Y),
            MathF.Max(screenQuad[2].Y, screenQuad[3].Y));
        if (maxX < -8f || minX > width + 8f || maxY < -8f ||
            minY > height + 8f)
            return null;
        float focalY = height * 0.5f / MathF.Tan(
            MathHelper.DegreesToRadians(camera.EffectiveFovDegrees) * 0.5f);
        float pxPerMetre = focalY / z;
        if (!(pxPerMetre > 1e-3f) || !float.IsFinite(pxPerMetre))
            return null;
        // Detect the pass of the sampling loop on the art centreline (quad
        // centre height) so picking and the acceptance checks share the same
        // numbers as the rendered billboard.
        var centers = new Vector3[ArrowSteps + 1];
        var laterals = new Vector3[ArrowSteps + 1];
        var screenCenters = new Vector2[ArrowSteps + 1];
        var screenHalf = new float[ArrowSteps + 1];
        float halfThicknessPx = ArrowHeadWidth * HelperIconScale98 * pxPerMetre * 0.5f *
            HitHalfWidthFactor;
        for (int i = 0; i <= ArrowSteps; i++)
        {
            float t = i / (float)ArrowSteps;
            centers[i] = Vector3.Lerp(centreLineStart,
                centreLineStart + along * arrowSize, t);
            laterals[i] = up;
            if (!TryProject(viewProj, centers[i], width, height,
                    out screenCenters[i], out _))
                return null;
            screenHalf[i] = MathF.Max(1.5f, halfThicknessPx);
        }
        return new Arrow
        {
            Vertex = vertex,
            Incoming = incoming,
            BranchIndex = branchIndex,
            Edge = edge,
            PointState = pointState,
            Selected = selected,
            BaseAnchor = baseAnchor,
            Transverse98 = transverse,
            Tail = quad[0],
            Tip = quad[3],
            Direction = branch,
            Alpha = alpha,
            Depth = depth,
            Quad = quad,
            ScreenQuad = screenQuad,
            ScreenDepths = screenDepths,
            MirrorU = (sign < 0f) != upReversed,
            ThreeWay97f11 = threeWay,
            TailGroundY = origin.Y,
            TipGroundY = origin.Y,
            Length = arrowSize,
            Width = arrowSize,
            ShaftWidth = ArrowShaftWidth*HelperIconScale98,
            HeadWidth = ArrowHeadWidth*HelperIconScale98,
            Centers = centers,
            Laterals = laterals,
            ScreenCenters = screenCenters,
            ScreenHalfWidths = screenHalf,
            Centroid = screenCenters[screenCenters.Length / 2],
            ScreenAngle = MathF.Atan2(screenCenters[^1].Y-screenCenters[0].Y,
                screenCenters[^1].X-screenCenters[0].X),
            ScreenBase = baseScreen,
            ScreenTail = screenCenters[0],
            ScreenTip = screenCenters[screenCenters.Length - 1],
        };
    }

    /// <summary>One name centred between the arrows, at the measured cluster height.</summary>
    private void BuildLabel(TrackNetwork network, Camera camera, int vertex,
        string text, bool playerLocked93, Matrix4 viewProj, int width, int height)
        => BuildLabelAt98(camera, vertex, text, playerLocked93, viewProj, width, height,
            VisualOrigin(network, vertex), network.Vertex(vertex));

    private void BuildLabelAt98(Camera camera, int vertex, string text, bool playerLocked93,
        Matrix4 viewProj, int width, int height, Vector3 origin, Vector3? rangeAnchor = null)
    {
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (Arrow arrow in Arrows)
        {
            if (arrow.Vertex != vertex)
                continue;
            for (int i=0;i<arrow.ScreenQuad.Length;i++)
            {
                Vector2 p=arrow.ScreenQuad[i];
                if (HelperIconScale98!=1f)
                {
                    var unscaled=arrow.BaseAnchor+(arrow.Quad[i]-arrow.BaseAnchor)/HelperIconScale98;
                    if (TryProject(viewProj,unscaled,width,height,out var reference,out _)) p=reference;
                }
                minX = MathF.Min(minX, p.X);
                maxX = MathF.Max(maxX, p.X);
                minY = MathF.Min(minY, p.Y);
                maxY = MathF.Max(maxY, p.Y);
            }
        }
        if (minY == float.MaxValue)
            return;
        float centreX = (minX + maxX) * 0.5f;
        float top = minY + (maxY - minY) * LabelClusterFraction - LabelTextHeight * .5f;
        // build97-fix2: original label window (~333 m, fading in to full alpha at 200 m); arrows stay without it.
        float alpha97f2 = LabelAlpha97f2(Vector3.Dot(origin - camera.Position, camera.Forward));
        if (alpha97f2 <= 0f)
            return;
        if (HelperIconScale98!=1f)
        {
            Vector3 anchor=origin;
            float depth=Vector3.Dot(anchor-camera.Position,camera.Forward);
            if(depth>0)
            {
                float q=1f/depth;
                var baseline=anchor+Vector3.UnitY*HelperName98(q,1f).Height;
                var scaled=anchor+Vector3.UnitY*HelperName98(q,HelperIconScale98).Height;
                if(TryProject(viewProj,baseline,width,height,out var from,out _) && TryProject(viewProj,scaled,width,height,out var to,out _))
                {
                    centreX+=to.X-from.X;
                    top+=to.Y-from.Y+(1f-HelperIconScale98)*LabelTextHeight*.5f;
                }
            }
        }
        Labels.Add(new Label
        {
            TextHeight=LabelTextHeight*HelperIconScale98,
            Alpha97f2 = alpha97f2,
            Vertex = vertex,
            Text = text,
            Anchor = origin,
            Screen = new Vector2(centreX, top),
            Locked = playerLocked93,
            Distance = ((rangeAnchor ?? origin) - camera.Position).Length,
            Visible = top > -LabelTextHeight,
            ArrowTop = minY,
            ArrowCenterX = centreX,
        });
    }

    private static bool IsPlayerPointLocked93(TrackNetwork network,TrainSim? sim,int vertex)
        =>network.JunctionController is{} owner?!owner.CanChangePoint93(vertex,sim,out _):
            sim is not null&&sim.IsVertexLockedByCurrentMembers93(vertex);

    /// <summary>Closest drawn arrow centreline under a screen point; equal
    /// distances resolve to the arrow nearest the camera, so one click can
    /// only ever reach one branch of one junction.</summary>
    public bool TryHit(Vector2 point, out Arrow arrow) => TryHit(point, out arrow, 0f);

    internal bool TryHit(Vector2 point, out Arrow arrow, float padding) =>
        TryHit(point, out arrow, padding, includeLocked: false);

    // MOJunction hover 0x365af0 reaches MapObject::Hover 0x4dc864 on locked points.
    internal bool TryRevealHit98(Vector2 point, out Arrow arrow) =>
        TryHit(point, out arrow, 0f, includeLocked: true);

    private bool TryHit(Vector2 point, out Arrow arrow, float padding, bool includeLocked)
    {
        arrow = null!;
        float bestDistance = float.MaxValue;
        float bestDepth = float.MaxValue;
        foreach (Arrow candidate in Arrows)
        {
            if (!candidate.Hits(point, includeLocked))
                continue;
            float distance = candidate.CenterlineDistance(point);
            if (distance < bestDistance - 0.5f ||
                (MathF.Abs(distance - bestDistance) <= 0.5f &&
                 candidate.Depth < bestDepth))
            {
                bestDistance = distance;
                bestDepth = candidate.Depth;
                arrow = candidate;
            }
        }
        if (arrow is not null || padding <= 0f) return arrow is not null;
        // Use a small allowance around the head only if no visible arrow
        // silhouette took this input. The same resolver owns down and up.
        float bestPaddedDistance = padding * padding;
        foreach (Arrow candidate in Arrows)
        {
            if (!candidate.ThreeWay97f11 || candidate.PlayerLocked93 || candidate.ScreenCenters.Length == 0) continue;
            float distance = (point - candidate.HitPoint).LengthSquared;
            if (distance >= bestPaddedDistance) continue;
            bestPaddedDistance = distance;
            arrow = candidate;
        }
        return arrow is not null;
    }

    internal static bool TryProject(Matrix4 viewProj, Vector3 world, int width,
        int height, out Vector2 screen, out float depth)
    {
        Vector4 clip = Vector4.TransformRow(new Vector4(world, 1f), viewProj);
        screen = default;
        depth = clip.W;
        if (clip.W <= 1e-4f)
            return false;
        Vector3 ndc = new(clip.X / clip.W, clip.Y / clip.W, clip.Z / clip.W);
        screen = new Vector2((ndc.X * 0.5f + 0.5f) * width,
            (1f - (ndc.Y * 0.5f + 0.5f)) * height);
        return ndc.Z is >= 0f and <= 1.001f;
    }

    // ----------------------------------------------------------------- draw

    private void EnsureGl()
    {
        if (_shader is not null)
            return;
        _shader = new Shader("""
            #version 430 core
            layout(location=0) in vec3 aPos;
            layout(location=1) in vec2 aUv;
            layout(location=2) in vec4 aColor;
            uniform mat4 uViewProj;
            out vec2 vUv; out vec4 vColor;
            void main()
            {
                gl_Position = uViewProj * vec4(aPos, 1.0);
                vUv = aUv; vColor = aColor;
            }
            """, """
            #version 430 core
            in vec2 vUv; in vec4 vColor;
            uniform sampler2D uTex;
            uniform bool uSpotPass;
            out vec4 FragColor;
            void main()
            {
                vec4 t = texture(uTex, vUv);
                if (uSpotPass)
                {
                    float a = t.a * vColor.a;
                    if (a < 0.01) discard;
                    FragColor = vec4(vColor.rgb, a);
                }
                else
                    FragColor = t * vColor;
            }
            """);
        _vao = GL.GenVertexArray();
        _vbo = GL.GenBuffer();
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false,
            9 * sizeof(float), 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false,
            9 * sizeof(float), 3 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false,
            9 * sizeof(float), 5 * sizeof(float));
        GL.BindVertexArray(0);
        string dir = Path.Combine(AppContext.BaseDirectory, "ui");
        _texArrowOn = LoadTexture(Path.Combine(dir, "hud_junction_arrow_on.png"));
        _texArrowOff = LoadTexture(Path.Combine(dir, "hud_junction_arrow_off.png"));
        _texLock = LoadTexture(Path.Combine(dir, "hud_junction_lock.png"));
        _texSpot = LoadTexture(Path.Combine(dir, "hud_junction_spot.png"));
    }

    private static int LoadTexture(string path)
    {
        if (!File.Exists(path))
            return 0;
        using FileStream fs = File.OpenRead(path);
        ImageResult image = ImageResult.FromStream(fs,
            ColorComponents.RedGreenBlueAlpha);
        int handle = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, handle);
        GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8,
            image.Width, image.Height, 0, PixelFormat.Rgba,
            PixelType.UnsignedByte, image.Data);
        GL.TexParameter(TextureTarget.Texture2D,
            TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D,
            TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D,
            TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D,
            TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        return handle;
    }

    /// <summary>Ordinary selected and unselected MOJunction vertex colours.</summary>
    public static readonly Vector4 SelectedTint = new(0f, 1f, 0f, 1f);
    public static readonly Vector4 UnselectedTint = new(1f, 0f, 0f, 1f);
    public static readonly Vector4 SetGreen = new(72 / 255f, 195 / 255f, 18 / 255f, 1f);
    public static readonly Vector4 ReverseRed = new(214 / 255f, 72 / 255f, 59 / 255f, 1f);

    // MOJunction 0x3666e4: lock badge is a camera-facing world billboard.
    internal static void AppendLockBadge98(List<float> vertices, Vector3 origin, Vector3 viewRight,
        Vector3 viewUp, float inverseDepth, bool projected, float factor, float fade)
    {
        float labelScale = projected && inverseDepth > .003f
            ? HelperName98(inverseDepth, factor).Scale : 0f;
        Vector3 centre = origin + Vector3.UnitY * (2f + labelScale * 3.5f) - viewUp;
        float halfExtent = .2f * MathF.Max(1f, factor * (labelScale * 3f));
        float alpha = PackArrowOpacity98(ArrowOpacity98(inverseDepth, false) * fade);
        Vector3 h = viewRight * halfExtent, v = viewUp * halfExtent;
        Vector3 topLeft = centre - h + v, topRight = centre + h + v;
        Vector3 bottomLeft = centre - h - v, bottomRight = centre + h - v;
        Add(topLeft, 0f, 0f);
        Add(topRight, 1f, 0f);
        Add(bottomRight, 1f, 1f);
        Add(topLeft, 0f, 0f);
        Add(bottomRight, 1f, 1f);
        Add(bottomLeft, 0f, 1f);

        void Add(Vector3 p, float u, float v)
        {
            vertices.Add(p.X); vertices.Add(p.Y); vertices.Add(p.Z);
            vertices.Add(u); vertices.Add(v);
            vertices.Add(1f); vertices.Add(1f); vertices.Add(1f); vertices.Add(alpha);
        }
    }

    private readonly HashSet<int> _drawnLockBadges98 = new();

    public void Draw(Camera camera, int width, int height,
        NativeMapObjectCameraTarget89? sourceTarget89=null,float sourceClock89=0)
    {
        if (Arrows.Count == 0 || width <= 0 || height <= 0)
            return;
        EnsureGl();
        if (_shader is null || _texArrowOn == 0 || _texArrowOff == 0)
            return;
        Matrix4 view = camera.ViewMatrix;
        Matrix4 viewProj = view * camera.ProjectionMatrix(width / (float)height);
        // Multiple junctions paint without a depth test: draw the far
        // billboards first so the nearer junction is never hidden by one it
        // occludes in the original view.
        var ordered = Arrows.OrderByDescending(a => a.Depth).ToList();
        _shader.Use();
        _shader.SetMatrix("uViewProj", viewProj);
        _shader.SetInt("uTex", 0);
        // The original junction decals are not depth-tested; they paint over
        // the world (a decal is visible over a building in the reference).
        GL.Disable(EnableCap.DepthTest);
        GL.DepthMask(false);
        GL.Disable(EnableCap.CullFace);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.BindVertexArray(_vao);
        DrawSpots();
        DrawLocks();
        DrawTint(SelectedTint, _texArrowOn);
        DrawTint(UnselectedTint, _texArrowOff);
        GL.BindVertexArray(0);
        GL.DepthMask(true);
        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.CullFace);
        GL.Disable(EnableCap.Blend);

        bool IsSourceCameraTarget(NamedJunction? lever) =>
            sourceTarget89 is not null && sourceTarget89.MapId == _mapId89 &&
            lever is { SourceSession98: false, SourceRecordId89: uint record } &&
            record == sourceTarget89.RecordId;

        void DrawSpots()
        {
            if(_texSpot==0)return;
            _vertices.Clear();
            Vector4 spotTint89=NativeJunctionSpot89.RasterTint(1,false,sourceClock89);
            for(int i=0;i<ordered.Count;i++)
            {
                Arrow arrow=ordered[i];
                bool seen=false;
                for(int j=0;j<i;j++)if(ordered[j].Vertex==arrow.Vertex){seen=true;break;}
                if(seen)continue;
                _labelAtVertex.TryGetValue(arrow.Vertex, out var lever);
                Vector3 axis = arrow.Transverse98.LengthSquared > 0f
                    ? arrow.Transverse98 : lever?.TransverseAxis ?? Vector3.UnitX;
                float fade97f9 = VertexAlpha97f9(arrow.Vertex);
                if (fade97f9 <= 0f) continue;
                spotTint89 = NativeJunctionSpot89.RasterTint(fade97f9, IsSourceCameraTarget(lever), sourceClock89);
                Vector3[] q=NativeJunctionVisual89.SpotQuad(arrow.BaseAnchor,axis,HelperIconScale98);
                Add(q[0],0,0);Add(q[1],0,1);Add(q[2],1,1);
                Add(q[0],0,0);Add(q[2],1,1);Add(q[3],1,0);
            }
            if(_vertices.Count==0)return;
            _shader.SetInt("uSpotPass", 1);
            SubmitVertices(_texSpot);
            _shader.SetInt("uSpotPass", 0);
            void Add(Vector3 p,float u,float v)
            {
                _vertices.Add(p.X);_vertices.Add(p.Y);_vertices.Add(p.Z);
                _vertices.Add(u);_vertices.Add(v);
                _vertices.Add(spotTint89.X);_vertices.Add(spotTint89.Y);_vertices.Add(spotTint89.Z);_vertices.Add(spotTint89.W);
            }
        }

        void DrawLocks()
        {
            if (_texLock == 0) return;
            _vertices.Clear();
            _drawnLockBadges98.Clear();
            Vector3 viewRight = view.Column0.Xyz;
            Vector3 viewUp = view.Column1.Xyz;
            foreach (Arrow arrow in ordered)
            {
                if (!arrow.PlayerLocked93 || !_drawnLockBadges98.Add(arrow.Vertex)) continue;
                float fade = VertexAlpha97f9(arrow.Vertex);
                if (fade <= 0f) continue;
                // The original point projection admits normalized coordinates inside (-1, 2).
                bool projected = TryProject(viewProj, arrow.BaseAnchor, width, height,
                    out Vector2 screen, out float depth) &&
                    screen.X > -width && screen.X < 2f * width &&
                    screen.Y > -height && screen.Y < 2f * height;
                float inverseDepth = depth > 0f ? 1f / depth : 0f;
                AppendLockBadge98(_vertices, arrow.BaseAnchor, viewRight, viewUp, inverseDepth,
                    projected, HelperIconScale98, fade);
            }
            SubmitVertices(_texLock);
        }

        void DrawTint(Vector4 tint, int texture)
        {
            _vertices.Clear();
            foreach (Arrow arrow in ordered)
            {
                if (arrow.Selected != (texture == _texArrowOn))
                    continue;
                float fade97f9 = VertexAlpha97f9(arrow.Vertex); // build97-fix9: original overlay fade (+0x334)
                if (fade97f9 <= 0f)
                    continue;
                Vector4 colour = arrow.Selected && IsSourceCameraTarget(_labelAtVertex.GetValueOrDefault(arrow.Vertex))
                    ? NativeJunctionSpot89.RasterSelectedArrowTint98(fade97f9, sourceClock89)
                    : new(tint.X, tint.Y, tint.Z, PackArrowOpacity98(arrow.Alpha * fade97f9));
                Vector3[] q = arrow.Quad;
                if (q.Length < 4)
                    continue;
                AddCorner(q[0], 0f, 1f);
                AddCorner(q[1], 1f, 1f);
                AddCorner(q[2], 1f, 0f);
                AddCorner(q[0], 0f, 1f);
                AddCorner(q[2], 1f, 0f);
                AddCorner(q[3], 0f, 0f);

                void AddCorner(Vector3 p, float u, float v)
                {
                    if (arrow.MirrorU) u = 1f-u;
                    _vertices.Add(p.X); _vertices.Add(p.Y); _vertices.Add(p.Z);
                    _vertices.Add(u); _vertices.Add(v);
                    _vertices.Add(colour.X); _vertices.Add(colour.Y);
                    _vertices.Add(colour.Z); _vertices.Add(colour.W);
                }
            }
            SubmitVertices(texture);
        }

        void SubmitVertices(int texture)
        {
            if (_vertices.Count == 0) return;
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, texture);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            int count=_vertices.Count;
            if(_uploadVertices83.Length<count)Array.Resize(ref _uploadVertices83,Math.Max(count,_uploadVertices83.Length*2));
            _vertices.CopyTo(_uploadVertices83);
            GL.BufferData(BufferTarget.ArrayBuffer, count * sizeof(float),
                _uploadVertices83, BufferUsageHint.StreamDraw);
            GL.DrawArrays(PrimitiveType.Triangles, 0, count / 9);
        }
    }

    /// <summary>Lock badge texture for the screen-space HUD pass (0 = missing).</summary>
    public int LockTexture
    {
        get
        {
            EnsureGl();
            return _texLock;
        }
    }

    public void Dispose()
    {
        if (_texArrowOn != 0) GL.DeleteTexture(_texArrowOn);
        if (_texArrowOff != 0) GL.DeleteTexture(_texArrowOff);
        if (_texLock != 0) GL.DeleteTexture(_texLock);
        if (_texSpot != 0) GL.DeleteTexture(_texSpot);
        _shader?.Dispose();
        if (_vbo != 0) GL.DeleteBuffer(_vbo);
        if (_vao != 0) GL.DeleteVertexArray(_vao);
    }
}
