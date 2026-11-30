using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Cold bounds over contiguous original triangles. No tessellation,
/// vertex/height/material change, LOD reduction or triangle reordering.</summary>
internal sealed class TerrainDrawChunks
{
    internal const int IndicesPerChunk=192;
    [StructLayout(LayoutKind.Sequential)]
    internal struct Bounds {public Vector4 Min,Max;}
    internal readonly Bounds[] Boxes;
    internal readonly int IndexCount;
    private TerrainDrawChunks(Bounds[] boxes,int count){Boxes=boxes;IndexCount=count;}
    internal static TerrainDrawChunks Create(float[] vertices,uint[] indices,int stride)
    {
        if(stride<3||vertices.Length%stride!=0||indices.Length%3!=0)throw new ArgumentException("Terrain triangle stream is malformed.");
        var boxes=new Bounds[(indices.Length+IndicesPerChunk-1)/IndicesPerChunk];
        for(int chunk=0;chunk<boxes.Length;chunk++)
        {
            Vector3 min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
            int end=Math.Min(indices.Length,(chunk+1)*IndicesPerChunk);
            for(int i=chunk*IndicesPerChunk;i<end;i++)
            {
                int offset=checked((int)indices[i]*stride);
                if(offset>vertices.Length-stride)throw new ArgumentException("Terrain index exceeds its uploaded vertices.");
                Vector3 p=new(vertices[offset],vertices[offset+1],vertices[offset+2]);
                min=Vector3.ComponentMin(min,p);max=Vector3.ComponentMax(max,p);
            }
            boxes[chunk]=new(){Min=new(min,0),Max=new(max,0)};
        }
        return new(boxes,indices.Length);
    }
}

