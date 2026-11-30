using OpenTK.Graphics.OpenGL4;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    // At most one supplemental upload on a frame with idle foreground
    // uploads. Limit the actual geometry/texture transfer as well as count.
    private const long SunShadowTransferLimit98 = 1024 * 1024;
    private readonly record struct SunShadowAdmission98(float Distance, long Bytes,
        InstancedMesh? Scenery = null, Texture? Alpha = null, Mesh? Structure = null,
        TerrainBoards97f1? Boards = null, TerrainBoards97f1.Board? Board = null);
    private SunShadowAdmission98? _sunShadowAdmission98;
    private Texture? _sunShadowAlphaRequest98;
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Texture,object> _sunShadowFailedAlphas98 = new();
    private bool _sunShadowVisibleTerrainPending98;
    private bool _sunShadowVisibleStructureUploaded98;
    internal int SunShadowTerrainRowUploads98 { get; private set; }
    internal int SunShadowResidualUploads98 { get; private set; }
    internal int SunShadowResidualPixelRequests98 { get; private set; }
    internal long SunShadowResidualBytes98 { get; private set; }

    private bool CanOfferSunShadowAdmission98 => !_initialScenery97f11 && !_preparingScenery97f11 &&
        !ProgressiveCameraSwitch97f11;

    private void ResetSunShadowAdmission98()
    {
        _sunShadowAdmission98 = null;
        if (_sunShadowAlphaRequest98 is { } prior && !_sceneryPixels97f11.ContainsKey(prior))
            _sunShadowAlphaRequest98 = null;
        _sunShadowVisibleTerrainPending98 = _sunShadowVisibleStructureUploaded98 = false;
        SunShadowTerrainRowUploads98 = SunShadowResidualUploads98 = SunShadowResidualPixelRequests98 = 0;
        SunShadowResidualBytes98 = 0;
    }

    private void OfferSunShadowAdmission98(SunShadowAdmission98 candidate)
    {
        if (!CanOfferSunShadowAdmission98 || candidate.Bytes <= 0 || candidate.Bytes > SunShadowTransferLimit98)
            return;
        if (_sunShadowAdmission98 is not { } held || candidate.Distance < held.Distance)
            _sunShadowAdmission98 = candidate;
    }

    private void OfferSunShadowScenery98(SceneryBatch batch, float distance)
    {
        var mesh = batch.Mesh;
        if (!mesh.SunShadowLayout98) return;
        if (SunShadowAlphaTexture98(batch.Material) is { UploadPending97f11: true } alpha)
        {
            OfferSunShadowAlpha98(alpha,distance);
            return;
        }
        if (mesh.SceneryUploadPending97f11)
            OfferSunShadowAdmission98(new(distance,(long)mesh.VertexCount*8*sizeof(float) +
                (long)mesh.IndexCount*sizeof(uint) + (long)mesh.Capacity*16*sizeof(float),Scenery:mesh));
    }

    private void OfferSunShadowStructure98(Mesh mesh, SceneMaterial material)
    {
        float distance = NearestDistance927(mesh.WorldMin922,mesh.WorldMax922);
        if (SunShadowAlphaTexture98(material) is { UploadPending97f11: true } alpha)
        {
            OfferSunShadowAlpha98(alpha,distance);
            return;
        }
        if (mesh.SunShadowPreparationReady98)
            OfferSunShadowAdmission98(new(distance,
                (long)mesh.VertexCount*8*sizeof(float)+(long)mesh.IndexCount*sizeof(uint),Structure:mesh));
    }

    private void OfferSunShadowAlpha98(Texture alpha, float distance)
    {
        if (_sunShadowFailedAlphas98.TryGetValue(alpha,out _)) return;
        long bytes = 0;
        int width = alpha.Width, height = alpha.Height;
        while (true)
        {
            bytes += (long)width * height * 4;
            if (width == 1 && height == 1) break;
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }
        OfferSunShadowAdmission98(new(distance,bytes,Alpha:alpha));
    }

    private void OfferSunShadowTerrain98(TerrainBoards97f1 boards, TerrainBoards97f1.Board board)
    {
        long bytes = board.ReadySunShadowBytes98;
        if (bytes > 0)
            OfferSunShadowAdmission98(new(NearestDistance927(board.Min,board.Max),bytes,Boards:boards,Board:board));
    }

    private void AdmitResidualSunShadowCaster98(Scene scene)
    {
        var proposed = _sunShadowAdmission98;
        _sunShadowAdmission98 = null;
        if (proposed is not { } work || !CanOfferSunShadowAdmission98 || _sunShadowVisibleTerrainPending98 ||
            PendingVisibleScenery97f11 != 0 || SceneryUploads97f11 != 0 || StructuresWaiting929 != 0 ||
            _sunShadowVisibleStructureUploaded98 || StructureSyncUploads927 != 0 || SunShadowTerrainRowUploads98 != 0)
            return;

        byte[]? alphaPixels = null;
        if (work.Alpha is { } alpha)
        {
            if (!alpha.UploadPending97f11) return;
            if (!_sceneryPixels97f11.TryGetValue(alpha,out var pending))
            {
                // The foreground consumes the same task if this caster
                // becomes visible. Leave slots available for ordinary requests.
                if (_sunShadowAlphaRequest98 is null && _sceneryPixels97f11.Count < 11 && QueueSceneryPixels97f11(alpha))
                {
                    _sunShadowAlphaRequest98 = alpha;
                    SunShadowResidualPixelRequests98++;
                }
                return;
            }
            if (!pending.Work.IsCompleted)
            {
                _sceneryPixels97f11[alpha] = (pending.Work,_sceneryFrame97f11);
                return;
            }
            if (!pending.Work.IsCompletedSuccessfully)
            {
                _ = pending.Work.Exception;
                _sceneryPixels97f11.Remove(alpha);
                _approachTextures97f11.Remove(alpha);
                _sunShadowFailedAlphas98.GetValue(alpha, static _ => new object());
                return;
            }
            alphaPixels = pending.Work.GetAwaiter().GetResult();
        }
        else if (work.Scenery is { SceneryUploadPending97f11: false } ||
                 work.Structure is { SunShadowPreparationReady98: false } ||
                 work.Board is { } board && (board.Resident || board.ReadySunShadowBytes98 <= 0 ||
                     !ReferenceEquals(scene.Boards97f1,work.Boards)))
            return;

        int vao = GL.GetInteger(GetPName.VertexArrayBinding);
        int arrayBuffer = GL.GetInteger(GetPName.ArrayBufferBinding);
        int unpack = GL.GetInteger(GetPName.UnpackAlignment);
        int texture = GL.GetInteger(GetPName.TextureBinding2D);
        try
        {
            if (work.Alpha is { } prepared)
            {
                prepared.EnsureGpuUpload97f11(alphaPixels);
                _sceneryPixels97f11.Remove(prepared);
                _approachTextures97f11.Remove(prepared);
            }
            else if (work.Scenery is { } scenery) scenery.EnsureSceneryUpload97f11();
            else if (work.Structure is { } structure)
            {
                if (!structure.CompletePrepared927()) return;
            }
            else work.Boards!.Upload(work.Board!);
            SunShadowResidualUploads98++;
            SunShadowResidualBytes98 = work.Bytes;
        }
        finally
        {
            GL.BindVertexArray(vao);
            GL.BindBuffer(BufferTarget.ArrayBuffer,arrayBuffer);
            GL.PixelStore(PixelStoreParameter.UnpackAlignment,unpack);
            GL.BindTexture(TextureTarget.Texture2D,texture);
        }
    }
}
