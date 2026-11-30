using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Engine;

/// <summary>record70 w1-shell prototype: batched screen-space 2D renderer for the
/// application shell (panels, text, original menu art). Text uses the existing
/// embedded debug font atlas; images are pre-converted PNGs of original TGA
/// menu/button resources (see catalog-fragment.json). GL resources are created
/// and used on the window owning thread only.</summary>
public sealed partial class UiBatch : IDisposable
{
    private readonly Shader _shader;
    private readonly int _vao, _vbo;
    private readonly List<float> _vertices = new();
    private float[] _uploadVertices83=Array.Empty<float>();
    private readonly Dictionary<string, UiImage> _images = new();
    private readonly List<UiImage> _owned = new();
    public int FontTexture { get; }
    private readonly float[] _advances = Enumerable.Repeat(10f,128).ToArray();
    private readonly Vector2 _solidUv;
    private readonly Vector2 _fontHalfTexel;
    private readonly UiImage? _androidFont;
    private readonly bool _androidNativeGlyphs;
    private readonly float[] _androidAdvances=Enumerable.Repeat(7f,128).ToArray();
    /// <summary>Logical-to-window pixel multiplier (100% = 1.0, 150% = 1.5).</summary>
    public float Scale { get; set; } = 1f;
    /// <summary>Actual render-target pixels. Layout/projection and pointer input
    /// retain their desktop coordinate domain; rasterization occurs on this grid.
    /// The whole completed frame is then enlarged once by its surface owner.</summary>
    public Vector2i? RasterSize { get; set; }

    private float _layerOpacity93=1f;
    private OpacityScope93? _opacityScope93;

    /// <summary>CPU-side vertex alpha scope. Nesting multiplies opacity; disposal
    /// restores the exact prior value. Use on the same owning thread as drawing.
    /// No flush, GL state/uniform call, RGB premultiplication or raster change.</summary>
    public IDisposable PushOpacity93(float opacity)
    {
        if(!float.IsFinite(opacity)||opacity<0||opacity>1)
            throw new ArgumentOutOfRangeException(nameof(opacity),"Opacity must be finite and in [0,1].");
        return new OpacityScope93(this,opacity);
    }
    private sealed class OpacityScope93 : IDisposable
    {
        private UiBatch? _owner;
        private readonly OpacityScope93? _parent;
        private readonly float _previous;
        internal OpacityScope93(UiBatch owner,float opacity)
        {
            _owner=owner;_parent=owner._opacityScope93;_previous=owner._layerOpacity93;
            owner._layerOpacity93=opacity==1?_previous:_previous==1?opacity:_previous*opacity;
            owner._opacityScope93=this;
        }
        public void Dispose()
        {
            var owner=_owner;if(owner is null)return;
            if(!ReferenceEquals(owner._opacityScope93,this))
                throw new InvalidOperationException("Dispose UI opacity scopes in nested LIFO order.");
            owner._layerOpacity93=_previous;owner._opacityScope93=_parent;_owner=null;
        }
    }
    // Default1 deliberately bypasses arithmetic, preserving original alpha bits
    // (including signed zero/non-finite caller data) and every RGB component.
    private float LayerAlpha93(float alpha)=>_layerOpacity93==1?alpha:alpha*_layerOpacity93;
    private void EmitColor93(Vector4 color)
    {
        _vertices.Add(color.X);_vertices.Add(color.Y);_vertices.Add(color.Z);_vertices.Add(LayerAlpha93(color.W));
    }
    private void EmitColor93(Span<float> point,Vector4 color)
    {
        point[4]=color.X;point[5]=color.Y;point[6]=color.Z;point[7]=LayerAlpha93(color.W);
    }

    public UiBatch() : this(null) { }

