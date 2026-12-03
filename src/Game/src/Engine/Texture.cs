using OpenTK.Graphics.OpenGL4;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Anisotropic-filtering helper: queries the driver maximum once
/// (EXT_texture_filter_anisotropic) and clamps it to 16x.</summary>
internal static class Aniso
{
#if !TRAINZLAB_ANDROID
    private static float _max = -1f;
#endif

    public static float Max
    {
        get
        {
#if TRAINZLAB_ANDROID
            return TrainzLab.Engine.Android.GlesGateway.AnisotropyMaximum;
#else
            if (_max < 0f)
            {
                float v;
                try
                {
                    v = GL.GetFloat((GetPName)OpenTK.Graphics.OpenGL
                        .ExtTextureFilterAnisotropic.MaxTextureMaxAnisotropyExt);
                }
                catch
                {
                    v = 0f;
                }
                _max = Math.Clamp(v, 1f, 16f);
            }
            return _max;
#endif
        }
    }

    public static void Apply(TextureTarget target)
    {
        float m = Max;
        if (m > 1f)
            GL.TexParameter(target, (TextureParameterName)OpenTK.Graphics.OpenGL
                .ExtTextureFilterAnisotropic.TextureMaxAnisotropyExt, m);
    }
}

/// <summary>RGBA8 GL texture with mipmaps, linear filtering and anisotropy.</summary>
public sealed class Texture : IDisposable
{
    private int _handle;
    private TextureImage? _pendingImage;
    private bool _uploadQueued, _disposed;
    internal static readonly bool TraceSceneryTransfers98 =
        Environment.GetEnvironmentVariable("TRAINZLAB_SCENERY_GL_TRACE98") == "1";
    [ThreadStatic] internal static long LastTexImageTicks98;
    [ThreadStatic] internal static long LastMipmapTicks98;

    public string Path { get; }
    public bool HasAlpha { get; }
    public int Width { get; }
    public int Height { get; }
    /// <summary>GL-thread read-only admission check, including deletion.</summary>
    public bool IsGpuResident => _handle!=0&&GL.IsTexture(_handle);
    internal bool UploadPending97f11 => _handle == 0;

    public Texture(TextureImage image) : this(image,false) { }

    public Texture(TextureImage image, bool deferGpuUpload)
    {
        Path = image.Path;
        HasAlpha = image.HasAlpha;
        Width = image.Width;
        Height = image.Height;
        _pendingImage = image;
        if (!deferGpuUpload) EnsureGpuUpload();
    }

    /// <summary>Request the real source pixels on their owning load queue/context.
    /// CPU catalogue presence never masquerades as completed GPU residency.</summary>
    public void EnsureGpuUpload() => EnsureGpuUpload97f11(null);

    internal byte[]? ReadSmallPendingScenery97f11()
    {
        var image = _pendingImage;
        return image is not null && (long)image.Width * image.Height <= 256 * 256
            ? image.ReadUnretainedPixels97f11() : null;
    }

    internal Task<byte[]> PreparePixels97f11()
    {
        var image = _pendingImage ?? throw new InvalidOperationException("Texture needs an admitted pixel source.");
        return Task.Run(image.ReadUnretainedPixels97f11);
    }

    internal void EnsureGpuUpload97f11(byte[]? preparedPixels)
    {
        ObjectDisposedException.ThrowIf(_disposed,this);
        if (_uploadQueued) return;
        _uploadQueued = true;
        GpuUploadQueue.Run(() =>
        {
        if (_disposed) return;
        TextureImage image = _pendingImage!;
        _handle = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, _handle);
        GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        var upload97f10 = LowEnd97f10.Downsample(image.Width, image.Height, preparedPixels ?? image.Rgba); // build97-fix10: half size in low-end mode
        long imageStart98 = TraceSceneryTransfers98 ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8,
            upload97f10.Width, upload97f10.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte,
            upload97f10.Rgba);
        long mipStart98 = TraceSceneryTransfers98 ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        if (TraceSceneryTransfers98)
        {
            LastTexImageTicks98 = mipStart98 - imageStart98;
            LastMipmapTicks98 = System.Diagnostics.Stopwatch.GetTimestamp() - mipStart98;
        }
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
            (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter,
            (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS,
            (int)(image.ClassicSceneryTile98 is null or "s" ? TextureWrapMode.Repeat : TextureWrapMode.ClampToEdge));
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT,
            (int)(image.ClassicSceneryTile98 is null or "t" ? TextureWrapMode.Repeat : TextureWrapMode.ClampToEdge));
        Aniso.Apply(TextureTarget.Texture2D);
        image.ReleaseReconstructiblePixels922();
        _pendingImage = null;
        },checked((long)Width*Height*4));
    }

    public void Bind(TextureUnit unit)
    {
        GL.ActiveTexture(unit);
        EnsureGpuUpload();
        if (_handle==0) throw new InvalidOperationException("Texture upload queue has not been published.");
        GL.BindTexture(TextureTarget.Texture2D, _handle);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pendingImage = null;
        if (_handle!=0) GL.DeleteTexture(_handle);
        _handle = 0;
    }
}

