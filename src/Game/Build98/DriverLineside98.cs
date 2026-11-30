using OpenTK.Mathematics;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
#endif

namespace TrainzLab.Engine;

#if TRAINZLAB_SURVEYOR_90S1
internal readonly record struct DriverLinesideCamera98(uint Id, bool Session,
    SurveyorNativeCoordinate Eye, SurveyorNativeCoordinate Target, bool Tracking)
{
    internal Vector3 RenderEye => RenderLineside98(Eye);
    internal Vector3 RenderTarget => RenderLineside98(Target);

    private static Vector3 RenderLineside98(SurveyorNativeCoordinate p) =>
        new((float)(p.SectorX * 720d + p.X), p.Z, -(float)(p.SectorY * 720d + p.Y));

    // SectorPosition difference, ANG1 0x864878. The native vertical axis is Z.
    private static Vector3 Delta(SurveyorNativeCoordinate p, SurveyorNativeCoordinate eye) =>
        new((p.SectorX - eye.SectorX) * 720f + p.X - eye.X,
            (p.SectorY - eye.SectorY) * 720f + p.Y - eye.Y, p.Z - eye.Z);

    internal bool Candidate(SurveyorNativeCoordinate member, float tanHorizontal, float tanVertical,
        ref float nearest)
    {
        Vector3 d = Delta(member, Eye);
        float squared = d.Y * d.Y + d.X * d.X + d.Z * d.Z;
        float distance = squared == 0f ? 0f : squared * (1f / MathF.Sqrt(squared));
        if (!float.IsFinite(distance) || distance > nearest) return false;
        if (!Tracking)
        {
            Vector3 direction = Delta(Target, Eye);
            if (direction.X * direction.X + direction.Y * direction.Y < .0001f) direction = Vector3.UnitX;
            Vector3 forward = Vector3.Normalize(direction);
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitZ));
            Vector3 up = Vector3.Cross(right, forward);
            float depth = Dot(d, forward);
            if (depth < 1f || MathF.Abs(Dot(d, right) / depth) >= tanHorizontal ||
                MathF.Abs(Dot(d, up) / depth) >= tanVertical) return false;
        }
        nearest = distance;
        return true;
    }

    private static float Dot(Vector3 a, Vector3 b) => a.Y * b.Y + a.X * b.X + a.Z * b.Z;
}
#endif

public sealed partial class TrainzLabWindow
{
#if TRAINZLAB_SURVEYOR_90S1
    private Scene? _linesideScene98;
    private IReadOnlyList<DriverLinesideCamera98> _linesideCameras98 = Array.Empty<DriverLinesideCamera98>();
    private readonly List<SurveyorNativeCoordinate> _linesideMembers98 = new();
    private readonly List<DriverLinesideCamera98> _linesideEditedCameras98 = new();
    private DriverLinesideCamera98? _linesideWinner98;

    private void ResetDriverLineside98()
    {
        _linesideScene98 = null;
        _linesideCameras98 = Array.Empty<DriverLinesideCamera98>();
        _linesideEditedCameras98.Clear();
        _linesideMembers98.Clear();
        _linesideWinner98 = null;
    }

    private void LoadDriverLineside98(Scene scene)
    {
        ResetDriverLineside98();
        if ((scene.Assets.NativeRemainingPlan93?.Source ??
            scene.Assets.NativeCompletion93?.Snapshot.RemainingDomains93) is { } edited)
        {
            ReadBank(edited.Member("route/mapfile.obs"), false, edited.Layers);
            ReadBank(edited.Member("session/profile.obs"), true, edited.Layers);
            _linesideCameras98 = _linesideEditedCameras98;
        }
        else
        {
            // Use the already authenticated running map context, including the distinct British stock world.
            _linesideCameras98 = (ReferenceEquals(_mapAssets, scene.Assets) ? _mapNames : null)?.LinesideCameras98
                ?? NativeMapNameSource.Load(scene.Assets).LinesideCameras98;
            if (scene.Assets.MapId == NativeRouteContent111.Rosworth && _linesideCameras98.Count == 0)
            {
                // The legacy Rosworth metadata identifies bOmc rows but omits
                // their payloads. Read its exact installed OBS bank instead.
                string original = Path.Combine(scene.Assets.AssetsDir, "maps", NativeRouteContent111.Rosworth,
                    "surveyor", "bundles", "970000-3", "route", "mapfile.obs");
                const string hash = "652bce9b0d95c633fe24067cfa2c6053fb332bf73bc429a5c71fee60b3afdf4e";
                if (File.Exists(original))
                {
                    byte[] bytes = File.ReadAllBytes(original);
                    if (NativeDomainBytes93.Hash(bytes) == hash)
                    {
                        ReadBank(bytes, false, null);
                        _linesideCameras98 = _linesideEditedCameras98;
                    }
                }
            }
        }
        _linesideScene98 = scene;
    }

    private void ReadBank(byte[] bytes, bool session, NativeLayerPopulation93? layers)
    {
        var obs = new SurveyorNativeRecords(bytes, 0, 9);
        foreach (var row in obs.Records)
            if (SurveyorCameraRecord98.TryRead(bytes, row, out var frame) && frame.Type <= 1 &&
                layers?.Hidden(frame.Layer) != true)
                _linesideEditedCameras98.Add(new(row.Id, session, frame.Eye, frame.Target, frame.Type == 1));
    }
#endif

    private bool UpdateDriverLineside98(TrainVehicle selected, IReadOnlyList<TrainVehicle> members, Vector3 aim)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if (_scene is not { } scene || _network is not { } network || _camera is not { } camera)
            return false;
        if (!ReferenceEquals(_linesideScene98, scene)) LoadDriverLineside98(scene);

        // ANG1 0x3d2614 filters a 200 m spatial query, then ranks tracking
        // against the selected car and static cameras against all rail members.
        var selectedPoint = SurveyorCameraRecord98.Coordinate(network.PositionAt(selected.Pose));
        float vertical = MathF.Tan(MathHelper.DegreesToRadians(camera.EffectiveFovDegrees) * .5f);
        float horizontal = vertical * Math.Max(1, ClientSize.X) / Math.Max(1, ClientSize.Y);
        _linesideMembers98.Clear();
        bool collected = false;
        float nearest = 200f;
        DriverLinesideCamera98? winner = null;
        foreach (var candidate in _linesideCameras98)
        {
            if (candidate.Tracking)
            {
                if (candidate.Candidate(selectedPoint, horizontal, vertical, ref nearest)) winner = candidate;
                continue;
            }
            if (!collected)
            {
                foreach (var member in members)
                    _linesideMembers98.Add(SurveyorCameraRecord98.Coordinate(network.PositionAt(member.Pose)));
                collected = true;
            }
            foreach (var point in _linesideMembers98)
                if (candidate.Candidate(point, horizontal, vertical, ref nearest)) winner = candidate;
        }
        _linesideWinner98 = winner;
        if (winner is not { } chosen) return false;
        Vector3 eye = chosen.RenderEye;
        Vector3 target = chosen.Tracking ? aim : chosen.RenderTarget;
        Vector3 span = target - eye;
        if (span.X * span.X + span.Z * span.Z < .0001f) target = eye + Vector3.UnitX;
        camera.Position = eye;
        camera.LookAt(target);
        return true;
#else
        _camera?.LookAt(aim);
        return true;
#endif
    }
}