    internal UiBatch(string? assetsDirectory)
    {
        _shader = new Shader("""
            #version 430 core
            layout(location=0) in vec2 aPos;
            layout(location=1) in vec2 aUv;
            layout(location=2) in vec4 aColor;
            uniform vec3 uViewport;
            out vec2 uv; out vec4 color;
            void main(){ gl_Position=vec4(aPos.x/uViewport.x*2-1,1-aPos.y/uViewport.y*2,0,1);uv=aUv;color=aColor; }
            """, """
            #version 430 core
            in vec2 uv; in vec4 color;
            uniform sampler2D uTex;
            uniform vec3 uSharpTexel95;
            out vec4 outputColor;
            void main(){
                vec2 t=uv;
                // build95: sharp-bilinear sampling of the UI font atlas: whole texels when magnified, a one-pixel
                // antialiased step at each texel edge (was plain bilinear = blurred glyphs at 1.2x-1.8x).
                if(uSharpTexel95.x>0.0){
                    vec2 px=uv*uSharpTexel95.xy;vec2 seam=floor(px+0.5);vec2 dpx=max(fwidth(px),vec2(0.0001));
                    px=seam+clamp((px-seam)/dpx,-0.5,0.5);t=px/uSharpTexel95.xy;
                }
                outputColor=texture(uTex,t)*color;
            }
            """);
        string fontFile = Path.Combine(AppContext.BaseDirectory,"ui","hud_font.png");
        // build97-fix9: the 4x copy of the atlas (same layout/metrics, gen_fonts97f9.py) keeps text sharp at phone UI scales.
        Stream? hd97f9 = typeof(UiBatch).Assembly.GetManifestResourceStream("TrainzLab.HudFont97f9.png");
        _hdFont97f9 = hd97f9 is not null;
        using var stream = hd97f9 ?? (File.Exists(fontFile) ? File.OpenRead(fontFile) : typeof(UiBatch).Assembly.GetManifestResourceStream(
            "TrainzLab.DebugFont.png")
            ?? throw new InvalidDataException("Debug font resource missing"));
        var font = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        _fontHalfTexel=new Vector2(.5f/font.Width,.5f/font.Height);
        // Reserve the unused final glyph corner; solid panels must sample one
        // white texel, not stretch the atlas edge across the panel.
        for(int py=font.Height-2;py<font.Height;py++)for(int px=font.Width-2;px<font.Width;px++)
            for(int channel=0;channel<4;channel++)font.Data[(py*font.Width+px)*4+channel]=255;
        _solidUv=new Vector2((font.Width-1f)/font.Width,(font.Height-1f)/font.Height);
        string metrics=Path.Combine(AppContext.BaseDirectory,"ui","hud_font.json");
        if(File.Exists(metrics)) _advances=System.Text.Json.JsonSerializer.Deserialize<float[]>(File.ReadAllText(metrics))!;
        FontTexture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, FontTexture);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8,
            font.Width, font.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte,
            font.Data);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
            (int)(_hdFont97f9 ? TextureMinFilter.LinearMipmapLinear : TextureMinFilter.Linear));
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter,
            (int)TextureMagFilter.Linear);
        if (_hdFont97f9) MipFont97f9(); // build97-fix9
        _vao = GL.GenVertexArray();
        _vbo = GL.GenBuffer();
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        for (int i = 0; i < 3; i++)
        {
            GL.EnableVertexAttribArray(i);
            GL.VertexAttribPointer(i, i == 2 ? 4 : 2,
                VertexAttribPointerType.Float, false, 32, i == 2 ? 16 : i * 8);
        }
        GL.BindVertexArray(0);
        var fontFiles = NativeGlyphFiles98.Find(assetsDirectory, AppContext.BaseDirectory);
#if !TRAINZLAB_ANDROID
        _desktopNativeGlyphFile98 = fontFiles.DetailAtlas;
