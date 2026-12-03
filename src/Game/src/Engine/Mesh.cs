using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace TrainzLab.Engine;

/// <summary>One float attribute: location, component count, offset in floats.</summary>
public readonly record struct VertexAttribute(int Location, int Size, int OffsetFloats);

/// <summary>
/// Simple VAO/VBO/EBO wrapper. Default attribute layouts:
///   location 0 = vec3 position, 1 = vec3 normal, 2 = vec3 colour (terrain),
///   location 3 = vec2 uv (scenery / consist).
/// floatsPerVertex selects how many of those are present:
///   3 = position, 6 = position+normal, 8 = position+normal+uv,
///   9 = position+normal+colour. CreateAttributed takes an explicit layout
///   (used by the v3 terrain: + location 3 splat uv, 8 section index).
/// </summary>
public sealed class Mesh : IDisposable
{
    private int _vao;
    private int _vbo;
    private int _ebo;
    private int _stride;
    private VertexAttribute[]? _layout;
    private bool _verticesEdited;
    private List<PoseView>? _poseViews;
    private sealed record WorldSource922(byte[]? Compressed, byte[] Digest, PreparedGeometry97f11.Slice Slice = default,
        int FloatsPerVertex = 8)
    {
        internal byte[] Read() => Compressed ?? Slice.Read();
        internal long Length => Compressed?.LongLength ?? Slice.Length;
    }
    private WorldSource922? _worldSource922;
    private bool _disposed922;
    private long _worldGpuBytes922;
    internal bool DeferredWorld922=>_worldSource922 is not null;
    internal Vector3 WorldMin922 {get;private set;}
    internal Vector3 WorldMax922 {get;private set;}
    internal long CompressedWorldBytes922=>_worldSource922?.Length ?? 0;

    internal TerrainDrawChunks? TerrainChunks {get;private set;}
    internal int SourceIndexBuffer=>_ebo;

    public int IndexCount { get; }
    public int VertexCount { get; }
    public PrimitiveType Mode { get; }
    /// <summary>GL-thread read-only check: queued CPU creation alone is not
    /// a completed model resource. Deleted handles fail the actual GL query.</summary>
    public bool IsGpuResident => _vao!=0&&_vbo!=0&&_ebo!=0&&
        GL.IsVertexArray(_vao)&&GL.IsBuffer(_vbo)&&GL.IsBuffer(_ebo);

    private Mesh(PrimitiveType mode, int vertexCount, int indexCount)
    {
        Mode = mode;
        VertexCount = vertexCount;
        IndexCount = indexCount;
    }

    public static Mesh Create(float[] interleaved, uint[] indices, int floatsPerVertex,
        PrimitiveType mode)
    {
        VertexAttribute[] layout = floatsPerVertex switch
        {
            3 => new[] { new VertexAttribute(0, 3, 0) },
            6 => new[]
            {
                new VertexAttribute(0, 3, 0),
                new VertexAttribute(1, 3, 3),
            },
            8 => new[]
            {
                new VertexAttribute(0, 3, 0),
                new VertexAttribute(1, 3, 3),
                new VertexAttribute(3, 2, 6),
            },
            9 => new[]
            {
                new VertexAttribute(0, 3, 0),
                new VertexAttribute(1, 3, 3),
                new VertexAttribute(2, 3, 6),
            },
            _ => throw new ArgumentOutOfRangeException(
                nameof(floatsPerVertex), floatsPerVertex, "no default layout"),
        };
        return CreateAttributed(interleaved, indices, floatsPerVertex, mode, layout);
    }

    public static Mesh CreateAttributed(float[] interleaved, uint[] indices,
        int floatsPerVertex, PrimitiveType mode, params VertexAttribute[] layout)
        =>CreateAttributedCore(interleaved,indices,floatsPerVertex,mode,false,layout);

    internal static Mesh CreateTerrain(float[] interleaved,uint[] indices,int floatsPerVertex,
        PrimitiveType mode,params VertexAttribute[] layout)
        =>CreateAttributedCore(interleaved,indices,floatsPerVertex,mode,true,layout);