/// <summary>
/// RGBA8 texture array. Used for the 30-slot ground palette (repeat wrap, linear
/// mipmaps) and the per-section splat maps (index layers nearest/clamped, weight
/// layers linear/clamped). Layers are uploaded one at a time.
/// </summary>
public sealed partial class Texture2DArray : IDisposable
{
    private int _handle;
    private readonly bool _mipmaps;
    private bool _uploadMipmaps98;
    internal GroundPaintLayers98? PaintLayers98 { get; set; }
    internal IReadOnlyList<Texture2DArray>? AdditionalGroundPalettes98 { get; set; }
    internal Texture2DArray? ExtraGroundPalette98 => AdditionalGroundPalettes98?[0];
    internal Texture2DArray? GroundPaletteRemap98 { get; set; }

    public int Width { get; }
    public int Height { get; }
    public int Layers { get; }

    public Texture2DArray(int width, int height, int layers,
        TextureMinFilter minFilter, TextureMagFilter magFilter, bool mipmaps, bool repeat)
    {
        Width = width;
        Height = height;
        Layers = layers;
        _mipmaps = mipmaps;

        GpuUploadQueue.Run(() =>
        {
        int maxLayers = GL.GetInteger(GetPName.MaxArrayTextureLayers);
        if (layers <= 0 || layers > maxLayers)
            throw new InvalidDataException($"Texture array needs {layers} layers; GPU supports {maxLayers}");
#if TRAINZLAB_ANDROID
        _uploadMipmaps98 = mipmaps && RequiresManualMipmaps98();
#endif
        _handle = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2DArray, _handle);
        GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        GL.TexImage3D(TextureTarget.Texture2DArray, 0, PixelInternalFormat.Rgba8,
            width, height, layers, 0, PixelFormat.Rgba, PixelType.UnsignedByte,
            IntPtr.Zero);
        if (_uploadMipmaps98)
            AllocateMipmaps98(layers);
        GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter,
            (int)minFilter);
        GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter,
            (int)magFilter);
        TextureWrapMode wrap = repeat ? TextureWrapMode.Repeat : TextureWrapMode.ClampToEdge;
        GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS,
            (int)wrap);
        GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT,
            (int)wrap);
        if (mipmaps)
            Aniso.Apply(TextureTarget.Texture2DArray);
        });
        
    }

    public void UploadLayer(int layer, byte[] rgba)
        => UploadLayer97f11(layer, rgba, transferPixels: false, generateMipmaps: true);

    internal void UploadLayer97f11(int layer, byte[] rgba, bool transferPixels, bool generateMipmaps)
    {
        if (rgba.Length != Width * Height * 4)
            throw new ArgumentException(
                $"layer {layer}: {rgba.Length} bytes for {Width}x{Height}");
        // Callers reuse their staging buffer between layers.
        byte[] uploadBytes = transferPixels ? rgba : (byte[])rgba.Clone();
        GpuUploadQueue.Run(() =>
        {
        GL.BindTexture(TextureTarget.Texture2DArray, _handle);
        GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        System.Runtime.InteropServices.GCHandle pinned =
            System.Runtime.InteropServices.GCHandle.Alloc(uploadBytes,
                System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            GL.TexSubImage3D(TextureTarget.Texture2DArray, 0, 0, 0, layer,
                Width, Height, 1, PixelFormat.Rgba, PixelType.UnsignedByte,
                pinned.AddrOfPinnedObject());
        }
        finally
        {
            pinned.Free();
        }
        if (_uploadMipmaps98)
            UploadMipmaps98(layer, uploadBytes);
        else if (_mipmaps && generateMipmaps)
            GL.GenerateMipmap(GenerateMipmapTarget.Texture2DArray);
        }, uploadBytes.Length);
    }

    public void Bind(TextureUnit unit)
    {
        GL.ActiveTexture(unit);
        GL.BindTexture(TextureTarget.Texture2DArray, _handle);
    }

    public void Dispose()
    {
        var paint = PaintLayers98;
        PaintLayers98 = null;
        paint?.Dispose();
        var banks = AdditionalGroundPalettes98;
        AdditionalGroundPalettes98 = null;
        if (banks is not null)
            foreach (var bank in banks)
                bank.Dispose();
        GroundPaletteRemap98?.Dispose();
        GroundPaletteRemap98 = null;
        if (_handle == 0) return;
        GL.DeleteTexture(_handle);
        _handle = 0;
    }
}
