#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    // ANG1 MOCamera::Read/Write 0x4e218c/0x4e2320: MapObject v4, then
    // camera version 0, SectorPosition target, and the camera type word.
    // The packaged Rosworth OBS uses this same frame, with its own tint.
    internal readonly record struct SurveyorCameraFrame98(SurveyorNativeCoordinate Eye,
        SurveyorNativeCoordinate Target, byte Layer, uint Type);

    internal static class SurveyorCameraRecord98
    {
        internal static readonly SurveyorNativeKuid Asset = new(6130, uint.MaxValue);
        private const int Size = 68, EyeAt = 10, TargetAt = 48, LayerAt = 38;
        // The base constructor reached from 0x4e1ef4 sets +0x328 at
        // 0x4d8d3c. The mobile little-endian writer emits that word.
        private const uint ConstructorTint = 0xffff0000;

        internal static bool TryRead(byte[] bytes, SurveyorNativeRecord row, out SurveyorCameraFrame98 camera)
        {
            camera = default;
            if (row.Tag != SurveyorNativeCameras98.Tag || row.Asset != Asset || row.PayloadLength != Size) return false;
            int at = row.PayloadOffset;
            if (NativeBytes.U32(bytes, at) != 4 || bytes[at + 8] != 0 || bytes[at + 9] != 1 ||
                NativeBytes.U32(bytes, at + 39) != 1 || bytes[at + 43] != 0 ||
                NativeBytes.U32(bytes, at + 44) != 0) return false;
            byte layer = bytes[at + LayerAt];
            var eye = SurveyorNativeCoordinate.Read(bytes, at + EyeAt);
            var target = SurveyorNativeCoordinate.Read(bytes, at + TargetAt);
            if (!Finite(eye) || !Finite(target) || layer is >= 64 and < 128 or >= 192) return false;
            camera = new(eye, target, layer, NativeBytes.U32(bytes, at + 64));
            return true;
        }

        private static bool Finite(SurveyorNativeCoordinate p) =>
            float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);

        internal static byte[] Construct(uint id, SurveyorCameraFrame98 camera)
        {
            var bytes = new byte[20 + Size];
            NativeBytes.U32(bytes, 0, id);
            NativeBytes.U32(bytes, 4, SurveyorNativeCameras98.Tag);
            NativeBytes.U32(bytes, 8, Asset.Content);
            NativeBytes.U32(bytes, 12, Asset.PackedUser);
            NativeBytes.U32(bytes, 16, Size);
            NativeBytes.U32(bytes, 20, 4);
            NativeBytes.U32(bytes, 24, ConstructorTint);
            bytes[29] = 1;
            bytes[20 + LayerAt] = camera.Layer;
            NativeBytes.U32(bytes, 59, 1);
            NativeBytes.U32(bytes, 84, camera.Type);
            WritePose(bytes, 20, camera);
            return bytes;
        }

        internal static void WritePose(byte[] bytes, int at, SurveyorCameraFrame98 camera)
        {
            camera.Eye.Bytes().CopyTo(bytes, at + EyeAt);
            camera.Target.Bytes().CopyTo(bytes, at + TargetAt);
        }

        internal static bool ValidateNew(byte[] bytes, SurveyorNativeRecord row)
        {
            if (!TryRead(bytes, row, out var camera)) return false;
            if (camera.Type > 1 || !bytes.AsSpan(row.Offset, 20 + Size).SequenceEqual(Construct(row.Id, camera)))
                throw new InvalidDataException("Added camera differs from its original constructor frame.");
            return true;
        }

        internal static bool NormalizePose(byte[] original, SurveyorNativeRecord before, byte[] edit,
            SurveyorNativeRecord after)
        {
            if (!TryRead(original, before, out var source) || !TryRead(edit, after, out _)) return false;
            WritePose(edit, after.PayloadOffset, source);
            return true;
        }

        internal static SurveyorNativeCoordinate Coordinate(Vector3 world) => Coordinate(world.X, -world.Z, world.Y);

        internal static Vector3 Delta(SurveyorNativeCoordinate from, SurveyorNativeCoordinate to) =>
            new((to.SectorX - from.SectorX) * 720f + (to.X - from.X), to.Z - from.Z,
                -((to.SectorY - from.SectorY) * 720f + (to.Y - from.Y)));

        internal static SurveyorNativeCoordinate MoveEye(SurveyorNativeCoordinate eye, SurveyorNativeCoordinate target)
        {
            // ANG1 0x48385c backs the actor two metres away from the aim, using
            // the view eye as the start. Add in the eye's sector before wrapping.
            var direction = Delta(eye, target);
            float square = direction.Z * direction.Z + direction.X * direction.X + direction.Y * direction.Y;
            if (square == 0f) return eye;
            var unit = direction * (1f / MathF.Sqrt(square));
            return Coordinate(eye.SectorX * 720d + (eye.X - (unit.X + unit.X)),
                eye.SectorY * 720d + (eye.Y + (unit.Z + unit.Z)), eye.Z - (unit.Y + unit.Y));
        }

        private static SurveyorNativeCoordinate Coordinate(double worldEast, double worldNorth, float height)
        {
            if (!double.IsFinite(worldEast) || !double.IsFinite(worldNorth) || !float.IsFinite(height))
                throw new ArgumentException("Camera coordinate must be finite.");
            double sx = Math.Floor(worldEast / 720d), sy = Math.Floor(worldNorth / 720d);
            float east = (float)(worldEast - sx * 720d), north = (float)(worldNorth - sy * 720d);
            if (east >= 720) { sx++; east = 0; }
            if (north >= 720) { sy++; north = 0; }
            if (sx < short.MinValue || sx > short.MaxValue || sy < short.MinValue || sy > short.MaxValue)
                throw new ArgumentException("Camera coordinate is outside the original signed-sector range.");
            return SurveyorNativeCoordinate.FromLocal((short)sx, (short)sy, east, north, height);
        }

        internal static SurveyorNativeCoordinate ShiftTarget(SurveyorCameraFrame98 camera, SurveyorNativeCoordinate eye)
        {
            // Keep the existing Move tool's aim while shifting both points.
            // Form the offset sector-relative to preserve the authored floats.
            double x = camera.Target.X + (double)eye.X - camera.Eye.X;
            double y = camera.Target.Y + (double)eye.Y - camera.Eye.Y;
            int sx = camera.Target.SectorX + eye.SectorX - camera.Eye.SectorX + (int)Math.Floor(x / 720d);
            int sy = camera.Target.SectorY + eye.SectorY - camera.Eye.SectorY + (int)Math.Floor(y / 720d);
            float east = (float)(x - Math.Floor(x / 720d) * 720d);
            float north = (float)(y - Math.Floor(y / 720d) * 720d);
            if (east >= 720) { sx++; east = 0; }
            if (north >= 720) { sy++; north = 0; }
            if (sx < short.MinValue || sx > short.MaxValue || sy < short.MinValue || sy > short.MaxValue)
                throw new ArgumentException("Camera target is outside the original signed-sector range.");
            return SurveyorNativeCoordinate.FromLocal((short)sx, (short)sy, east, north,
                (float)(camera.Target.Z + (double)eye.Z - camera.Eye.Z));
        }
    }

    public sealed partial class SurveyorEditorSession
    {
        internal (long Route, long Session) CameraGenerations98 => (_route.Generation, _session.Generation);
        internal List<SurveyorExtras96.CameraPoint> ReadCameras98() =>
            SurveyorNativeCameras98.Read(_route.Snapshot(), _session.Snapshot());
        internal bool CameraLayerVisible98(byte layer) => (_layers.EffectiveFlags(layer) & 4) == 0;
        internal void RequireCameraLayerEditable98(bool session, byte layer) => Destination(session, layer);

        internal void AddCamera98(byte layer, SurveyorNativeCoordinate eye, SurveyorNativeCoordinate target, uint type) =>
            AddCameraAt98(layer, eye, target, type, eye);

        internal void AddCameraFromTerrain98(byte layer, SurveyorNativeCoordinate eye, SurveyorNativeCoordinate target, uint type) =>
            AddCameraAt98(layer, eye, target, type, target);

        private void AddCameraAt98(byte layer, SurveyorNativeCoordinate eye, SurveyorNativeCoordinate target, uint type,
            SurveyorNativeCoordinate terrainPosition)
        {
            Ready();
            bool session = layer >= 128;
            Destination(session, layer);
            LoadedPosition(terrainPosition);
            Change(session ? Domain.Session : Domain.Route, "Add camera",
                () => Source(session).AddCamera98(new(eye, target, layer, type)));
        }

        internal void EditCamera98(bool session, uint id, SurveyorNativeCoordinate? eye)
        {
            Ready();
            var source = Source(session);
            var camera = source.ReadCamera98(id);
            Destination(session, camera.Layer);
            if (eye is { } position)
            {
                LoadedPosition(position);
                var target = SurveyorCameraRecord98.ShiftTarget(camera, position);
                ChangeCameraPose98(session, id, camera with { Eye = position, Target = target });
            }
            else
                Change(session ? Domain.Session : Domain.Route, "Delete camera", () => source.DeleteCamera98(id));
        }

        internal void MoveCameraFromTerrain98(bool session, uint id, SurveyorNativeCoordinate eye, SurveyorNativeCoordinate target)
        {
            Ready();
            var camera = Source(session).ReadCamera98(id);
            Destination(session, camera.Layer);
            LoadedPosition(target);
            if (eye != camera.Eye || target != camera.Target)
                ChangeCameraPose98(session, id, camera with { Eye = eye, Target = target });
        }

        private void ChangeCameraPose98(bool session, uint id, SurveyorCameraFrame98 camera) =>
            Change(session ? Domain.Session : Domain.Route, "Move camera", () => Source(session).MoveCamera98(id, camera));
    }

    public sealed partial class SurveyorEditorDesktop
    {
        private readonly record struct CameraPoseKey98(Vector3 Position, float Yaw, float Pitch, int Type)
        {
            internal CameraPoseKey98(SurveyorExtras96.CameraPoint point)
                : this(SurveyorExtras96.V(point.Position), point.Yaw, point.Pitch, point.Type) { }
        }

        private (long Route, long Session) _cameraGenerations98 = (-1, -1);
        private List<SurveyorExtras96.CameraPoint> _nativeCameraPoints98 = new();
        private readonly HashSet<CameraPoseKey98> _legacyCameraMirrors98 = new();
        private IReadOnlyList<SurveyorExtras96.CameraPoint> _cameraPoints98 = Array.Empty<SurveyorExtras96.CameraPoint>();
        private long _cameraViewRevision98 = -1;
        private SurveyorExtras96? _cameraExtras98;

        private void BindLegacyCameraMirrors98(byte[]? originalRoute, string? originalProfile)
        {
            _legacyCameraMirrors98.Clear();
            _cameraViewRevision98 = -1;
            if (Extras96.Cameras.Count == 0 || originalRoute is null) return;
            foreach (var point in SurveyorNativeCameras98.Read(new(originalRoute, 0, 9),
                originalProfile is null ? null : new(File.ReadAllBytes(originalProfile), 0, 9)))
                _legacyCameraMirrors98.Add(new(point));
        }

        internal IReadOnlyList<SurveyorExtras96.CameraPoint> CameraPoints98
        {
            get
            {
                var generations = _editor.CameraGenerations98;
                if (_cameraGenerations98 != generations)
                {
                    _nativeCameraPoints98 = _editor.ReadCameras98();
                    _cameraGenerations98 = generations;
                    _cameraViewRevision98 = -1;
                }
                if (_cameraViewRevision98 != _editor.Revision || !ReferenceEquals(_cameraExtras98, Extras96))
                {
                    // r329 could copy its whole seeded list into the tools
                    // document during a ruler edit. Suppress its copies even
                    // after the native record has moved or been deleted.
                    var nativePoses = _nativeCameraPoints98.Select(p => new CameraPoseKey98(p)).ToHashSet();
                    _cameraPoints98 = _nativeCameraPoints98
                        .Where(p => _editor.CameraLayerVisible98(p.NativeLayer))
                        .Concat(Extras96.Cameras.Where(legacy =>
                        {
                            var pose = new CameraPoseKey98(legacy);
                            return !_legacyCameraMirrors98.Contains(pose) && !nativePoses.Contains(pose);
                        }))
                        .ToArray();
                    _cameraViewRevision98 = _editor.Revision;
                    _cameraExtras98 = Extras96;
                }
                return _cameraPoints98;
            }
        }

        private void PlaceCamera98(Vector3 target)
        {
            int type = Math.Clamp(CameraType96, 0, SurveyorExtras96.CameraTypes.Length - 1);
            var pose = CameraPose96?.Invoke();
            if (type == 2)
            {
                var direction = target - (pose?.Eye ?? target + new Vector3(0, 10, 10));
                var camera = new SurveyorExtras96.CameraPoint
                {
                    Position = SurveyorExtras96.A(target + Vector3.UnitY * 3f),
                    Yaw = MathF.Atan2(direction.Z, direction.X), Pitch = -.15f, Type = type,
                    Name = "Camera " + (CameraPoints98.Count + 1)
                };
                CommitCameraRulerEdit96(candidate => candidate.Cameras.Add(camera));
            }
            else
            {
                if (pose is null) { Status = "Surveyor camera is unavailable."; return; }
                _editor.AddCameraFromTerrain98(ActiveLayer, SurveyorCameraRecord98.Coordinate(pose.Value.Eye),
                    SurveyorCameraRecord98.Coordinate(target), (uint)type);
            }
            Status = SurveyorExtras96.CameraTypes[type] + " camera placed.";
        }

        private void DeleteCamera98(SurveyorExtras96.CameraPoint camera)
        {
            if (camera.NativeId is uint id) _editor.EditCamera98(camera.NativeSession, id, null);
            else CommitCameraRulerEdit96(candidate => candidate.Cameras.Remove(camera));
        }

        private void MoveCamera98(SurveyorExtras96.CameraPoint camera, float[] position)
        {
            if (camera.NativeId is uint id)
                _editor.EditCamera98(camera.NativeSession, id, SurveyorCameraRecord98.Coordinate(SurveyorExtras96.V(position)));
            else
                CommitCameraRulerEdit96(candidate => candidate.Cameras[candidate.Cameras.IndexOf(camera)] = new()
                {
                    Position = position, Yaw = camera.Yaw, Pitch = camera.Pitch, Type = camera.Type, Name = camera.Name
                });
        }

        internal bool NativeCameraMoveActive98 { get; private set; }
        internal Func<SurveyorExtras96.CameraPoint, bool>? AdoptNativeCameraMove98 { get; set; }
        internal Action<Vector3>? RetargetNativeCameraMove98 { get; set; }
        private (SurveyorNativeCoordinate Eye, SurveyorNativeCoordinate Target)? _cameraDraftNativePose98;

        internal void PublishNativeCameraMove98(Vector3 eye, Vector3 target, bool firstPointerMove = false)
        {
            if (!NativeCameraMoveActive98 || (!firstPointerMove && !_cameraDraftNativePose98.HasValue)) return;
            var aim = SurveyorCameraRecord98.Coordinate(target);
            var actorEye = SurveyorCameraRecord98.MoveEye(SurveyorCameraRecord98.Coordinate(eye), aim);
            _cameraDraftNativePose98 = (actorEye, aim);
            _cameraDraftPosition96 = [actorEye.SectorX * 720f + actorEye.X, actorEye.Z, -(actorEye.SectorY * 720f + actorEye.Y)];
        }

        private void ClearNativeCameraMove98()
        {
            NativeCameraMoveActive98 = false;
            _cameraDraftNativePose98 = null;
        }

        private void BeginCameraMove98(int index)
        {
            if (index < 0)
            {
                Status = "Touch a camera to move it.";
                return;
            }
            var camera = CameraPoints98[index];
            if (camera.NativeId.HasValue)
            {
                _editor.RequireCameraLayerEditable98(camera.NativeSession, camera.NativeLayer);
                if (AdoptNativeCameraMove98?.Invoke(camera) != true)
                {
                    Status = "Surveyor camera is unavailable.";
                    return;
                }
                CameraType96 = camera.Type;
                NativeCameraMoveActive98 = true;
            }
            _cameraDrag96 = index;
            _pointer96 = true;
        }
    }
}

namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    public sealed partial class SurveyorS1Source
    {
        internal SurveyorCameraFrame98 ReadCamera98(uint id)
        {
            Ready();
            var row = Parse(_bytes).Record(id);
            if (!SurveyorCameraRecord98.TryRead(_bytes, row, out var camera))
                throw new NotSupportedException("Unsupported original camera record.");
            return camera;
        }

        internal void AddCamera98(SurveyorCameraFrame98 camera)
        {
            Ready();
            Position(camera.Eye);
            Position(camera.Target);
            Layer(camera.Layer);
            if (camera.Type > 1) throw new ArgumentException("Unknown authored camera type.");
            _ = RequireMembershipEnvelope98(_bytes, Parse(_bytes));
            uint id = _ids.Allocate(camera.Layer);
            try
            {
                Apply(WithMembership(_bytes, id, SurveyorCameraRecord98.Construct(id, camera)), new[] { id }, "Add camera");
                _createdIds.Add(id);
            }
            catch { _ids.Remove(id); throw; }
        }

        internal void MoveCamera98(uint id, SurveyorCameraFrame98 camera)
        {
            _ = ReadCamera98(id);
            Position(camera.Eye);
            Position(camera.Target);
            var row = Parse(_bytes).Record(id);
            var next = (byte[])_bytes.Clone();
            SurveyorCameraRecord98.WritePose(next, row.PayloadOffset, camera);
            Apply(next, new[] { id }, "Move camera");
        }

        internal void DeleteCamera98(uint id)
        {
            _ = ReadCamera98(id);
            Apply(WithMembership(_bytes, id, null), new[] { id }, "Delete camera");
            _ids.Remove(id);
        }
    }
}
#endif