#endif
        _androidNativeGlyphs = fontFiles.Native;
        if (fontFiles.Atlas is { } androidFont && fontFiles.Metrics is { } androidMetrics)
        {
            _androidFont=(_androidNativeGlyphs?null:LoadEmbedded97f9("TrainzLab.HudAndroidFont97f9.png"))??Load(androidFont); // build97-fix9
            _androidAdvances=System.Text.Json.JsonSerializer.Deserialize<float[]>(File.ReadAllText(androidMetrics))!;
        }
    }

    public UiImage Load(string path)
    {
        string key = Path.GetFullPath(path);
        if (_images.TryGetValue(key, out UiImage? cached))
            return cached;
        using FileStream fs = File.OpenRead(key);
        var img = ImageResult.FromStream(fs, ColorComponents.RedGreenBlueAlpha);
        int tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8,
            img.Width, img.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte,
            img.Data);
        var nativeMenuMips=NativeMenuMipChain83.Read(key,img.Width,img.Height,img.Data);
        if(nativeMenuMips is not null)
            foreach(var mip in nativeMenuMips)
                GL.TexImage2D(TextureTarget.Texture2D,mip.Level,PixelInternalFormat.Rgba8,
                    mip.Width,mip.Height,0,PixelFormat.Rgba,PixelType.UnsignedByte,mip.Rgba);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
            (int)(nativeMenuMips is null?TextureMinFilter.Linear:TextureMinFilter.LinearMipmapLinear));
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter,
            (int)TextureMagFilter.Linear);
        // Surveyor's sprites are non-tiling art. Clamp before linear sampling so
        // fractional quads cannot pick up colour or alpha from the opposite edge.
        string fileName = Path.GetFileName(key);
        if (fileName.StartsWith("hud_sv93_", StringComparison.OrdinalIgnoreCase) ||
            fileName.Equals("hud_background-well.png", StringComparison.OrdinalIgnoreCase) ||
            fileName.Equals("hud_standard-dialog.png", StringComparison.OrdinalIgnoreCase) ||
            fileName.Equals("hud_standard-buttons.png", StringComparison.OrdinalIgnoreCase) ||
            ClampBrowserArt97f13(fileName))
        {
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS,
                (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT,
                (int)TextureWrapMode.ClampToEdge);
        }
        var ui = new UiImage(tex, img.Width, img.Height, key);
        _images[key] = ui;
        _owned.Add(ui);
        return ui;
    }

    internal UiImage LoadImportedPreview98(string path)
    {
        UserSessionRegistry93.NoLinks(path);
        using var stream = File.OpenRead(path);
        if (stream.Length is <= 0 or > 8 * 1024 * 1024 ||
            ImageInfo.FromStream(stream) is not { } info ||
            info.Width is < 1 or > 2048 || info.Height is < 1 or > 2048)
            throw new InvalidDataException("Imported thumbnail is outside the preview limits.");
        stream.Position = 0;
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        int texture = GL.GenTexture();
        try
        {
            GL.BindTexture(TextureTarget.Texture2D, texture);
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8,
                image.Width, image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, image.Data);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
            return new UiImage(texture, image.Width, image.Height, path);
        }
        catch
        {
            GL.DeleteTexture(texture);
            throw;
        }
    }

    private int _boundTexture = -1;
    private int _viewportW, _viewportH;
    private int _rasterW, _rasterH;
    internal Vector2i LastProjectionSize => new(_viewportW,_viewportH);
    internal Vector2i LastRasterSize => new(_rasterW,_rasterH);
    private bool _depthWasEnabled, _cullWasEnabled, _blendWasEnabled;
    private readonly Stack<(int X, int Y, int W, int H)> _clips = new();

    public void Begin(int width, int height)
    {
        _depthWasEnabled=GL.IsEnabled(EnableCap.DepthTest);
        _cullWasEnabled=GL.IsEnabled(EnableCap.CullFace);
        _blendWasEnabled=GL.IsEnabled(EnableCap.Blend);
        _viewportW = width;
        _viewportH = height;
        _rasterW = RasterSize?.X ?? width;
        _rasterH = RasterSize?.Y ?? height;
        _vertices.Clear();
        _boundTexture = FontTexture;
    }

    public void Rect(float x, float y, float w, float h, Vector4 color)
        => Quad(x, y, w, h, _solidUv.X, _solidUv.Y, _solidUv.X, _solidUv.Y, color);

    /// <summary>Single original-style quad with colours interpolated between
    /// its left and right vertices, including alpha.</summary>
    public void RectGradientHorizontal(float x,float y,float w,float h,Vector4 left,Vector4 right)
        =>RectGradient(x,y,w,h,left,right,right,left);

    /// <summary>Original UI painters can supply a distinct RGBA packet at
    /// every quad corner, rather than one constant-alpha rectangle.</summary>
    public void RectGradient(float x,float y,float w,float h,
        Vector4 topLeft,Vector4 topRight,Vector4 bottomRight,Vector4 bottomLeft)
    {
        if(_boundTexture!=FontTexture)Flush();
        _boundTexture=FontTexture;
        Point(x,y,topLeft);Point(x+w,y,topRight);Point(x+w,y+h,bottomRight);
        Point(x,y,topLeft);Point(x+w,y+h,bottomRight);Point(x,y+h,bottomLeft);
        void Point(float px,float py,Vector4 colour)
        {
            _vertices.Add(px*Scale);_vertices.Add(py*Scale);
            _vertices.Add(_solidUv.X);_vertices.Add(_solidUv.Y);
            EmitColor93(colour);
        }
    }

    public void Triangle(Vector2 a,Vector2 b,Vector2 c,Vector4 color)
        => Triangle(a,b,c,color,color,color);

    public void Triangle(Vector2 a,Vector2 b,Vector2 c,Vector4 tintA,Vector4 tintB,Vector4 tintC)
    {
        if(_boundTexture!=FontTexture)Flush();
        _boundTexture=FontTexture;
        Point(a,tintA);Point(b,tintB);Point(c,tintC);
        void Point(Vector2 point,Vector4 color)
        {
            _vertices.Add(point.X*Scale);_vertices.Add(point.Y*Scale);
            _vertices.Add(_solidUv.X);_vertices.Add(_solidUv.Y);
            EmitColor93(color);
        }
    }

    /// <summary>Clip subsequent drawing to a logical-pixel rectangle. Nested
    /// clips intersect; the GL scissor origin is bottom-left, logical is top-left.</summary>
    public void BeginClip(float x, float y, float w, float h)
    {
        var rect = RasterClip(x,y,w,h,Scale,_viewportW,_viewportH,_rasterW,_rasterH);
        if (_clips.Count > 0)
        {
            var p = _clips.Peek();
            int lx = Math.Max(rect.Item1, p.X);
            int ly = Math.Max(rect.Item2, p.Y);
            int rx = Math.Min(rect.Item1 + rect.Item3, p.X + p.W);
            int by = Math.Min(rect.Item2 + rect.Item4, p.Y + p.H);
            rect = (lx, ly, Math.Max(0, rx - lx), Math.Max(0, by - ly));
        }
        _clips.Push(rect);
        Flush();
        ApplyClip(rect);
        GL.Enable(EnableCap.ScissorTest);
    }

    public void EndClip()
    {
        if (_clips.Count == 0)
            return;
        _clips.Pop();
        Flush();
        if (_clips.Count > 0)
            ApplyClip(_clips.Peek());
        else
            GL.Disable(EnableCap.ScissorTest);
    }

    private void ApplyClip((int X, int Y, int W, int H) rect)
        => GL.Scissor(rect.X, _rasterH - (rect.Y + rect.H), rect.W, rect.H);

    // Convert before integer rounding/intersection. These floor/ceil bounds are
    // the existing PC clip adapter; captured original full-surface scissor is
    // exact, but arbitrary original leaf-clip rounding is not asserted here.
    internal static (int X,int Y,int W,int H) RasterClip(float x,float y,float w,float h,
        float scale,int logicalW,int logicalH,int rasterW,int rasterH)
    {
        float sx=scale*rasterW/logicalW,sy=scale*rasterH/logicalH;
        int left=(int)MathF.Floor(x*sx),top=(int)MathF.Floor(y*sy);
        int width=w<=0?0:Math.Max(0,(int)MathF.Ceiling((x+w)*sx)-left);
        int height=h<=0?0:Math.Max(0,(int)MathF.Ceiling((y+h)*sy)-top);
        return(left,top,width,height);
    }

    public void ImageRegion(UiImage image,float x,float y,float w,float h,float sx,float sy,float sw,float sh,Vector4 tint)
        =>Quad(x,y,w,h,sx/image.Width,sy/image.Height,(sx+sw)/image.Width,(sy+sh)/image.Height,tint,image.Handle);

    public void Image(UiImage image, float x, float y, float w, float h,
        Vector4 tint)
        => Quad(x, y, w, h, 0f, 0f, 1f, 1f, tint, image.Handle);

    /// <summary>Original map symbols use an oriented four-corner quad. Keep
    /// UV identity and hit geometry together instead of rotating a bounding box.</summary>
    public void ImageQuad(UiImage image,Vector2 topLeft,Vector2 topRight,
        Vector2 bottomRight,Vector2 bottomLeft,Vector4 tint,float uvInset=0f)
    {
        if(image.Handle!=_boundTexture)Flush();
        _boundTexture=image.Handle;
        float lo=uvInset,hi=1f-uvInset;
        Point(topLeft,lo,lo);Point(topRight,hi,lo);Point(bottomRight,hi,hi);
        Point(topLeft,lo,lo);Point(bottomRight,hi,hi);Point(bottomLeft,lo,hi);
        void Point(Vector2 p,float u,float v)
        {
            _vertices.Add(p.X*Scale);_vertices.Add(p.Y*Scale);_vertices.Add(u);_vertices.Add(v);
            EmitColor93(tint);
        }
    }

    private bool _additiveImage;
    /// <summary>Original white-on-black glow artwork adds its light without
    /// darkening the background. The flush boundaries keep all ordinary UI
    /// consumers on the existing alpha blend path.</summary>
    public void ImageAdditive(UiImage image,float x,float y,float w,float h,
        Vector4 tint,bool flipX=false)
    {
        Flush();_additiveImage=true;
        try
        {
            Quad(x,y,w,h,flipX?1:0,0,flipX?0:1,1,tint,image.Handle);
            Flush();
        }
        finally {_additiveImage=false;}
    }

    public void Text(float x, float y, string text, Vector4 color, float pixel = 1f)
        => Text(x, y, text, color, pixel, 1f);

    /// <summary>Original39e270 title drawing uses SRC_ALPHA,ONE, then restores
    /// SRC_ALPHA,ONE_MINUS_SRC_ALPHA. Preserve that scoped composition without
    /// changing font metrics or other text consumers.</summary>
    public void TextAdditive(float x,float y,string text,Vector4 color,float pixel,float xScale=1)
    {
        Flush();_additiveImage=true;
        try {Text(x,y,text,color,pixel,xScale);Flush();}
        finally {_additiveImage=false;}
    }

    /// <summary>As <see cref="Text(float,float,string,Vector4,float)"/> but with the glyph
    /// cell and the advance scaled horizontally by <paramref name="xScale"/>. Used for the
    /// original condensed HUD face (the port ships one regular atlas); xScale=1 is the
    /// ordinary proportional rendering.</summary>
    public void Text(float x, float y, string text, Vector4 color, float pixel, float xScale)
    {
        if (!float.IsFinite(xScale) || xScale <= 0f) xScale = 1f;
        foreach (char c in text)
        {
            int glyph = c >= 32 && c < 127 ? c : '?';
            float u = glyph % 16 / 16f, v = glyph / 16 / 8f;
            // Linear filtering at cell boundaries otherwise samples adjacent
            // glyphs, producing stray strokes below scaled UI labels.
            Quad(x, y, 16f * pixel * xScale, 24f * pixel, u+_fontHalfTexel.X, v+_fontHalfTexel.Y,
                u + 1 / 16f-_fontHalfTexel.X, v + 1 / 8f-_fontHalfTexel.Y,
                color);
            x += _advances[glyph]*pixel*xScale;
        }
    }

    public float TextWidth(string text, float pixel = 1f)
    {
        ArgumentNullException.ThrowIfNull(text, "source");
        // Enumerable.Sum's float selector accumulates in double precision.
        double sum = 0;
        foreach (char c in text) sum += _advances[c>=32&&c<127?c:'?'];
        return (float)sum * pixel;
    }

    public float TextWidth(string text, float pixel, float xScale)
        => TextWidth(text, pixel) * (float.IsFinite(xScale) && xScale > 0f ? xScale : 1f);

    /// <summary>Original Android N3vFont bridge: one fixed14px sans glyph at a
    /// time, integer advance. The dedicated raster avoids faux-bold strokes and
    /// independently stretched UI lettering. The native atlas contains original
    /// APK/guest Skia pixels, caller width+1, right bearing-1 and W/2 whitespace.
    /// The earlier FreeType atlas remains a compatibility fallback.</summary>
    public void AndroidText(float x,float y,string text,Vector4 colour,float density)
        =>AndroidText(x,y,text,colour,density,1,1);

    /// <summary>Independent glyph axes for original controls whose text scale
    /// passes through separate horizontal and vertical reference transforms.</summary>
    public void AndroidText(float x,float y,string text,Vector4 colour,float density,
        float xScale,float yScale)
        =>AndroidText(x,y,text,colour,density,xScale,yScale,0x80u);

    /// <summary>Original TTFont flags control whitespace independently of glyph
    /// pixels. Native6d1d18..34 bypasses cached W/2 when flags&amp;0x22 is set.
    /// UI14 repeated actual IBrowser link font0x82 returns measured SPACE3;
    /// plain0x80 returns cached6. All existing callers retain0x80.</summary>
    public void AndroidText(float x,float y,string text,Vector4 colour,float density,
        float xScale,float yScale,uint nativeFontFlags)
        =>AndroidText(x,y,text,colour,density,xScale,yScale,nativeFontFlags,true);

    /// <summary>Original screen-space native glyph point policy. UiBatch has
    /// an orthographic pixel canvas; the explicit switch remains available for
    /// a caller whose source context requires a different point policy.</summary>
    public void AndroidText(float x,float y,string text,Vector4 colour,float density,
        float xScale,float yScale,uint nativeFontFlags,bool snapNativeRaster)
    {
        if(_androidFont is null){Text(x,y,text,colour,density*yScale,xScale/yScale);return;}
        UiImage nativeFont = _androidFont;
        int atlasDensity = 1;
        if (_androidNativeGlyphs && text.Length != 0 &&
            NativeGlyphFiles98.Magnifies(density, Scale, xScale, yScale, _viewportW, _viewportH, _rasterW, _rasterH) &&
            NativeGlyphDetail98() is { } detail)
        {
            nativeFont = detail;
            atlasDensity = NativeGlyphFiles98.OutlineDensity;
        }
        foreach(char c in text)
        {
            int glyph=c>=32&&c<127?c:'?';
            if(_androidNativeGlyphs)
            {
                if(glyph!=' ')
                {
                    float width=_androidAdvances[glyph]+1;
                    float sx=glyph%16*16+1,sy=glyph/16*24+1;
                    Quad(x,y,width*density*xScale,16*density*yScale,
                        sx*atlasDensity/nativeFont.Width,sy*atlasDensity/nativeFont.Height,
                        (sx+width)*atlasDensity/nativeFont.Width,(sy+16)*atlasDensity/nativeFont.Height,
                        colour,nativeFont.Handle,snapNativeRaster);
                }
                x+=AndroidNativeAdvance(glyph,nativeFontFlags)*density*xScale;
                continue;
            }
            float u=glyph%16/16f,v=glyph/16/8f;
            Quad(x,y,16*density*xScale,24*density*yScale,u+.5f/_androidFont.Width,v+.5f/_androidFont.Height,
                u+1/16f-.5f/_androidFont.Width,v+1/8f-.5f/_androidFont.Height,colour,_androidFont.Handle);
            x+=_androidAdvances[glyph]*density*xScale;
        }
    }

    public float AndroidTextWidth(string text,float density)
        =>AndroidTextWidth(text,density,0x80u);

    public float AndroidTextWidth(string text,float density,uint nativeFontFlags)
    {
        ArgumentNullException.ThrowIfNull(text, "source");
        double sum = 0;
        foreach (char c in text)
            sum += _androidNativeGlyphs
                ? AndroidNativeAdvance(c>=32&&c<127?c:'?',nativeFontFlags)
                : _androidAdvances[c>=32&&c<127?c:'?'];
        return (float)sum * density;
    }

    // Fixed14f SANS original95ASCII N3vFont oracle measures SPACE as3. This is
    // the actual source6d1b4c measured-space branch, not a global atlas change.
    private float AndroidNativeAdvance(int glyph,uint nativeFontFlags)
        =>glyph==' '&&(nativeFontFlags&0x22u)!=0?3f:_androidAdvances[glyph];

    public void ImageRotated(UiImage image,float x,float y,float w,float h,float angle,Vector4 tint)
    {
        if(image.Handle!=_boundTexture) Flush();
        _boundTexture=image.Handle;
        float cs=MathF.Cos(angle),sn=MathF.Sin(angle);
        Point(-.5f,-.5f,0f,0f);Point(.5f,-.5f,1f,0f);Point(.5f,.5f,1f,1f);
        Point(-.5f,-.5f,0f,0f);Point(.5f,.5f,1f,1f);Point(-.5f,.5f,0f,1f);
        void Point(float vx,float vy,float u,float v)
        {
            float px=vx*w,py=vy*h;
            _vertices.Add((x+w/2+px*cs-py*sn)*Scale); _vertices.Add((y+h/2+px*sn+py*cs)*Scale);
            _vertices.Add(u);_vertices.Add(v);
            EmitColor93(tint);
        }
    }

    private void Quad(float x, float y, float w, float h, float u, float v,
        float u1, float v1, Vector4 color, int texture = -1,
        bool snapNativeRaster = false)
    {
        int tex = texture < 0 ? FontTexture : texture;
        if (tex != _boundTexture)
            Flush();
        _boundTexture = tex;
        float s = Scale;
        float x0=x*s, x1=(x+w)*s, y0=y*s, y1=(y+h)*s;
        // Native glyph quads repeat corners across two triangles. Snap each
        // distinct axis coordinate once, preserving the exact raster policy.
        if(snapNativeRaster)
        {
            x0=AndroidNativeRasterCoordinate83(x0,_viewportW,_rasterW);
            x1=AndroidNativeRasterCoordinate83(x1,_viewportW,_rasterW);
            y0=AndroidNativeRasterCoordinate83(y0,_viewportH,_rasterH);
            y1=AndroidNativeRasterCoordinate83(y1,_viewportH,_rasterH);
        }
        int start=_vertices.Count;
        _vertices.EnsureCapacity(start+48);
        System.Runtime.InteropServices.CollectionsMarshal.SetCount(_vertices,start+48);
        var packet=System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_vertices).Slice(start,48);
        Point(packet.Slice(0,8),x0,y0,u,v,color);
        Point(packet.Slice(8,8),x1,y0,u1,v,color);
        Point(packet.Slice(16,8),x1,y1,u1,v1,color);
        Point(packet.Slice(24,8),x0,y0,u,v,color);
        Point(packet.Slice(32,8),x1,y1,u1,v1,color);
        Point(packet.Slice(40,8),x0,y1,u,v1,color);
        void Point(Span<float> point,float px,float py,float pu,float pv,Vector4 color)
        {
            point[0]=px;point[1]=py;point[2]=pu;point[3]=pv;
            EmitColor93(point,color);
        }
    }

    // Original28b650 pixel branch: floorf(transformedPixel + .001f).
    // Convert using the actual raster grid, then return to the projection
    // domain expected by this batch. No physical-screen pixel constant is used.
    internal static float AndroidNativeRasterCoordinate83(float projected,
        int projectionPixels,int rasterPixels)
    {
        float native=projected*rasterPixels/projectionPixels;
        return MathF.Floor(native+.001f)*projectionPixels/rasterPixels;
    }

    public void End()
    {
        Flush();
        _boundTexture = -1;
        Restore(EnableCap.DepthTest,_depthWasEnabled);
        Restore(EnableCap.CullFace,_cullWasEnabled);
        Restore(EnableCap.Blend,_blendWasEnabled);
        static void Restore(EnableCap cap,bool enabled) { if(enabled)GL.Enable(cap);else GL.Disable(cap); }
    }

    private void Flush()
    {
        if (_vertices.Count == 0)
            return;
        _shader.Use();
        _shader.SetVector3("uViewport",
            new Vector3(_viewportW, _viewportH, 0));
        _shader.SetInt("uTex", 0);
        _shader.SetVector3("uSharpTexel95", _androidFont is { } font95 && _boundTexture == font95.Handle && !_hdAndroidFont97f9
            ? new Vector3(font95.Width, font95.Height, 0) : Vector3.Zero);
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, _boundTexture);
        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.CullFace);
        GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha,
            _additiveImage?BlendingFactor.One:BlendingFactor.OneMinusSrcAlpha);
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        int count=_vertices.Count;
        if(_uploadVertices83.Length<count)Array.Resize(ref _uploadVertices83,Math.Max(count,_uploadVertices83.Length*2));
        _vertices.CopyTo(_uploadVertices83);
        GL.BufferData(BufferTarget.ArrayBuffer, count * sizeof(float),
            _uploadVertices83, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles, 0, count / 8);
        GL.BindVertexArray(0);
        GL.Disable(EnableCap.Blend);
        GL.Enable(EnableCap.DepthTest);
        _vertices.Clear();
    }

    public void Dispose()
    {
        foreach (UiImage image in _owned)
            GL.DeleteTexture(image.Handle);
        _owned.Clear();
        GL.DeleteTexture(FontTexture);
        GL.DeleteBuffer(_vbo);
        GL.DeleteVertexArray(_vao);
        _shader.Dispose();
    }
}

public sealed class UiImage : IDisposable
{
    public int Handle { get; }
    public int Width { get; }
    public int Height { get; }
    public string Path { get; }
    public UiImage(int handle, int width, int height, string path)
    { Handle = handle; Width = width; Height = height; Path = path; }
    public void Dispose() => GL.DeleteTexture(Handle);
}
