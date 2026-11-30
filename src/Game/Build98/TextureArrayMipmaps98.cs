using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;

namespace TrainzLab.Engine;

public sealed partial class Texture2DArray
{
#if TRAINZLAB_ANDROID
    private static bool? _manualMipmapsRequired98;

    private static bool RequiresManualMipmaps98()
    {
        if (_manualMipmapsRequired98 is bool known) return known;

        int probe = GL.GenTexture();
        try
        {
            GL.BindTexture(TextureTarget.Texture2DArray, probe);
            GL.TexImage3D(TextureTarget.Texture2DArray, 0, PixelInternalFormat.Rgba8,
                2, 2, 1, 0, PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
            var allocationError = GL.GetError();
            if (allocationError != ErrorCode.NoError)
                throw new InvalidOperationException($"Texture-array mipmap probe allocation failed: {allocationError}.");

            GL.GenerateMipmap(GenerateMipmapTarget.Texture2DArray);
            var error = GL.GetError();
            if (error is not (ErrorCode.NoError or ErrorCode.InvalidEnum or ErrorCode.InvalidOperation))
                throw new InvalidOperationException($"Texture-array mipmap probe failed: {error}.");

            bool manual = error != ErrorCode.NoError;
            if (manual) Console.WriteLine($"Texture arrays use uploaded mipmap levels: {error}.");
            _manualMipmapsRequired98 = manual;
            return manual;
        }
        finally
        {
            GL.DeleteTexture(probe);
        }
    }
#endif

    private void AllocateMipmaps98(int layers)
    {
        int width = Width, height = Height;
        for (int level = 1; width > 1 || height > 1; level++)
        {
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
            GL.TexImage3D(TextureTarget.Texture2DArray, level, PixelInternalFormat.Rgba8,
                width, height, layers, 0, PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
        }
    }

    private void UploadMipmaps98(int layer, byte[] pixels)
    {
        int width = Width, height = Height;
        for (int level = 1; width > 1 || height > 1; level++)
        {
            int nextWidth = Math.Max(1, width / 2);
            int nextHeight = Math.Max(1, height / 2);
            pixels = ReduceMipLevel98(pixels, width, height, nextWidth, nextHeight);
            var pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                GL.TexSubImage3D(TextureTarget.Texture2DArray, level, 0, 0, layer,
                    nextWidth, nextHeight, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pin.AddrOfPinnedObject());
            }
            finally
            {
                pin.Free();
            }
            width = nextWidth;
            height = nextHeight;
        }
    }

    private static byte[] ReduceMipLevel98(byte[] pixels, int width, int height, int nextWidth, int nextHeight)
    {
        var reduced = new byte[nextWidth * nextHeight * 4];
        for (int y = 0; y < nextHeight; y++)
        {
            int top = y * height / nextHeight;
            int bottom = (y + 1) * height / nextHeight;
            for (int x = 0; x < nextWidth; x++)
            {
                int left = x * width / nextWidth;
                int right = (x + 1) * width / nextWidth;
                int samples = (bottom - top) * (right - left);
                for (int channel = 0; channel < 4; channel++)
                {
                    int sum = 0;
                    for (int row = top; row < bottom; row++)
                    for (int column = left; column < right; column++)
                        sum += pixels[(row * width + column) * 4 + channel];
                    reduced[(y * nextWidth + x) * 4 + channel] = (byte)((sum + samples / 2) / samples);
                }
            }
        }
        return reduced;
    }
}