    private static Mesh CreateAttributedCore(float[] interleaved,uint[] indices,int floatsPerVertex,
        PrimitiveType mode,bool terrain,VertexAttribute[] layout)
    {
        var mesh = new Mesh(mode, interleaved.Length / floatsPerVertex, indices.Length);
        GpuUploadQueue.Run(()=>mesh.UploadBuffers922(interleaved,indices,floatsPerVertex,terrain,layout),
            checked((long)interleaved.Length*sizeof(float)+(long)indices.Length*sizeof(uint)));
        return mesh;
    }
    // fix4: GL errors stay pending until read. On GLES an earlier, unrelated call (a desktop-only enum) left
    // InvalidEnum pending and the deferred-upload check below reported it as a refused allocation, closing the game
    // on the first Rosworth frame. Clear what is already pending (logged once) so the check covers only this upload.
    private static bool _staleGlErrorLogged924;
    private static void ClearPendingGlErrors924()
    {
        for(int i=0;i<16;i++)
        {
            var pending=GL.GetError();
            if(pending==OpenTK.Graphics.OpenGL4.ErrorCode.NoError)return;
            if(!_staleGlErrorLogged924)
            {
                _staleGlErrorLogged924=true;
                Console.WriteLine("gl: "+pending+" was left pending by an earlier GL call before a deferred mesh upload; cleared, not an allocation failure");
            }
        }
    }
    private void UploadBuffers922(float[] interleaved,uint[] indices,int floatsPerVertex,bool terrain,VertexAttribute[] layout,
        int floatCount=-1,int indexCount=-1)
    {
        ObjectDisposedException.ThrowIf(_disposed922,this);int stride=floatsPerVertex*sizeof(float);
        if(floatCount<0)floatCount=interleaved.Length;
        if(indexCount<0)indexCount=indices.Length;
        if(_worldSource922 is not null)ClearPendingGlErrors924();
        _vao = GL.GenVertexArray(); _vbo = GL.GenBuffer(); _ebo = GL.GenBuffer();
        GL.BindVertexArray(_vao);

        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, floatCount * sizeof(float),
            interleaved, BufferUsageHint.StaticDraw);

        foreach (VertexAttribute a in layout)
        {
            GL.EnableVertexAttribArray(a.Location);
            GL.VertexAttribPointer(a.Location, a.Size, VertexAttribPointerType.Float,
                false, stride, a.OffsetFloats * sizeof(float));
        }
        _layout=layout.ToArray();_stride=stride;

        GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indexCount * sizeof(uint),
            indices, BufferUsageHint.StaticDraw);

        // Build bounds from the exact arrays just uploaded on this queue/context,
        // not an earlier snapshot that could differ from deferred upload inputs.
        if(terrain&&Mode==PrimitiveType.Triangles&&layout.Any(a=>a.Location==0&&a.Size>=3&&a.OffsetFloats==0)&&GpuTerrainVisibility.Enabled)
            TerrainChunks=TerrainDrawChunks.Create(interleaved,indices,floatsPerVertex);

        GL.BindVertexArray(0);
        if(_worldSource922 is not null&&GL.GetError()is{}error&&error!=OpenTK.Graphics.OpenGL4.ErrorCode.NoError)
        {GL.DeleteBuffer(_ebo);GL.DeleteBuffer(_vbo);GL.DeleteVertexArray(_vao);_vao=_vbo=_ebo=0;throw new InvalidOperationException("Deferred source GPU allocation refused: "+error);}
        
    }
    private const int DeferredPackScratchLimit98 = 64 * 1024;
    [ThreadStatic] private static MemoryStream? _deferredPackScratch98;

    private static byte[] PackDeferredWorld98(ReadOnlySpan<byte> vertices,ReadOnlySpan<byte> indices)
    {
        long words = (long)vertices.Length + indices.Length;
        int initialCapacity = (int)Math.Min(int.MaxValue / 2,words / 2 + 4096);
        if (words > DeferredPackScratchLimit98)
        {
            using var large = new MemoryStream(initialCapacity);
            return Compress(large,vertices,indices);
        }

        var scratch = _deferredPackScratch98 ??= new MemoryStream(initialCapacity);
        scratch.SetLength(0);
        try { return Compress(scratch,vertices,indices); }
        finally
        {
            // The returned bytes are already copied out. Keep only bounded
            // scratch on the thread, never a route-sized packed buffer.
            if (scratch.Capacity > DeferredPackScratchLimit98)
            {
                scratch.Dispose();
                _deferredPackScratch98 = null;
            }
        }

        static byte[] Compress(MemoryStream target,ReadOnlySpan<byte> vertexBytes,ReadOnlySpan<byte> indexBytes)
        {
            using (var zip = new DeflateStream(target,CompressionLevel.Fastest,true))
            {
                zip.Write(vertexBytes);
                zip.Write(indexBytes);
            }
            return target.ToArray();
        }
    }

    /// <summary>Lossless immutable world-space draw source for large static
    /// spline chunks. CPU metadata is not GPU admission: the first visible draw
    /// creates the real buffers; offscreen eviction can recreate the same bytes.
    /// No physics, source geometry, visible detail or texture quality is cut.</summary>
    private static readonly VertexAttribute[] WorldSplineLayout98 = [new(0, 3, 0), new(1, 3, 3), new(3, 2, 6)];
    private static readonly VertexAttribute[] BumpedSplineLayout98 = [.. WorldSplineLayout98, new(9, 3, 8)];
    internal int WorldFloatsPerVertex98 => _worldSource922?.FloatsPerVertex ?? 8;

    private static VertexAttribute[] WorldSplineLayoutFor98(int stride)
        => stride == 11 ? BumpedSplineLayout98 : WorldSplineLayout98;

    internal static Mesh CreateSplineSurface98(float[] vertices, uint[] indices, float[]? tangents)
        => tangents is null ? Create(vertices, indices, 8, PrimitiveType.Triangles)
            : CreateAttributed(InterleaveSplineTangents98(vertices, tangents), indices, 11, PrimitiveType.Triangles, BumpedSplineLayout98);

    internal static Mesh CreateDeferredSplineSurface98(float[] vertices, uint[] indices, float[]? tangents)
        => tangents is null ? CreateDeferredWorld922(vertices, indices)
            : CreateDeferredWorld922(InterleaveSplineTangents98(vertices, tangents), indices, 11);

    private static float[] InterleaveSplineTangents98(float[] vertices, float[] tangents)
    {
        int count = vertices.Length / 8;
        if (vertices.Length % 8 != 0 || tangents.Length != count * 3)
            throw new InvalidDataException("Invalid generated ballast tangent extent.");
        var interleaved = new float[checked(count * 11)];
        for (int vertex = 0; vertex < count; vertex++)
        {
            vertices.AsSpan(vertex * 8, 8).CopyTo(interleaved.AsSpan(vertex * 11));
            tangents.AsSpan(vertex * 3, 3).CopyTo(interleaved.AsSpan(vertex * 11 + 8));
        }
        return interleaved;
    }

    internal static Mesh CreateDeferredWorld922(float[] vertices, uint[] indices)
        => CreateDeferredWorld922(vertices, indices, 8);

    private static Mesh CreateDeferredWorld922(float[] vertices, uint[] indices, int stride)
    {
        GpuUploadQueue.CheckColdCancellation922();
        if(vertices.Length==0||vertices.Length%stride!=0||indices.Length==0||IndexOutOfRange924(indices,(uint)(vertices.Length/stride)))throw new InvalidDataException("Invalid deferred source world geometry.");
        var min=new Vector3(float.PositiveInfinity);var max=new Vector3(float.NegativeInfinity);
        for(int i=0;i<vertices.Length;i+=stride){var p=new Vector3(vertices[i],vertices[i+1],vertices[i+2]);if(!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z))throw new InvalidDataException("Nonfinite source world bound.");min=Vector3.ComponentMin(min,p);max=Vector3.ComponentMax(max,p);}
        using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);digest.AppendData(MemoryMarshal.AsBytes(vertices.AsSpan()));digest.AppendData(MemoryMarshal.AsBytes(indices.AsSpan()));
        byte[] compressed = PackDeferredWorld98(MemoryMarshal.AsBytes(vertices.AsSpan()),MemoryMarshal.AsBytes(indices.AsSpan()));
        var result=new Mesh(PrimitiveType.Triangles,vertices.Length/stride,indices.Length)
            { WorldMin922=min,WorldMax922=max,_worldSource922=new(compressed,digest.GetHashAndReset(),FloatsPerVertex:stride) };
        GpuUploadQueue.CheckColdCancellation922();return result;
    }
    internal static Mesh CreateResidentWorldReplacement98(float[] vertices, uint[] indices)
    {
        var mesh = CreateDeferredWorld922(vertices, indices);
        try
        {
            // These are the exact arrays just validated and stored. Upload them
            // directly instead of round-tripping through the eviction backing.
            mesh.UploadWorldGeometry927(vertices, indices);
            return mesh;
        }
        catch
        {
            mesh.Dispose();
            throw;
        }
    }

    internal Mesh ShareResidentWorldReplacement98()
    {
        var mesh = ShareDeferredWorld97f11();
        try
        {
            mesh.UploadDecoded927(mesh.BorrowDeferredGeometry97f11());
            return mesh;
        }
        catch
        {
            mesh.Dispose();
            throw;
        }
    }

    internal Mesh ShareDeferredWorld97f11()
    {
        var source = _worldSource922 ?? throw new InvalidOperationException("Mesh has no deferred geometry.");
        return new Mesh(Mode, VertexCount, IndexCount)
        {
            WorldMin922 = WorldMin922,
            WorldMax922 = WorldMax922,
            _worldSource922 = source,
        };
    }

    internal byte[] DeferredGeometryDigest97f11()
        => _worldSource922?.Digest ?? throw new InvalidOperationException("Mesh has no deferred geometry.");

    internal (float[] Vertices, uint[] Indices) BorrowDeferredGeometry97f11()
        => Decode927(_worldSource922 ?? throw new InvalidOperationException("Mesh has no deferred geometry."),
            checked(VertexCount * WorldFloatsPerVertex98), IndexCount);

    internal static void ReturnDeferredGeometry97f11((float[] Vertices, uint[] Indices) geometry)
        => ReturnDecoded927(geometry);

    internal void WritePreparedWorld97f11(BinaryWriter writer)
    {
        var source = _worldSource922 ?? throw new InvalidOperationException("The spline chunk has no deferred source.");
        // A negative count marks the attributed world layout. Existing ordinary chunks keep their original bytes.
        writer.Write(source.FloatsPerVertex == 11 ? -VertexCount : VertexCount);
        writer.Write(IndexCount);
        PreparedGeometry97f11.WriteVector(writer, WorldMin922);
        PreparedGeometry97f11.WriteVector(writer, WorldMax922);
        writer.Write(source.Digest);
        PreparedGeometry97f11.WriteBytes(writer, source.Read());
    }

    internal static Mesh ReadPreparedWorld97f11(BinaryReader reader, string path)
    {
        int encodedCount = reader.ReadInt32();
        if (encodedCount is < -4_000_000 or 0 or > 4_000_000)
            throw new InvalidDataException("Prepared spline vertex count is outside its limit.");
        int stride = encodedCount < 0 ? 11 : 8;
        int vertices = Math.Abs(encodedCount), indices = PreparedGeometry97f11.Count(reader, 12_000_000);
        if (indices == 0 || indices % 3 != 0) throw new InvalidDataException("Prepared spline extent differs.");
        var min = PreparedGeometry97f11.ReadVector(reader);
        var max = PreparedGeometry97f11.ReadVector(reader);
        byte[] digest = new byte[32];
        reader.BaseStream.ReadExactly(digest);
        return new Mesh(PrimitiveType.Triangles, vertices, indices)
        {
            WorldMin922 = min, WorldMax922 = max,
            _worldSource922 = new(null, digest, PreparedGeometry97f11.ReadSlice(reader, path, 64 * 1024 * 1024), stride)
        };
    }

    internal Mesh RestorePreparedImmediate97f11()
    {
        int stride = WorldFloatsPerVertex98;
        var decoded = Decode927(_worldSource922!, checked(VertexCount * stride), IndexCount);
        try
        {
            return CreateAttributed(decoded.Vertices.AsSpan(0, VertexCount * stride).ToArray(),
                decoded.Indices.AsSpan(0, IndexCount).ToArray(), stride, PrimitiveType.Triangles, WorldSplineLayoutFor98(stride));
        }
        finally { ReturnDecoded927(decoded); }
    }

    private static bool IndexOutOfRange924(uint[] indices,uint vertexCount)
    {
        foreach(uint index in indices)if(index>=vertexCount)return true;
        return false;
    }
    private void EnsureDrawable922()
    {
        ObjectDisposedException.ThrowIf(_disposed922,this);
        if(_vao!=0)return;
        var source=_worldSource922??throw new InvalidOperationException("Queued mesh graphics have not been published.");
        // fix6: a chunk already being prepared on a worker is finished, not decoded twice.
        if(_prepare927 is {} pending){_prepare927=null;UploadDecoded927(pending.GetAwaiter().GetResult());return;}
        UploadDecoded927(Decode927(source,checked(VertexCount*source.FloatsPerVertex),IndexCount));
    }
    // fix6 (chunk loading): the decode + fingerprint check of a deferred chunk runs on a worker thread before the
    // chunk is needed; only the GL upload stays on the owning thread. Same bytes, same verification.
    private System.Threading.Tasks.Task<(float[] Vertices,uint[] Indices)>? _prepare927;
    internal bool Resident927=>_vao!=0;
    internal bool Preparing927=>_prepare927 is not null;
    internal bool SunShadowPreparationReady98 => !_disposed922 && _prepare927 is { IsCompletedSuccessfully: true };
    internal void BeginPrepare927()
    {
        if(_vao!=0||_prepare927 is not null||_disposed922||_worldSource922 is not {} source)return;
        int floats=checked(VertexCount*source.FloatsPerVertex),count=IndexCount;
        _prepare927=System.Threading.Tasks.Task.Run(()=>Decode927(source,floats,count));
    }
    /// <summary>GL thread: uploads a finished worker preparation. Returns true when an upload happened.</summary>
    internal bool CompletePrepared927(bool upload = true)
    {
        if(_prepare927 is not {IsCompleted:true} task)return false;
        _prepare927=null;
        var decoded=task.GetAwaiter().GetResult();
        if(!upload||_vao!=0||_disposed922){ReturnDecoded927(decoded);return false;}
        UploadDecoded927(decoded);return true;
    }
    private static (float[] Vertices,uint[] Indices) Decode927(WorldSource922 source,int floats,int indexCount)
    {
        // fix4: GL copies the staging arrays, so borrow pooled ones instead of a fresh large pair per (re)upload.
        float[] vertices=System.Buffers.ArrayPool<float>.Shared.Rent(floats);
        uint[] indices=System.Buffers.ArrayPool<uint>.Shared.Rent(indexCount);
        try
        {
            var vertexSpan=vertices.AsSpan(0,floats);var indexSpan=indices.AsSpan(0,indexCount);
            using(var input=new MemoryStream(source.Read(), false))using(var zip=new DeflateStream(input,CompressionMode.Decompress))
            {zip.ReadExactly(MemoryMarshal.AsBytes(vertexSpan));zip.ReadExactly(MemoryMarshal.AsBytes(indexSpan));if(zip.ReadByte()!=-1)throw new InvalidDataException("Extra bytes in deferred source geometry.");}
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);digest.AppendData(MemoryMarshal.AsBytes(vertexSpan));digest.AppendData(MemoryMarshal.AsBytes(indexSpan));
            if(!digest.GetHashAndReset().AsSpan().SequenceEqual(source.Digest))throw new InvalidDataException("Deferred source geometry fingerprint differs.");
            return (vertices,indices);
        }
        catch{ReturnDecoded927((vertices,indices));throw;}
    }
    private static void ReturnDecoded927((float[] Vertices,uint[] Indices) decoded)
    {
        System.Buffers.ArrayPool<float>.Shared.Return(decoded.Vertices);
        System.Buffers.ArrayPool<uint>.Shared.Return(decoded.Indices);
    }
    private void UploadDecoded927((float[] Vertices,uint[] Indices) decoded)
    {
        try { UploadWorldGeometry927(decoded.Vertices, decoded.Indices); }
        finally { ReturnDecoded927(decoded); }
    }

    private void UploadWorldGeometry927(float[] vertices, uint[] indices)
    {
        int stride = WorldFloatsPerVertex98;
        int floats = checked(VertexCount * stride);
        UploadBuffers922(vertices, indices, stride, false, WorldSplineLayoutFor98(stride), floats, IndexCount);
        // Track the real externally owned buffer bytes for their exact resource
        // lifetime, not a fabricated heap limit or a per-frame forced collection.
        _worldGpuBytes922=checked((long)floats*4+(long)IndexCount*4);GC.AddMemoryPressure(_worldGpuBytes922);
    }
    internal void EvictDeferredWorld922()
    {
        if(_worldSource922 is null||_vao==0)return;
        if(_poseViews is{Count:>0}||TerrainChunks is not null||_verticesEdited)throw new InvalidOperationException("Mutable/shared mesh cannot be evicted as a static source chunk.");
        GL.BindVertexArray(0);GL.DeleteBuffer(_ebo);GL.DeleteBuffer(_vbo);GL.DeleteVertexArray(_vao);_vao=_vbo=_ebo=0;
        if(_worldGpuBytes922>0){GC.RemoveMemoryPressure(_worldGpuBytes922);_worldGpuBytes922=0;}
    }

    public void DrawRange136(int firstIndex,int indexCount)
    {
        if(firstIndex<0||indexCount<0||firstIndex>IndexCount-indexCount)
            throw new ArgumentOutOfRangeException(nameof(firstIndex));
        EnsureDrawable922();GL.BindVertexArray(_vao);
        GL.DrawElements(Mode,indexCount,DrawElementsType.UnsignedInt,checked(firstIndex*sizeof(uint)));
    }

    public void Draw()
    {
        EnsureDrawable922();GL.BindVertexArray(_vao);
        GL.DrawElements(Mode, IndexCount, DrawElementsType.UnsignedInt, 0);
    }

    /// <summary>GL-thread update of this occurrence's owned cab geometry.
    /// Shared catalogue meshes must never be passed to this consumer.</summary>
    public void UpdateVertices(float[] interleaved,int floatsPerVertex)
    {
        if(!IsGpuResident||interleaved.Length!=VertexCount*floatsPerVertex)
            throw new InvalidOperationException("Cab mesh update requires its complete GPU resource and unchanged vertex identity.");
        GL.BindBuffer(BufferTarget.ArrayBuffer,_vbo);
        GL.BufferSubData(BufferTarget.ArrayBuffer,IntPtr.Zero,interleaved.Length*sizeof(float),interleaved);
        TerrainChunks=null; // An edited mesh cannot use bounds of its prior vertices.
        _verticesEdited=true;
        while(_poseViews is {Count:>0})_poseViews[^1].Dispose();
    }

    /// <summary>build97-fix1: upload only a changed vertex range of a terrain board (the touched tiles).</summary>
    internal void UpdateVertexRange97f1(float[] all,int firstVertex,int vertexCount,int floatsPerVertex)
    {
        if(!IsGpuResident||firstVertex<0||vertexCount<=0||firstVertex+vertexCount>VertexCount||(firstVertex+vertexCount)*floatsPerVertex>all.Length)
            throw new InvalidOperationException("Terrain board range update lies outside its mesh.");
        GL.BindBuffer(BufferTarget.ArrayBuffer,_vbo);
        GL.BufferSubData(BufferTarget.ArrayBuffer,(IntPtr)(firstVertex*floatsPerVertex*sizeof(float)),vertexCount*floatsPerVertex*sizeof(float),ref all[firstVertex*floatsPerVertex]);
    }
    internal void DrawIndirectIndices(int indices,int command)
    {
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer,indices);
        GL.BindBuffer(BufferTarget.DrawIndirectBuffer,command);
        GpuComputeDispatch.DrawIndirect();
        GL.BindBuffer(BufferTarget.DrawIndirectBuffer,0);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer,_ebo); // Restore this VAO's ordinary draw.
    }

    public void Dispose()
    {
        if(_disposed922)return;_disposed922=true;_worldSource922=null;
        if(_worldGpuBytes922>0){GC.RemoveMemoryPressure(_worldGpuBytes922);_worldGpuBytes922=0;}
        while(_poseViews is {Count:>0})_poseViews[^1].Dispose();
        GL.DeleteBuffer(_vbo);
        GL.DeleteBuffer(_ebo);
        GL.DeleteVertexArray(_vao);
    }

    internal bool SunShadowMeshResident98 => !_disposed922 && _vao != 0 && _layout is not null && Mode == PrimitiveType.Triangles;

    internal void BindSunShadowVehicleGeometry98(int casterVao)
    {
        GL.BindVertexArray(casterVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        // Untextured triangle meshes may have no UV attribute. Keep the
        // auxiliary VAO bound to this mesh's buffer even when UV is unused.
        GL.VertexAttribPointer(3, 2, VertexAttribPointerType.Float, false, _stride, 0);
        foreach (var attribute in _layout!)
        {
            if (attribute.Location is not (0 or 3)) continue;
            GL.EnableVertexAttribArray(attribute.Location);
            GL.VertexAttribPointer(attribute.Location, attribute.Size, VertexAttribPointerType.Float, false,
                _stride, attribute.OffsetFloats * sizeof(float));
        }
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
    }

    internal PoseView? CreatePoseView(int matrices,int byteOffset)
    {
        if(_verticesEdited||_layout is null||Mode!=PrimitiveType.Triangles||_vao==0||_layout.Any(a=>a.Location is >=4 and <=7))return null;
        var view=new PoseView(this,matrices,byteOffset);(_poseViews??=[]).Add(view);return view;
    }
    internal sealed class PoseView:IDisposable
    {
        private int _vao;private readonly Mesh _owner;
        internal bool Live=>_vao!=0;
        internal PoseView(Mesh mesh,int matrices,int offset)
        {
            _owner=mesh;_vao=GL.GenVertexArray();GL.BindVertexArray(_vao);GL.BindBuffer(BufferTarget.ArrayBuffer,mesh._vbo);
            foreach(var a in mesh._layout!)
            {GL.EnableVertexAttribArray(a.Location);GL.VertexAttribPointer(a.Location,a.Size,VertexAttribPointerType.Float,false,mesh._stride,a.OffsetFloats*4);}
            GL.BindBuffer(BufferTarget.ElementArrayBuffer,mesh._ebo);GL.BindBuffer(BufferTarget.ArrayBuffer,matrices);
            for(int i=0;i<4;i++){GL.EnableVertexAttribArray(4+i);GL.VertexAttribPointer(4+i,4,VertexAttribPointerType.Float,false,64,offset+i*16);GL.VertexAttribDivisor(4+i,1);}
            GL.BindVertexArray(0);
        }
        internal void DrawInstances(int count)
        {GL.BindVertexArray(_vao);GL.DrawElementsInstanced(_owner.Mode,_owner.IndexCount,DrawElementsType.UnsignedInt,IntPtr.Zero,count);}
        internal void Draw(int command,int offset)
        {GL.BindVertexArray(_vao);GL.BindBuffer(BufferTarget.DrawIndirectBuffer,command);GpuComputeDispatch.DrawIndirect(offset);GL.BindBuffer(BufferTarget.DrawIndirectBuffer,0);}
        public void Dispose(){if(_vao!=0)GL.DeleteVertexArray(_vao);_vao=0;_owner._poseViews?.Remove(this);}
    }
}

