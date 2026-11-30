using System.Diagnostics;
using OpenTK.Graphics.OpenGL4;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private long _sceneryUploadTicks97f11;
    private long _sceneryDecodeTicks98, _sceneryTextureTicks98, _sceneryMeshTicks98;
    private long _sceneryTexImageTicks98, _sceneryMipmapTicks98;
    private int _sceneryTextureUploads98, _sceneryMeshUploads98;
    private uint _sceneryFrame97f11;

    private void ResetSceneryTransferTrace98()
    {
        _sceneryDecodeTicks98 = _sceneryTextureTicks98 = _sceneryMeshTicks98 = 0;
        _sceneryTexImageTicks98 = _sceneryMipmapTicks98 = 0;
        _sceneryTextureUploads98 = _sceneryMeshUploads98 = 0;
    }
    private bool _initialScenery97f11;
    private bool _preparingScenery97f11;
    private long _firstViewStart97f11;
    private OpenTK.Mathematics.Vector3 _firstViewOrigin97f11;
    private uint? _fleetViewStartFrame98;
    // The normal 1.5-second window gives 90 draws at 60 Hz. I/O stalls or
    // slow first frames should not consume those draws without doing work.
    private const uint FleetViewDrawLimit98 = 90;
    private const double InitialDrawUploadSeconds98 = .012d;
    private readonly HashSet<Texture> _approachTextures97f11 = new();

    private bool RetainApproachPixels97f11 => _firstViewStart97f11 == 0 ||
        Stopwatch.GetElapsedTime(_firstViewStart97f11).TotalSeconds < 1.5;

    internal void BeginInitialSceneryView97f11(Camera camera)
    {
        if (System.Environment.GetEnvironmentVariable("TRAINZLAB_ROSWORTH_FIRST_VIEW97F11") == "0") return;
        _firstViewOrigin97f11 = camera.Position;
        _firstViewStart97f11 = Stopwatch.GetTimestamp();
        _fleetViewStartFrame98 = null;
    }

    internal void BeginFleetSceneryView98(Camera camera)
    {
        BeginInitialSceneryView97f11(camera);
        if (_firstViewStart97f11 != 0) _fleetViewStartFrame98 = _sceneryFrame97f11;
    }

    private bool IsInitialSceneryView97f11(Camera camera)
    {
        if (!((camera.Position - _firstViewOrigin97f11).LengthSquared < 900f * 900f))
        {
            _fleetViewStartFrame98 = null;
            return false;
        }
        return InitialSceneryAllowance97f11;
    }

    private bool InitialSceneryAllowance97f11 => _firstViewStart97f11 != 0 &&
        (Stopwatch.GetElapsedTime(_firstViewStart97f11).TotalSeconds < 1.5 ||
            _fleetViewStartFrame98 is uint start && _sceneryFrame97f11 - start < FleetViewDrawLimit98);
    private readonly Dictionary<Texture, (Task<byte[]> Work, uint LastSeen)> _sceneryPixels97f11 = new();
    private readonly List<Texture> _retireSceneryPixels97f11 = new();

    private void UpdateSceneryPreparation97f11()
    {
        _sceneryFrame97f11++;
        foreach (var pair in _sceneryPixels97f11)
        {
            if (pair.Value.Work.IsCompleted &&
                (!pair.Key.UploadPending97f11 ||
                    _sceneryFrame97f11 - pair.Value.LastSeen > 3 &&
                    !(RetainApproachPixels97f11 && _approachTextures97f11.Contains(pair.Key))))
            {
                _ = pair.Value.Work.Exception;
                _retireSceneryPixels97f11.Add(pair.Key);
            }
        }
        foreach (var texture in _retireSceneryPixels97f11)
        {
            _sceneryPixels97f11.Remove(texture);
            _approachTextures97f11.Remove(texture);
        }
        _retireSceneryPixels97f11.Clear();
    }
    internal bool IsColdSceneryAdmission97f11 => InitialSceneryAllowance97f11 && PendingVisibleScenery97f11 != 0;

    internal int PendingVisibleScenery97f11 { get; private set; }
    internal int SceneryUploads97f11 { get; private set; }
    internal int FleetApproachUploads98 { get; private set; }

    internal void PrepareInitialScenery97f11(Scene scene, Camera camera, float aspect,
        Camera? approachingCamera = null, Camera? fleetCamera = null)
    {
        var frustum = Frustum.FromViewProj(camera.ViewMatrix * camera.ProjectionMatrix(aspect));
        PendingVisibleScenery97f11 = SceneryUploads97f11 = 0;
        _sceneryUploadTicks97f11 = 0;
        ResetSceneryTransferTrace98();
        UpdateSceneryPreparation97f11();
        BeginCells927(scene, camera, frustum);
        _batchLimit94 = _sceneryLimit94;
        MaterialSubmission89 submission = default;
        _initialScenery97f11 = System.Environment.GetEnvironmentVariable("TRAINZLAB_ROSWORTH_PRIME_SCENERY97F11") != "0";
        _preparingScenery97f11 = true;
        try
        {
            if (_initialScenery97f11 && fleetCamera is not null)
            {
                int previousUploads = SceneryUploads97f11;
                PrepareApproach(fleetCamera);
                FleetApproachUploads98 += SceneryUploads97f11 - previousUploads;
            }

            foreach (var batch in scene.SceneryBatches)
            {
                if (!batch.Mesh.DeferredScenery97f11 || Scene.IsEditorMarker94(batch)) continue;
                if (DrawStaticBatch927(batch, false, ref submission, admissionOnly: true)) continue;
                for (int i = 0; i < batch.Count; i++)
                {
                    if (batch.HiddenSlots89 is { } hidden && hidden[i]) continue;
                    var minimum = batch.WorldMin[i];
                    var maximum = batch.WorldMax[i];
                    if (BeyondDrawDistance927(minimum, maximum) || BeyondBatchLimit94(minimum, maximum) ||
                        !frustum.IntersectsAabb(minimum, maximum)) continue;
                    AdmitVisibleScenery97f11(batch);
                    break;
                }
            }
            if (_initialScenery97f11 && approachingCamera is not null)
                PrepareApproach(approachingCamera);

            void PrepareApproach(Camera approachCamera)
            {
                var approach = Frustum.FromViewProj(approachCamera.ViewMatrix * approachCamera.ProjectionMatrix(aspect));
                float drawLimit = DrawDistance927 > 0 ? DrawDistance927 : float.PositiveInfinity;
                float sceneryLimit = _sceneryLimit94 > 0 ? _sceneryLimit94 : float.PositiveInfinity;
                float radius = Math.Min(drawLimit, sceneryLimit);
                foreach (var batch in scene.SceneryBatches)
                {
                    if (SceneryUploads97f11 >= 16 || _sceneryUploadTicks97f11 >= Stopwatch.Frequency * .020d) break;
                    if (!batch.Mesh.DeferredScenery97f11 || Scene.IsEditorMarker94(batch)) continue;
                    var texture = batch.Material.Texture;
                    bool needsPixels = texture is { UploadPending97f11: true };
                    if (!needsPixels && !batch.Mesh.SceneryUploadPending97f11) continue;
                    for (int slot = 0; slot < batch.Count; slot++)
                    {
                        if (batch.HiddenSlots89 is { } hidden && hidden[slot]) continue;
                        var min = batch.WorldMin[slot];
                        var max = batch.WorldMax[slot];
                        var nearest = OpenTK.Mathematics.Vector3.Clamp(approachCamera.Position, min, max);
                        if ((nearest - approachCamera.Position).LengthSquared > radius * radius ||
                            !approach.IntersectsAabb(min, max)) continue;
                        bool smallPreparation = OperatingSystem.IsWindows() && texture is not null &&
                            (long)texture.Width * texture.Height <= 256 * 256 &&
                            !_sceneryPixels97f11.ContainsKey(texture);
                        if (!needsPixels || smallPreparation ||
                            _sceneryPixels97f11.TryGetValue(texture!, out var prepared) && prepared.Work.IsCompletedSuccessfully)
                        {
                            int pendingVisible = PendingVisibleScenery97f11;
                            AdmitVisibleScenery97f11(batch);
                            PendingVisibleScenery97f11 = pendingVisible;
                        }
                        else if (_sceneryPixels97f11.Count < 24 && _approachTextures97f11.Count < 12 &&
                            !_sceneryPixels97f11.ContainsKey(texture!) && QueueSceneryPixels97f11(texture!))
                        {
                            _approachTextures97f11.Add(texture!);
                        }
                        break;
                    }
                }
            }
        }
        finally
        {
            _initialScenery97f11 = false;
            _preparingScenery97f11 = false;
        }
    }

    internal int EarlyFleetSceneryUploads98 { get; private set; }

    private void PrepareReadyFleetScenery98(Scene scene, bool debugFlat)
    {
        // Share the regular culling and resource limits. At this point no
        // scenery material has been submitted and terrain has yet to draw.
        int savedVao = GL.GetInteger(GetPName.VertexArrayBinding);
        int savedArrayBuffer = GL.GetInteger(GetPName.ArrayBufferBinding);
        int savedUnpack = GL.GetInteger(GetPName.UnpackAlignment);
        int savedTexture = GL.GetInteger(GetPName.TextureBinding2D);
        float savedLimit = _batchLimit94;
        _batchLimit94 = _sceneryLimit94;
        try
        {
            MaterialSubmission89 submission = default;
            for (int pass = 0; pass < 2; pass++)
            {
                bool blended = pass == 1;
                foreach (SceneryBatch batch in scene.SceneryBatches)
                {
                    if (SceneryUploads97f11 >= 16 ||
                        _sceneryUploadTicks97f11 >= Stopwatch.Frequency * InitialDrawUploadSeconds98)
                        return;
                    if (batch.Material.Blend != blended || !batch.Mesh.DeferredScenery97f11 ||
                        Scene.IsEditorMarker94(batch)) continue;
#if TRAINZLAB_SURVEYOR_90S1
                    if (batch.SurveyorTracksideTransformed98) continue;
#endif
                    var texture = batch.Material.Texture;
                    bool texturePending = texture is { UploadPending97f11: true };
                    if (!batch.Mesh.SceneryUploadPending97f11 && !texturePending) continue;
                    if (texturePending && (!_sceneryPixels97f11.TryGetValue(texture!, out var pixels) ||
                        !pixels.Work.IsCompletedSuccessfully)) continue;
                    int priorUploads = SceneryUploads97f11;
                    DrawStaticBatch927(batch, debugFlat, ref submission, admissionOnly: true, earlyAdmission98: true);
                    EarlyFleetSceneryUploads98 += SceneryUploads97f11 - priorUploads;
                }
            }
        }
        finally
        {
            _batchLimit94 = savedLimit;
            GL.BindVertexArray(savedVao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, savedArrayBuffer);
            GL.PixelStore(PixelStoreParameter.UnpackAlignment, savedUnpack);
            GL.BindTexture(TextureTarget.Texture2D, savedTexture);
        }
    }

    private bool QueueSceneryPixels97f11(Texture texture)
    {
        bool canQueue = _sceneryPixels97f11.Count < 12;
        if (_initialScenery97f11 && !canQueue && _sceneryPixels97f11.Count < 32)
        {
            long bytes = (long)texture.Width * texture.Height * 4;
            foreach (var queued in _sceneryPixels97f11.Keys)
                bytes += (long)queued.Width * queued.Height * 4;
            canQueue = bytes <= 12L * 1024 * 1024;
        }
        if (canQueue) _sceneryPixels97f11.Add(texture, (texture.PreparePixels97f11(), _sceneryFrame97f11));
        return canQueue;
    }

    private bool AdmitVisibleScenery97f11(SceneryBatch batch)
    {
        if (!batch.Mesh.DeferredScenery97f11) return true;
        var texture = batch.Material.Texture;
        if (!batch.Mesh.SceneryUploadPending97f11 && texture is not { UploadPending97f11: true })
            return true;

        byte[]? pixels = null;
        double uploadSeconds = _initialScenery97f11
            ? (_preparingScenery97f11 ? .020d : InitialDrawUploadSeconds98) : .003d;
        long budget = (long)(Stopwatch.Frequency * uploadSeconds);
        if (_initialScenery97f11 && SceneryUploads97f11 < 16 && _sceneryUploadTicks97f11 < budget &&
            texture is { UploadPending97f11: true } && !_sceneryPixels97f11.ContainsKey(texture))
        {
            long decodeStart = Stopwatch.GetTimestamp();
            pixels = texture.ReadSmallPendingScenery97f11();
            long decodeTicks98 = Stopwatch.GetTimestamp() - decodeStart;
            _sceneryUploadTicks97f11 += decodeTicks98;
            _sceneryDecodeTicks98 += decodeTicks98;
        }
        bool decodedNow = pixels is not null;
        if (!decodedNow && texture is { UploadPending97f11: true })
        {
            if (!_sceneryPixels97f11.TryGetValue(texture, out var pending))
            {
                QueueSceneryPixels97f11(texture);
                PendingVisibleScenery97f11++;
                return false;
            }
            _sceneryPixels97f11[texture] = (pending.Work, _sceneryFrame97f11);
            if (!pending.Work.IsCompleted)
            {
                PendingVisibleScenery97f11++;
                return false;
            }
            pixels = pending.Work.GetAwaiter().GetResult();
        }

        // Keep the already resident world responsive during a camera jump. A
        // single resource can run over the soft budget; queue no more after it.
        if (SceneryUploads97f11 >= 16 || (!decodedNow && _sceneryUploadTicks97f11 >= budget))
        {
            PendingVisibleScenery97f11++;
            return false;
        }

        long start = Stopwatch.GetTimestamp();
        if (texture is { UploadPending97f11: true })
        {
            Texture.LastTexImageTicks98 = Texture.LastMipmapTicks98 = 0;
            texture.EnsureGpuUpload97f11(pixels);
            _sceneryTextureTicks98 += Stopwatch.GetTimestamp() - start;
            _sceneryTexImageTicks98 += Texture.LastTexImageTicks98;
            _sceneryMipmapTicks98 += Texture.LastMipmapTicks98;
            _sceneryTextureUploads98++;
            _sceneryPixels97f11.Remove(texture);
            _approachTextures97f11.Remove(texture);
        }
        long meshStart98 = Stopwatch.GetTimestamp();
        if (batch.Mesh.SceneryUploadPending97f11) _sceneryMeshUploads98++;
        batch.Mesh.EnsureSceneryUpload97f11();
        long end = Stopwatch.GetTimestamp();
        _sceneryMeshTicks98 += end - meshStart98;
        _sceneryUploadTicks97f11 += end - start;
        SceneryUploads97f11++;
        return true;
    }
}
