#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine
{
    internal readonly record struct MissingSceneryOccurrence98(SurveyorNativeKuid Resource, Vector3 Position)
    {
        internal static bool IsOrdinary(uint tag, SurveyorNativeKuid resource) =>
            tag is 0x6d4f424a or 0x6d6f6273 && resource.Content != uint.MaxValue &&
            resource != default && resource != SurveyorS1Source.WorldOriginResource98;

        internal static bool TryRead(byte[] bytes, SurveyorNativeRecord row,
            out MissingSceneryOccurrence98 missing, out byte layer)
        {
            missing = default;
            layer = 0;
            if (!IsOrdinary(row.Tag, row.Asset) ||
                !SurveyorWideCatalog97.TryPose(bytes, row, out var pose, out _, out _, out _, out layer))
                return false;
            return TryAt(row.Asset, pose, out missing);
        }

        internal static bool TryReadOriginal(byte[] bytes, SurveyorNativeRecord row, out MissingSceneryOccurrence98 missing)
        {
            if (TryRead(bytes, row, out missing, out _)) return true;
            if (!IsOrdinary(row.Tag, row.Asset) || !SurveyorNativeRecords.HasLegacyObjectHeader98(bytes)) return false;

            // The original OBS8 Actor0 has 29 bytes, with no layer byte.
            // MapObject v3 (ANG1 0x4ddbf0) stores it after version and
            // color, followed by its length-prefixed terminated name.
            int actor = row.PayloadOffset;
            if (row.Tag == 0x6d6f6273)
            {
                if (row.PayloadLength != 29) return false;
            }
            else
            {
                if (row.PayloadLength < 42 || NativeBytes.U32(bytes, actor) != 3 ||
                    NativeBytes.U32(bytes, actor + 37) != (uint)(row.PayloadLength - 41) ||
                    bytes[actor + row.PayloadLength - 1] != 0) return false;
                actor += 8;
            }
            if (bytes[actor] != 0 ||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(NativeBytes.U32(bytes, actor + 17))) ||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(NativeBytes.U32(bytes, actor + 21))) ||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(NativeBytes.U32(bytes, actor + 25)))) return false;
            return TryAt(row.Asset, SurveyorNativeCoordinate.Read(bytes, actor + 1), out missing);
        }

        private static bool TryAt(SurveyorNativeKuid resource, SurveyorNativeCoordinate pose, out MissingSceneryOccurrence98 missing)
        {
            missing = new(resource, new((float)(pose.SectorX * 720d + pose.X), pose.Z,
                -(float)(pose.SectorY * 720d + pose.Y)));
            return IsFinite(missing.Position);
        }

        internal static bool IsFinite(Vector3 position) =>
            float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
    }

    public sealed partial class Scene
    {
        internal Func<IReadOnlyList<MissingSceneryOccurrence98>>? SurveyorMissingScenery98;
        private IReadOnlyList<MissingSceneryOccurrence98>? _driverMissingScenery98;

        internal IReadOnlyList<MissingSceneryOccurrence98> MissingScenery98() =>
            SurveyorMissingScenery98 is { } edit ? edit() : _driverMissingScenery98 ??= ReadDriverMissingScenery98();

        private IReadOnlyList<MissingSceneryOccurrence98> ReadDriverMissingScenery98()
        {
            if (Assets.NativeRemainingPlan93 is { } plan)
                return plan.Scenery.Actors.Values.Where(row => !row.Hidden && row.PlacementIndices.Count == 0 &&
                        row.ResolvedCoordinate is null && row.Actor.Coordinate is null &&
                        MissingSceneryOccurrence98.IsOrdinary(row.Actor.Tag, row.Actor.Resource) &&
                        MissingSceneryOccurrence98.IsFinite(row.RenderPosition))
                    .Select(row => new MissingSceneryOccurrence98(row.Actor.Resource, row.RenderPosition)).ToArray();
            if (RouteCatalogues98.Find(Assets.MapId) is null) return [];
            return ReadMissingSceneryWithExternalOwners98(NativeEffectiveMetadata93.DirectoryFor(Assets),
                Assets.MapId, Assets.ExternalSceneryActorBanks98);
        }

        internal static IReadOnlyList<MissingSceneryOccurrence98> ReadOriginalMissingScenery98(string directory, string map) =>
            ReadMissingSceneryWithExternalOwners98(directory, map, []);

        internal static IReadOnlyList<MissingSceneryOccurrence98> ReadMissingSceneryWithExternalOwners98(
            string directory, string map, IReadOnlyList<ExternalSceneryActorBank98> actorBanks)
        {
            string obsPath = Path.Combine(directory, "native-source", "route", "mapfile.obs");
            string drawPath = Path.Combine(directory, "source_scenery.json");
            if (!File.Exists(obsPath) || !File.Exists(drawPath)) return [];
            try
            {
                UserSessionRegistry93.NoLinks(obsPath);
                UserSessionRegistry93.NoLinks(drawPath);
                if (new FileInfo(obsPath).Length > 32 * 1024 * 1024 ||
                    new FileInfo(drawPath).Length > 32 * 1024 * 1024)
                    throw new InvalidDataException("Missing scenery source exceeds the route read budget.");
                byte[] bytes = File.ReadAllBytes(obsPath);
                byte[] ledger = File.ReadAllBytes(drawPath);
                using var manifest = JsonDocument.Parse(ledger);
                var root = manifest.RootElement;
                if (root.GetProperty("schema").GetString() != "source-scenery/1")
                    throw new InvalidDataException("Missing scenery source has the wrong scene ledger schema.");
                string obsHash = NativeDomainBytes93.Hash(bytes);
                if (root.TryGetProperty("sourceObsSha256", out var pinned))
                {
                    if (pinned.GetString() != obsHash)
                        throw new InvalidDataException("Missing scenery source does not match the route OBS.");
                }
                else
                {
                    // The generic route preparer pins both files through the same
                    // native map authority that the existing junction reader uses.
                    var hashes = NativeMapNameSource.Load(directory).SourceHashes;
                    if (hashes.GetValueOrDefault("mapfile.obs") != obsHash ||
                        hashes.GetValueOrDefault("source_scenery.json") != NativeDomainBytes93.Hash(ledger))
                        throw new InvalidDataException("Missing scenery source has no verified original OBS and scene ledger pair.");
                }
                var drawn = root.GetProperty("records").EnumerateArray()
                    .Where(row => (!row.TryGetProperty("bank", out var bank) || bank.GetString() != "session") &&
                        row.GetProperty("placementIndices").GetArrayLength() > 0)
                    .Select(row => row.GetProperty("recordId").GetUInt32()).ToHashSet();
                var external = actorBanks.Where(bank => bank.ObsSha256 == obsHash).ToArray();
                var missing = new List<MissingSceneryOccurrence98>();
                foreach (var row in new SurveyorNativeRecords(bytes, 0, 9).Records)
                    if (!drawn.Contains(row.Id) && MissingSceneryOccurrence98.TryReadOriginal(bytes, row, out var marker) &&
                        !external.Any(bank => bank.Actors.TryGetValue(row.Id, out var kuid) && kuid == marker.Resource.ToString()))
                        missing.Add(marker);
                if (missing.Count > 0)
                    Console.Error.WriteLine($"Missing scenery in {map}: {missing.Count} placed actors, " +
                        $"{missing.Select(marker => marker.Resource).Distinct().Count()} requested KUIDs.");
                return missing;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or JsonException or
                KeyNotFoundException or InvalidOperationException)
            {
                Console.Error.WriteLine($"Missing scenery markers for {map}: {error.Message}");
                return [];
            }
        }
    }

    public sealed partial class Renderer
    {
        private const int MissingSceneryBatchSize98 = 256;
        private InstancedMesh? _missingSceneryBox98, _missingSceneryLabel98;
        private static readonly SceneMaterial MissingSceneryRed98 = new()
        {
            Id = 0, Name = "Missing", BaseColor = new(1, .04f, .03f, 1), Unlit98 = true
        };

        private void DrawMissingScenery98(Scene scene, Camera camera, Matrix4 viewProj, Frustum frustum)
        {
            int count = 0;
            bool started = false;
            Vector3 up = Vector3.Cross(camera.Right, camera.Forward);
            foreach (var occurrence in scene.MissingScenery98())
            {
                Vector3 point = occurrence.Position;
                if ((point - camera.Position).LengthSquared > 120 * 120 ||
                    !frustum.IntersectsAabb(point - new Vector3(2, .1f, 2), point + new Vector3(2, 3.6f, 2))) continue;
                if (!started)
                {
                    _missingSceneryBox98 ??= MakeMissingSceneryBox98();
                    _missingSceneryLabel98 ??= MakeMissingSceneryLabel98();
                    _shader.Use();
                    _shader.SetMatrix("uViewProj", viewProj);
                    _shader.SetInt("uInstanced", 1);
                    _shader.SetInt("uUseVertexColor", 0);
                    _shader.SetInt("uDebugFlat", 0);
                    ApplyMaterial(MissingSceneryRed98, false, true);
                    GL.Disable(EnableCap.CullFace);
                    started = true;
                }
                _missingSceneryBox98!.Scratch[count] = Matrix4.CreateTranslation(point);
                _missingSceneryLabel98!.Scratch[count] = new Matrix4(new(camera.Right, 0), new(up, 0),
                    new(-camera.Forward, 0), new(point + new Vector3(0, 2.2f, 0), 1));
                if (++count == MissingSceneryBatchSize98) Flush();
            }
            if (!started) return;
            if (count != 0) Flush();
            _shader.SetInt("uInstanced", 0);
            GL.Enable(EnableCap.CullFace);

            void Flush()
            {
                _missingSceneryBox98!.Upload(count);
                _missingSceneryBox98.Draw(count, PrimitiveType.Lines);
                Count(0, count);
                _missingSceneryLabel98!.Upload(count);
                _missingSceneryLabel98.Draw(count);
                Count(_missingSceneryLabel98.IndexCount, count);
                count = 0;
            }
        }

        private static InstancedMesh MakeMissingSceneryBox98()
        {
            float[] vertices =
            [
                -1, .06f, -1, 0, 1, 0, 1, .06f, -1, 0, 1, 0,
                 1, 2,   -1, 0, 1, 0, -1, 2,   -1, 0, 1, 0,
                -1, .06f,  1, 0, 1, 0, 1, .06f,  1, 0, 1, 0,
                 1, 2,    1, 0, 1, 0, -1, 2,    1, 0, 1, 0
            ];
            uint[] lines =
            [
                0, 1, 1, 2, 2, 3, 3, 0, 4, 5, 5, 6, 6, 7, 7, 4,
                0, 4, 1, 5, 2, 6, 3, 7, 0, 2, 1, 3, 4, 6, 5, 7,
                0, 7, 3, 4, 1, 6, 2, 5
            ];
            return new(vertices, lines, 6, MissingSceneryBatchSize98);
        }

        private static InstancedMesh MakeMissingSceneryLabel98()
        {
            var glyphs = TracksideWorldName98.Geometry(TracksideWorldName98.Display("Missing"));
            float center = (glyphs.Min.X + glyphs.Max.X) * .5f;
            float scale = 3f / (glyphs.Max.X - glyphs.Min.X);
            for (int index = 0; index < glyphs.Vertices.Length; index += 6)
            {
                glyphs.Vertices[index] = (glyphs.Vertices[index] - center) * scale;
                glyphs.Vertices[index + 1] = (glyphs.Vertices[index + 1] - glyphs.Min.Y) * scale;
            }
            return new(glyphs.Vertices, glyphs.Indices, 6, MissingSceneryBatchSize98);
        }
    }
}

namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    public sealed partial class SurveyorS1Source
    {
        internal void AppendMissingScenery98(HashSet<uint> drawn, Func<byte, bool> visible,
            List<MissingSceneryOccurrence98> missing)
        {
            Ready();
            drawn.UnionWith(SceneData.Instances.Select(instance => instance.ActorId));
            foreach (var row in _currentObsRows98)
                if (!drawn.Contains(row.Id) && MissingSceneryOccurrence98.TryRead(_bytes, row, out var occurrence, out byte layer) &&
                    visible(layer))
                    missing.Add(occurrence);
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    internal sealed partial class SurveyorEditorScene
    {
        private readonly HashSet<uint> _originalDrawnScenery98 = [];
        private readonly HashSet<uint> _originalProfileDrawnScenery98 = [];
        private IReadOnlyList<MissingSceneryOccurrence98> _missingScenery98 = [];
        private (long Route, long Session, string Fingerprint)? _missingSceneryStamp98;

        private IReadOnlyList<MissingSceneryOccurrence98> ReadMissingScenery98()
        {
            var stamp = (_route.Generation, _session.Generation, _layers.Fingerprint);
            if (_missingSceneryStamp98 == stamp) return _missingScenery98;
            var missing = new List<MissingSceneryOccurrence98>();
            _route.AppendMissingScenery98(new(_originalDrawnScenery98), Visible, missing);
            _session.AppendMissingScenery98(new(_originalProfileDrawnScenery98), Visible, missing);
            _missingScenery98 = missing;
            _missingSceneryStamp98 = stamp;
            return missing;

            bool Visible(byte layer) => (_layers.EffectiveFlags(layer) & 4) == 0;
        }
    }
}
#endif
