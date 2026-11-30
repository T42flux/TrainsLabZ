using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Engine;

/// <summary>Screen-space debug panel. Independent of scene lighting, depth and camera.</summary>
public sealed class DebugOverlay : IDisposable
{
    private readonly Shader _shader;
    private readonly int _vao, _vbo, _texture;
    private readonly List<float> _vertices=new();
    public bool Visible { get; set; }
    public int Tab { get; set; }
    public int Scroll { get; set; }
    public int MinimumSeverity { get; set; }
    public bool Paused { get; set; }
    public bool Searching { get; set; }
    public string Search { get; set; }="";
    public bool CurrentMapOnly { get; set; }
    private DebugEntry[]? _frozen;
    private static readonly string[] Tabs={"F1 Overview","F2 Log","F3 Route","F4 VM / trains","F5 Geometry","F6 Audio / system"};
    private static readonly Vector4 Ink=new(.87f,.91f,.96f,1), Cyan=new(.4f,.85f,1,1), Warn=new(1,.76f,.27f,1), Error=new(1,.37f,.38f,1);

    public DebugOverlay()
    {
        _shader=new Shader("""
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
            uniform sampler2D uFont;
            out vec4 outputColor;
            void main(){outputColor=vec4(color.rgb,color.a*texture(uFont,uv).a);}
            """);
        using var stream=typeof(DebugOverlay).Assembly.GetManifestResourceStream("TrainzLab.DebugFont.png")
            ?? throw new InvalidDataException("Debug font resource missing");
        var font=ImageResult.FromStream(stream,ColorComponents.RedGreenBlueAlpha);
        _texture=GL.GenTexture();GL.BindTexture(TextureTarget.Texture2D,_texture);
        GL.TexImage2D(TextureTarget.Texture2D,0,PixelInternalFormat.Rgba8,font.Width,font.Height,0,PixelFormat.Rgba,PixelType.UnsignedByte,font.Data);
        GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMagFilter,(int)TextureMagFilter.Linear);
        _vao=GL.GenVertexArray(); _vbo=GL.GenBuffer();
        GL.BindVertexArray(_vao);GL.BindBuffer(BufferTarget.ArrayBuffer,_vbo);
        for(int i=0;i<3;i++)
        {
            GL.EnableVertexAttribArray(i);
            GL.VertexAttribPointer(i,i==2?4:2,VertexAttribPointerType.Float,false,32,i==2?16:i*8);
        }
        GL.BindVertexArray(0);
    }

    public void Toggle()
    {
        Visible=!Visible; Searching=false;
        Console.WriteLine($"debug-window: {(Visible?"open":"closed")} (Shift+C)");
    }
    public void Draw(int width,int height,IReadOnlyList<string> diagnostics)
    {
        if(!Visible) return;
        float left=20, top=20, panelWidth=MathF.Min(width-40,1540), panelHeight=MathF.Min(height-40,970);
        if(panelWidth<260 || panelHeight<180) return;
        int columns=Math.Max(20,(int)((panelWidth-32)/10));
        _vertices.Clear();
        Rect(left,top,panelWidth,panelHeight,new(.025f,.04f,.065f,.97f));
        Text(left+16,top+12,"TRAINZLAB v33  /  DEBUG WINDOW",Cyan);
        var counts=DebugLog.Counts();
        Text(left+16,top+38,$"{DebugLog.Map}    SESSION: INFO {counts[0]}    WARN {counts[1]}    ERROR {counts[2]}    Shift+C closes",Ink);
        float tabWidth=(panelWidth-32)/Tabs.Length;
        for(int i=0;i<Tabs.Length;i++)
        {
            Rect(left+16+i*tabWidth,top+68,tabWidth-3,26,i==Tab?new(.13f,.28f,.4f,1):new(.075f,.11f,.17f,1));
            Text(left+21+i*tabWidth,top+71,Tabs[i],i==Tab?Cyan:Ink,Math.Min(10,(tabWidth-8)/Tabs[i].Length));
        }
        Text(left+16,top+106,$"F7 severity: {new[]{"ALL","WARN + ERROR","ERROR"}[MinimumSeverity]}   F8 {(Paused?"PAUSED":"LIVE")}   F9 export   F10 {(CurrentMapOnly?"current route":"all routes")}",Ink);
        Text(left+16,top+130,$"Ctrl+F search: {Search}{(Searching?"_":"")}   PgUp/PgDn or wheel scroll; Home/End",Ink);
        var lines=new List<(string Text,Vector4 Color)>();
        foreach(string text in diagnostics) Wrap(text,Ink);
        if(Tab==1)
        {
            if(!Paused) _frozen=null;
            DebugEntry[] rows=Paused ? _frozen ??= DebugLog.Snapshot() : DebugLog.Snapshot();
            foreach(var entry in rows.Where(e=>(int)e.Severity>=MinimumSeverity &&
                (!CurrentMapOnly || e.Map==DebugLog.Map || e.Map=="startup") &&
                (Search.Length==0 || ($"{e.Map} {e.Source} {e.Message}").Contains(Search,StringComparison.OrdinalIgnoreCase))))
            {
                string level=entry.Severity==DebugSeverity.Warning?"WARN":entry.Severity==DebugSeverity.Error?"ERROR":"INFO";
                Wrap($"{entry.Id,5} {entry.Time:HH:mm:ss} {level,-5} [{entry.Map}/{entry.Source}] {entry.Message}",entry.Severity==DebugSeverity.Warning?Warn:entry.Severity==DebugSeverity.Error?Error:Ink);
            }
        }
        else if(Search.Length>0) lines=lines.Where(l=>l.Text.Contains(Search,StringComparison.OrdinalIgnoreCase)).ToList();
        int rowsVisible=Math.Max(1,(int)((panelHeight-202)/21));
        Scroll=Math.Clamp(Scroll,0,Math.Max(0,lines.Count-rowsVisible));
        int first=Tab==1?Math.Max(0,lines.Count-rowsVisible-Scroll):Scroll;
        for(int i=0;i<rowsVisible && first+i<lines.Count;i++) Text(left+16,top+162+i*21,lines[first+i].Text,lines[first+i].Color);
        Text(left+16,top+panelHeight-28,$"Rows {first+1}-{Math.Min(lines.Count,first+rowsVisible)} / {lines.Count}   Buffer {DebugLog.Snapshot().Length}/{DebugLog.Capacity}; full log saved on disk",Cyan);
        _shader.Use();_shader.SetVector3("uViewport",new(width,height,0));_shader.SetInt("uFont",0);
        GL.ActiveTexture(TextureUnit.Texture0);GL.BindTexture(TextureTarget.Texture2D,_texture);
        GL.Disable(EnableCap.DepthTest);GL.Disable(EnableCap.CullFace);GL.PolygonMode(TriangleFace.FrontAndBack,PolygonMode.Fill);
        GL.Enable(EnableCap.Blend);GL.BlendFunc(BlendingFactor.SrcAlpha,BlendingFactor.OneMinusSrcAlpha);
        GL.BindVertexArray(_vao);GL.BindBuffer(BufferTarget.ArrayBuffer,_vbo);
        float[] data=_vertices.ToArray();GL.BufferData(BufferTarget.ArrayBuffer,data.Length*sizeof(float),data,BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles,0,data.Length/8);GL.BindVertexArray(0);
        GL.Disable(EnableCap.Blend);GL.Enable(EnableCap.DepthTest);
        void Wrap(string text,Vector4 color)
        {
            foreach(string paragraph in text.Split('\n'))
            {
                string remaining=paragraph.TrimEnd('\r');
                if(remaining.Length==0) lines.Add(("",color));
                while(remaining.Length>0)
                {
                    int n=Math.Min(columns,remaining.Length);lines.Add((remaining[..n],color));remaining=remaining[n..];
                }
            }
        }
    }
    private void Text(float x,float y,string text,Vector4 color,float advance=10)
    {
        foreach(char c in text)
        {
            int glyph=c>=32 && c<127?c:'?';
            float u=(glyph%16)/16f,v=(glyph/16)/8f;
            Quad(x,y,advance,20,u,v,u+1/16f,v+1/8f,color);x+=advance;
        }
    }
    private void Rect(float x,float y,float w,float h,Vector4 color) => Quad(x,y,w,h,.97f,.97f,.97f,.97f,color);
    private void Quad(float x,float y,float w,float h,float u,float v,float u1,float v1,Vector4 color)
    {
        Point(x,y,u,v);Point(x+w,y,u1,v);Point(x+w,y+h,u1,v1);
        Point(x,y,u,v);Point(x+w,y+h,u1,v1);Point(x,y+h,u,v1);
        void Point(float px,float py,float pu,float pv)
        { _vertices.AddRange(new[]{px,py,pu,pv,color.X,color.Y,color.Z,color.W}); }
    }
    public void Dispose() { GL.DeleteBuffer(_vbo);GL.DeleteVertexArray(_vao);GL.DeleteTexture(_texture);_shader.Dispose(); }
}
