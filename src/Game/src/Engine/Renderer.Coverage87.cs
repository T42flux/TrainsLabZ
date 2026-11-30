using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private RenderCoverage87? _boundCoverage87;
    private bool[] _coverageSelection87 = Array.Empty<bool>();
    private Vector4[] _coveragePixels87 = Array.Empty<Vector4>();
    private int _coverageTexture87, _coverageWidth87, _coverageHeight87;

    private void BindCoverage87(Scene scene, Camera camera)
    {
        float distance = Visibility136.ChunkDistanceMetres;
        _shader.SetInt("uCoverageEnabled87", distance > 0 ? 1 : 0);
        _shader.SetInt("uCoverageBoards87", 3);
        if (distance == 0) return;

        var coverage = scene.Coverage87;
        bool changed = !ReferenceEquals(_boundCoverage87, coverage);
        if (_coverageSelection87.Length != coverage.Count)
        {
            _coverageSelection87 = new bool[coverage.Count];
            changed = true;
        }
        int count = 0;
        for (int i = 0; i < coverage.Count; i++)
        {
            bool admit = coverage.Admit(i, camera.Position, distance);
            changed |= _coverageSelection87[i] != admit;
            _coverageSelection87[i] = admit;
            if (admit) count++;
        }

        // Exact RGBA32F domains avoid both the old64-bit mask alias and fragment
        // uniform limits. Nearest texelFetch is available on the GLES3 CPU path
        // too; no compute/SSBO capability or reduced board population is needed.
        if (_coverageTexture87 == 0)
        {
            int maximum = GL.GetInteger(GetPName.MaxTextureSize);
            if (maximum < 1) throw new InvalidOperationException("No coverage texture capacity.");
            int capacity = Math.Max(coverage.Count, 1);
            _coverageWidth87 = Math.Min(capacity, maximum);
            _coverageHeight87 = 1 + (capacity - 1) / _coverageWidth87;
            if (_coverageHeight87 > maximum)
                throw new InvalidDataException("Authored board domains exceed actual GPU texture capacity.");
            _coveragePixels87 = new Vector4[checked(_coverageWidth87 * _coverageHeight87)];
            _coverageTexture87 = GL.GenTexture();
            changed = true;
        }
        else if (coverage.Count > _coveragePixels87.Length)
        {
            // A renderer can be reused for another scene with more boards.
            DisposeCoverage87();
            BindCoverage87(scene, camera);
            return;
        }

        // The binding is context state, never implied by cached immutable data.
        GL.ActiveTexture(TextureUnit.Texture3);
        try
        {
            GL.BindTexture(TextureTarget.Texture2D, _coverageTexture87);
            if (changed)
            {
                int ordinal = 0;
                for (int i = 0; i < coverage.Count; i++)
                    if (_coverageSelection87[i]) _coveragePixels87[ordinal++] = coverage[i];
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba32f,
                    _coverageWidth87, _coverageHeight87, 0, PixelFormat.Rgba,
                    PixelType.Float, _coveragePixels87);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
            }
        }
        finally { GL.ActiveTexture(TextureUnit.Texture0); }
        _shader.SetInt("uCoverageCount87", count);
        _boundCoverage87 = coverage;
    }

    private void DisposeCoverage87()
    {
        if (_coverageTexture87 != 0) GL.DeleteTexture(_coverageTexture87);
        _coverageTexture87 = 0;
        _boundCoverage87 = null;
        _coverageSelection87 = Array.Empty<bool>();
        _coveragePixels87 = Array.Empty<Vector4>();
    }
}