/// <summary>
/// Mesh whose draw is instanced by a per-instance model matrix stream
/// (attributes 4..7, one mat4 per instance). Callers fill Scratch and call
/// Upload, then Draw with a count.
/// </summary>
public sealed class InstancedMesh : IDisposable
{
    private int _vao;
    private int _vbo;
    private int _ebo;
    private int _instanceVbo;
    private readonly int _floatsPerVertexSun98;
    private readonly bool _sunShadowTangents98;

    public int IndexCount { get; }
    public int VertexCount { get; }
    public int Capacity { get; }
    public Matrix4[] Scratch { get; }
    private Action? _deferredSceneryUpload97f11;
    internal bool DeferredScenery97f11 { get; }
    internal bool SceneryUploadPending97f11 => _deferredSceneryUpload97f11 is not null;
    internal int InstanceBuffer
    {
        get { EnsureSceneryUpload97f11(); return _instanceVbo; }
    }

    internal void EnsureSceneryUpload97f11()
    {
        if (_deferredSceneryUpload97f11 is not { } upload) return;
        upload();
        _deferredSceneryUpload97f11 = null;
    }

    public InstancedMesh(float[] interleaved, uint[] indices, int floatsPerVertex,
        int capacity, bool deferSceneryUpload97f11 = false)
        : this(interleaved, indices, floatsPerVertex, capacity, deferSceneryUpload97f11, false) { }