/// <summary>GPU chunk visibility and stable original-index compaction. All
/// per-frame numerical culling/output stays on GPU; no index/count readback.</summary>
internal sealed class GpuTerrainVisibility : IDisposable
{
    internal static bool Enabled=>GpuAccelerationPolicy.Enabled("TRAINZLAB_GPU_TERRAIN");
    private int _classify,_scatter,_offsets,_work,_output,_command;
    private readonly int _offsetCounts,_offsetGroups;
    private readonly int _count,_indices,_source;
    private readonly int _planesLocation;
    private readonly Vector4[] _planes=new Vector4[6];
    private GpuTerrainVisibility(Mesh mesh,TerrainDrawChunks chunks)
    {
        _count=chunks.Boxes.Length;_indices=chunks.IndexCount;_source=mesh.SourceIndexBuffer;
        try
        {
            _classify=GpuInstanceVisibility.CompileKernel(ClassifySource);
            _scatter=GpuInstanceVisibility.CompileKernel(ScatterSource);
            _offsets=GpuInstanceVisibility.CompileKernel(GpuGroupOffsets.Source);
            _offsetCounts=GL.GetUniformLocation(_offsets,"uCountsStart");
            _offsetGroups=GL.GetUniformLocation(_offsets,"uGroups");
            _planesLocation=GL.GetUniformLocation(_classify,"uPlanes[0]");
            _work=GL.GenBuffer();_output=GL.GenBuffer();_command=GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer,_work);
            GL.BufferData(BufferTarget.ShaderStorageBuffer,checked((9*_count+2*((_count+127)/128))*4),IntPtr.Zero,BufferUsageHint.StaticDraw);
            GL.BufferSubData(BufferTarget.ShaderStorageBuffer,IntPtr.Zero,checked(_count*32),chunks.Boxes);
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer,_output);
            GL.BufferData(BufferTarget.ShaderStorageBuffer,checked(_indices*4),IntPtr.Zero,BufferUsageHint.DynamicDraw);
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer,_command);
            GL.BufferData(BufferTarget.ShaderStorageBuffer,20,IntPtr.Zero,BufferUsageHint.DynamicDraw);
            GL.UseProgram(_classify);GL.Uniform1(GL.GetUniformLocation(_classify,"uCount"),_count);
            GL.UseProgram(_scatter);GL.Uniform1(GL.GetUniformLocation(_scatter,"uCount"),_count);
            GL.Uniform1(GL.GetUniformLocation(_scatter,"uIndices"),_indices);
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer,0);
        }
        catch{Dispose();throw;}
    }
    internal static GpuTerrainVisibility? TryCreate(Mesh mesh,out string status)
    {
        status="CPU terrain draw fallback.";
        if(mesh.TerrainChunks is not {} chunks||chunks.Boxes.Length==0||chunks.Boxes.Length>65535||mesh.SourceIndexBuffer==0)return null;
        GL.GetInteger(GetPName.MajorVersion,out int major);GL.GetInteger(GetPName.MinorVersion,out int minor);
#if TRAINZLAB_ANDROID
        if(major<3||major==3&&minor<1)return null;
#else
        if(major<4||major==4&&minor<3)return null;
#endif
        GL.GetInteger((GetPName)0x90DB,out int blocks);GL.GetInteger((GetPName)0x90DE,out int bytes);
        if(blocks<4||(long)chunks.IndexCount*4>bytes||(long)chunks.Boxes.Length*40>bytes)return null;
        try{var result=new GpuTerrainVisibility(mesh,chunks);status="GPU terrain chunk/index preparation available.";return result;}
        catch(Exception e) when(e is NotSupportedException or InvalidOperationException)
        {status="CPU terrain fallback: "+e.Message;return null;}
    }
    internal void Prepare(Frustum frustum)
    {
        GpuComputeDispatch.Barrier(MemoryBarrierFlags.ShaderStorageBarrierBit);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,0,_source);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,1,_work);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,2,_output);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,3,_command);
        frustum.CopyPlanes(_planes);GL.UseProgram(_classify);
        for(int i=0;i<6;i++)GL.Uniform4(_planesLocation+i,_planes[i]);
        GpuComputeDispatch.Dispatch((_count+127)/128);
        GpuComputeDispatch.Barrier(MemoryBarrierFlags.ShaderStorageBarrierBit);
        int groups=(_count+127)/128;
        if(groups>GpuGroupOffsets.TerrainThreshold)
        {
            GL.UseProgram(_offsets);GL.Uniform1(_offsetCounts,9*_count);GL.Uniform1(_offsetGroups,groups);
            GpuComputeDispatch.Dispatch(1);GpuComputeDispatch.Barrier(MemoryBarrierFlags.ShaderStorageBarrierBit);
        }
        GL.UseProgram(_scatter);GpuComputeDispatch.Dispatch(_count);
        GpuComputeDispatch.Barrier(MemoryBarrierFlags.ElementArrayBarrierBit|MemoryBarrierFlags.CommandBarrierBit|MemoryBarrierFlags.ShaderStorageBarrierBit);
        for(int i=0;i<4;i++)GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,i,0);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer,0);
    }
    internal int OutputIndices=>_output;
    internal int Command=>_command;
    public void Dispose()
    {
        if(_classify!=0)GL.DeleteProgram(_classify);if(_scatter!=0)GL.DeleteProgram(_scatter);if(_offsets!=0)GL.DeleteProgram(_offsets);
        if(_work!=0)GL.DeleteBuffer(_work);if(_output!=0)GL.DeleteBuffer(_output);if(_command!=0)GL.DeleteBuffer(_command);
        _classify=_scatter=_offsets=_work=_output=_command=0;
    }
    private const string ClassifySource="""
        layout(local_size_x=128) in;
        layout(std430,binding=1) buffer Work { uint data[]; };
        uniform int uCount;uniform vec4 uPlanes[6];
        shared uint scan[128];
        bool visible(uint i) {
            vec3 lo=vec3(uintBitsToFloat(data[i*8u]),uintBitsToFloat(data[i*8u+1u]),uintBitsToFloat(data[i*8u+2u]));
            vec3 hi=vec3(uintBitsToFloat(data[i*8u+4u]),uintBitsToFloat(data[i*8u+5u]),uintBitsToFloat(data[i*8u+6u]));
            if(any(isnan(lo))||any(isnan(hi))||any(isinf(lo))||any(isinf(hi))) return true;
            for(int p=0;p<6;p++) {
                vec4 plane=uPlanes[p];vec3 v=vec3(plane.x>=0.0?hi.x:lo.x,plane.y>=0.0?hi.y:lo.y,plane.z>=0.0?hi.z:lo.z);
        #ifdef GL_ES
                float d=plane.x*v.x+plane.y*v.y+plane.z*v.z+plane.w;
                float t=(abs(plane.x*v.x)+abs(plane.y*v.y)+abs(plane.z*v.z)+abs(plane.w))*0.000001;
                if(!(d>=-t))return false;
        #else
                precise float d=plane.x*v.x+plane.y*v.y+plane.z*v.z+plane.w;
                if(!(d>=0.0))return false;
        #endif
            }
            return true;
        }
        void main(){
            uint lane=gl_LocalInvocationID.x,i=gl_GlobalInvocationID.x,alive=0u;
            if(i<uint(uCount))alive=visible(i)?1u:0u;
            scan[lane]=alive;barrier();
            for(uint step=1u;step<128u;step*=2u){uint addend=lane>=step?scan[lane-step]:0u;barrier();scan[lane]+=addend;barrier();}
            if(i<uint(uCount))data[8u*uint(uCount)+i]=(alive<<31u)|(scan[lane]-alive);
            if(lane==127u)data[9u*uint(uCount)+gl_WorkGroupID.x]=scan[lane];
        }
        """;
    private static readonly string ScatterSource=GpuGroupOffsets.Define(GpuGroupOffsets.TerrainThreshold)+"""
        layout(local_size_x=128) in;
        layout(std430,binding=0) readonly buffer Source { uint indices[]; };
        layout(std430,binding=1) readonly buffer Work { uint data[]; };
        layout(std430,binding=2) writeonly buffer Output { uint compacted[]; };
        layout(std430,binding=3) writeonly buffer Command { uint args[5]; };
        uniform int uCount,uIndices;
        shared uint outputStart,alive;
        void main(){
            uint chunk=gl_WorkGroupID.x,lane=gl_LocalInvocationID.x;
            if(lane==0u){
                uint rank=data[8u*uint(uCount)+chunk],before=0u;
                uint groups=(uint(uCount)+127u)/128u;
                if(groups>GROUP_OFFSET_THRESHOLD)before=data[9u*uint(uCount)+groups+chunk/128u];
                else for(uint g=0u;g<chunk/128u;g++)before+=data[9u*uint(uCount)+g];
                alive=rank>>31u;outputStart=(before+(rank&0x7fffffffu))*192u;
                if(chunk==uint(uCount)-1u){
                    uint total=before+data[9u*uint(uCount)+chunk/128u];
                    args[0]=total*192u-(alive!=0u?uint(uCount)*192u-uint(uIndices):0u);
                    args[1]=1u;args[2]=0u;args[3]=0u;args[4]=0u;
                }
            }
            barrier();
            if(alive!=0u)for(uint j=lane;j<192u&&chunk*192u+j<uint(uIndices);j+=128u)
                compacted[outputStart+j]=indices[chunk*192u+j];
        }
        """;
}