    internal static InstancedMesh CreateExternalSpline98(float[] vertices, uint[] indices, int count, bool hasTangents)
        => new(vertices, indices, hasTangents ? 11 : 8, count, true, hasTangents);

    internal static InstancedMesh CreateBumpScenery98(float[] vertices, uint[] indices, int count, bool stream)
        => new(vertices, indices, 11, count, stream, true, sunShadowTangents98: true);

    private InstancedMesh(float[] interleaved, uint[] indices, int floatsPerVertex,
        int capacity, bool deferSceneryUpload97f11, bool tangentLayout98, bool sunShadowTangents98 = false)
    {
        Capacity = capacity;
        _floatsPerVertexSun98 = floatsPerVertex;
        _sunShadowTangents98 = sunShadowTangents98;
        DeferredScenery97f11 = deferSceneryUpload97f11;
        Scratch = new Matrix4[capacity];
        IndexCount = indices.Length;
        VertexCount = interleaved.Length / floatsPerVertex;

        void UploadGeometry()
        {
        _vao = GL.GenVertexArray();
        _vbo = GL.GenBuffer();
        _ebo = GL.GenBuffer();
        _instanceVbo = GL.GenBuffer();

        int stride = floatsPerVertex * sizeof(float);
        GL.BindVertexArray(_vao);

        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, interleaved.Length * sizeof(float),
            interleaved, BufferUsageHint.StaticDraw);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
        if (floatsPerVertex >= 6)
        {
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
        }
        if (floatsPerVertex == 8 || tangentLayout98)
        {
            GL.EnableVertexAttribArray(3);
            GL.VertexAttribPointer(3, 2, VertexAttribPointerType.Float, false, stride, 6 * sizeof(float));
        }
        if (tangentLayout98)
        {
            GL.EnableVertexAttribArray(9);
            GL.VertexAttribPointer(9, 3, VertexAttribPointerType.Float, false, stride, 8 * sizeof(float));
        }

        GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint),
            indices, BufferUsageHint.StaticDraw);

        GL.BindBuffer(BufferTarget.ArrayBuffer, _instanceVbo);
        int matrixBytes = capacity * 16 * sizeof(float);
        GL.BufferData(BufferTarget.ArrayBuffer, matrixBytes, IntPtr.Zero,
            BufferUsageHint.DynamicDraw);
        for (int i = 0; i < 4; i++)
        {
            int loc = 4 + i;
            GL.EnableVertexAttribArray(loc);
            GL.VertexAttribPointer(loc, 4, VertexAttribPointerType.Float, false,
                16 * sizeof(float), i * 4 * sizeof(float));
            GL.VertexAttribDivisor(loc, 1);
        }

        GL.BindVertexArray(0);
        }
        if (DeferredScenery97f11) _deferredSceneryUpload97f11 = UploadGeometry;
        else GpuUploadQueue.Run(UploadGeometry);
    }

    internal bool SunShadowResident98 => _vao != 0 && SunShadowLayout98 && !SceneryUploadPending97f11;
    internal bool SunShadowLayout98 => _floatsPerVertexSun98 == 8 || _sunShadowTangents98;

    internal void BindSunShadowGeometry98(int casterVao)
    {
        // The depth pass has its own matrix stream. Reuse the source geometry
        // without changing the camera VAO, its uploaded matrices, or caches.
        GL.BindVertexArray(casterVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer,_vbo);
        int stride = _floatsPerVertexSun98 * sizeof(float);
        GL.EnableVertexAttribArray(3);
        GL.VertexAttribPointer(0,3,VertexAttribPointerType.Float,false,stride,0);
        GL.VertexAttribPointer(3,2,VertexAttribPointerType.Float,false,stride,6*sizeof(float));
        GL.BindBuffer(BufferTarget.ElementArrayBuffer,_ebo);
    }

    public void Upload(int count)
    {
        if (count <= 0)
            return;
        EnsureSceneryUpload97f11();
        GL.BindBuffer(BufferTarget.ArrayBuffer, _instanceVbo);
        GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero,
            count * 16 * sizeof(float), Scratch);
    }

    public void Draw(int count) => Draw(count, PrimitiveType.Triangles);

    internal void Draw(int count, PrimitiveType primitive)
    {
        if (count <= 0)
            return;
        GL.BindVertexArray(_vao);
        GL.DrawElementsInstanced(primitive, IndexCount,
            DrawElementsType.UnsignedInt, IntPtr.Zero, count);
    }

    internal void DrawIndirect(int commandBuffer)
    {
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.DrawIndirectBuffer,commandBuffer);
        GpuComputeDispatch.DrawIndirect();
        GL.BindBuffer(BufferTarget.DrawIndirectBuffer,0);
    }

    public void Dispose()
    {
        _deferredSceneryUpload97f11 = null;
        GL.DeleteBuffer(_vbo);
        GL.DeleteBuffer(_ebo);
        GL.DeleteBuffer(_instanceVbo);
        GL.DeleteVertexArray(_vao);
    }
}
