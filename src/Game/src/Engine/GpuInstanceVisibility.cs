using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Stable GPU AABB compaction into the mesh's existing instance stream.
/// Four storage bindings fit the GLES3.1 minimum. Results feed an indirect draw;
/// the production path never maps, queries or reads a GPU result on the CPU.</summary>
internal sealed class GpuInstanceVisibility : IDisposable
{
    internal const int GroupSize=128;
    internal const int MinimumBatch=256;
    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public Matrix4 Model;
        public Vector4 Min,Max;
    }
    private int _classify,_scatter,_offsets,_input,_work,_command;
    private int _capacity;
    private Input[] _scratch=[];
    private int _uploadedCount=-1;
    private readonly int _maxCount;
    private readonly int _classifyCount,_classifyPlanes,_scatterCount,_scatterIndices;
    private readonly int _offsetCounts,_offsetGroups;
    private readonly Vector4[] _planes=new Vector4[6];

    private GpuInstanceVisibility(int maximumBlockBytes)
    {
        // This also bounds dispatch X below the required GL4.3/ES3.1 minimum.
        _maxCount=Math.Min(maximumBlockBytes/96,1<<20);
        try
        {
            if(Marshal.SizeOf<Input>()!=96)throw new NotSupportedException("Unexpected GPU instance layout.");
            _classify=CompileKernel(ClassifySource);_scatter=CompileKernel(ScatterSource);
            _offsets=CompileKernel(GpuGroupOffsets.Source);
            _offsetCounts=GL.GetUniformLocation(_offsets,"uCountsStart");
            _offsetGroups=GL.GetUniformLocation(_offsets,"uGroups");
            _classifyCount=GL.GetUniformLocation(_classify,"uCount");
            _classifyPlanes=GL.GetUniformLocation(_classify,"uPlanes[0]");
            _scatterCount=GL.GetUniformLocation(_scatter,"uCount");
            _scatterIndices=GL.GetUniformLocation(_scatter,"uIndices");
            _input=GL.GenBuffer();_work=GL.GenBuffer();_command=GL.GenBuffer();
            GL.BindBuffer(BufferTarget.DrawIndirectBuffer,_command);
            GL.BufferData(BufferTarget.DrawIndirectBuffer,5*sizeof(uint),IntPtr.Zero,BufferUsageHint.DynamicDraw);
            GL.BindBuffer(BufferTarget.DrawIndirectBuffer,0);
        }
        catch{Dispose();throw;}
    }

    internal static GpuInstanceVisibility? TryCreate(out string status)
    {
        GL.GetInteger(GetPName.MajorVersion,out int major);GL.GetInteger(GetPName.MinorVersion,out int minor);
#if TRAINZLAB_ANDROID
        bool version=major>3||major==3&&minor>=1;
#else
        bool version=major>4||major==4&&minor>=3;
#endif
        if(!version){status="CPU fallback: compute context unavailable.";return null;}
        GL.GetInteger((GetPName)0x90DB,out int blocks); // MAX_COMPUTE_SHADER_STORAGE_BLOCKS
        GL.GetInteger((GetPName)0x90DE,out int bytes); // MAX_SHADER_STORAGE_BLOCK_SIZE
        if(blocks<4||bytes<96*MinimumBatch){status="CPU fallback: insufficient compute storage.";return null;}
        try{var result=new GpuInstanceVisibility(bytes);status="GPU stable visibility/indirect draw available.";return result;}
        catch(Exception e) when(e is NotSupportedException or InvalidOperationException)
        {status="CPU fallback: "+e.Message;return null;}
    }

    /// <summary>Uploads CURRENT public mutable arrays, never a presumed-static
    /// placement cache. Changes program and owns SSBO bindings0..3 during this call.
    /// Caller must restore its raster program before setting material uniforms.</summary>
    internal bool Prepare(Matrix4[] models,Vector3[] min,Vector3[] max,int outputBuffer,int indexCount,Frustum frustum)
    {
        int count=models.Length;
        if(count==0||count>_maxCount)return false;
        if(min.Length!=count||max.Length!=count)throw new ArgumentException("Instance bounds and matrices differ.");
        if(outputBuffer==0||_command==0)throw new InvalidOperationException("GPU instance resources are not live.");
        if(count>_capacity)
        {
            _capacity=Math.Min(_maxCount,Math.Max(count,Math.Max(256,_capacity*2)));
            _scratch=new Input[_capacity];
            _uploadedCount=-1;
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer,_work);
            GL.BufferData(BufferTarget.ShaderStorageBuffer,(_capacity+2*((_capacity+GroupSize-1)/GroupSize))*sizeof(uint),IntPtr.Zero,BufferUsageHint.DynamicDraw);
        }
        bool inputDirty=_uploadedCount!=count;
        for(int i=0;i<count;i++)
        {
            Input next=new(){Model=models[i],Min=new(min[i],0),Max=new(max[i],0)};
            // Arrays remain public/mutable: reread every value on EVERY call.
            // Only an exact byte match may reuse the readonly GPU input store.
            if(!inputDirty&&!MemoryMarshal.AsBytes(_scratch.AsSpan(i,1)).SequenceEqual(
                MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref next,1))))inputDirty=true;
            _scratch[i]=next;
        }
        int groups=(count+GroupSize-1)/GroupSize;
        if(inputDirty)_uploadedCount=-1; // A failed GL operation must not validate new scratch bytes.
        // Complete earlier indirect reads before reusing the command/work stores.
        GpuComputeDispatch.Barrier(MemoryBarrierFlags.ShaderStorageBarrierBit);
        if(inputDirty)
        {
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer,_input);
            GL.BufferData(BufferTarget.ShaderStorageBuffer,count*96,IntPtr.Zero,BufferUsageHint.StreamDraw);
            GL.BufferSubData(BufferTarget.ShaderStorageBuffer,IntPtr.Zero,count*96,_scratch);
            _uploadedCount=count;
        }
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,0,_input);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,1,_work);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,2,outputBuffer);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,3,_command);
        frustum.CopyPlanes(_planes);
        GL.UseProgram(_classify);GL.Uniform1(_classifyCount,count);
        for(int i=0;i<6;i++)GL.Uniform4(_classifyPlanes+i,_planes[i]);
        GpuComputeDispatch.Dispatch(groups);
        GpuComputeDispatch.Barrier(MemoryBarrierFlags.ShaderStorageBarrierBit);
        if(groups>GpuGroupOffsets.SceneryThreshold)
        {
            GL.UseProgram(_offsets);GL.Uniform1(_offsetCounts,count);GL.Uniform1(_offsetGroups,groups);
            GpuComputeDispatch.Dispatch(1);GpuComputeDispatch.Barrier(MemoryBarrierFlags.ShaderStorageBarrierBit);
        }
        GL.UseProgram(_scatter);GL.Uniform1(_scatterCount,count);GL.Uniform1(_scatterIndices,indexCount);
        GpuComputeDispatch.Dispatch(groups);
        GpuComputeDispatch.Barrier(MemoryBarrierFlags.VertexAttribArrayBarrierBit|MemoryBarrierFlags.CommandBarrierBit|MemoryBarrierFlags.ShaderStorageBarrierBit);
        for(int i=0;i<4;i++)GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,i,0);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer,0);
        return true;
    }

    internal int CommandBuffer=>_command;

    internal static int CompileKernel(string body)
    {
        int shader=GpuComputeDispatch.CreateShader(),program=0;
        try
        {
#if TRAINZLAB_ANDROID
            string source="#version 310 es\nprecision highp float;\nprecision highp int;\n"+body;
#else
            string source="#version 430 core\n"+body;
#endif
            GL.ShaderSource(shader,source);GL.CompileShader(shader);
            GL.GetShader(shader,ShaderParameter.CompileStatus,out int compiled);
            if(compiled==0)throw new NotSupportedException("Visibility compute compilation: "+GL.GetShaderInfoLog(shader));
            program=GL.CreateProgram();GL.AttachShader(program,shader);GL.LinkProgram(program);
            GL.GetProgram(program,GetProgramParameterName.LinkStatus,out int linked);
            if(linked==0)throw new NotSupportedException("Visibility compute link: "+GL.GetProgramInfoLog(program));
            int result=program;program=0;return result;
        }
        finally{GL.DeleteShader(shader);if(program!=0)GL.DeleteProgram(program);}
    }

    public void Dispose()
    {
        if(_classify!=0)GL.DeleteProgram(_classify);if(_scatter!=0)GL.DeleteProgram(_scatter);if(_offsets!=0)GL.DeleteProgram(_offsets);
        if(_input!=0)GL.DeleteBuffer(_input);if(_work!=0)GL.DeleteBuffer(_work);if(_command!=0)GL.DeleteBuffer(_command);
        _classify=_scatter=_offsets=_input=_work=_command=0;_scratch=[];_capacity=0;_uploadedCount=-1;
    }

    private const string ClassifySource="""
        layout(local_size_x=128) in;
        struct Instance { mat4 model; vec4 lo; vec4 hi; };
        layout(std430,binding=0) readonly buffer Inputs { Instance items[]; };
        layout(std430,binding=1) buffer Work { uint ranks[]; };
        uniform int uCount;
        uniform vec4 uPlanes[6];
        shared uint scan[128];
        bool visible(uint i) {
            for(int p=0;p<6;p++) {
                vec4 plane=uPlanes[p];
                vec3 corner=vec3(plane.x>=0.0?items[i].hi.x:items[i].lo.x,
                    plane.y>=0.0?items[i].hi.y:items[i].lo.y,
                    plane.z>=0.0?items[i].hi.z:items[i].lo.z);
        #ifdef GL_ES
                // ES3.1 has no core precise qualifier. Keep rounding-boundary
                // boxes conservatively; raster clipping still rejects outside
                // triangles. Never turn a CPU-visible boundary into a hole.
                float d=plane.x*corner.x+plane.y*corner.y+plane.z*corner.z+plane.w;
                float tolerance=(abs(plane.x*corner.x)+abs(plane.y*corner.y)+
                    abs(plane.z*corner.z)+abs(plane.w))*0.000001;
                if(!(d>=-tolerance)) return false;
        #else
                precise float d=plane.x*corner.x+plane.y*corner.y+plane.z*corner.z+plane.w;
                if(!(d>=0.0)) return false;
        #endif
            }
            return true;
        }
        void main() {
            uint lane=gl_LocalInvocationID.x,i=gl_GlobalInvocationID.x;
            uint alive=0u;
            if(i<uint(uCount)) alive=visible(i)?1u:0u;
            scan[lane]=alive;barrier();
            for(uint step=1u;step<128u;step*=2u) {
                uint addend=lane>=step?scan[lane-step]:0u;
                barrier();scan[lane]+=addend;barrier();
            }
            if(i<uint(uCount)) ranks[i]=(alive<<31u)|(scan[lane]-alive);
            if(lane==127u) ranks[uint(uCount)+gl_WorkGroupID.x]=scan[lane];
        }
        """;
    private static readonly string ScatterSource=GpuGroupOffsets.Define(GpuGroupOffsets.SceneryThreshold)+"""
        layout(local_size_x=128) in;
        struct Instance { mat4 model; vec4 lo; vec4 hi; };
        layout(std430,binding=0) readonly buffer Inputs { Instance items[]; };
        layout(std430,binding=1) readonly buffer Work { uint ranks[]; };
        layout(std430,binding=2) writeonly buffer Output { mat4 models[]; };
        layout(std430,binding=3) writeonly buffer Command { uint args[5]; };
        uniform int uCount,uIndices;
        shared uint offset;
        void main() {
            uint group=gl_WorkGroupID.x,i=gl_GlobalInvocationID.x;
            if(gl_LocalInvocationID.x==0u) {
                uint before=0u;
                if(gl_NumWorkGroups.x>GROUP_OFFSET_THRESHOLD)before=ranks[uint(uCount)+gl_NumWorkGroups.x+group];
                else for(uint g=0u;g<group;g++)before+=ranks[uint(uCount)+g];
                offset=before;
                if(group==gl_NumWorkGroups.x-1u) {
                    args[0]=uint(uIndices);args[1]=before+ranks[uint(uCount)+group];
                    args[2]=0u;args[3]=0u;args[4]=0u;
                }
            }
            barrier();
            if(i<uint(uCount)) {
                uint rank=ranks[i];
                if((rank&0x80000000u)!=0u) models[offset+(rank&0x7fffffffu)]=items[i].model;
            }
        }
        """;
}

/// <summary>Explicit compute additions, not guessed desktop forwarding. Android
/// calls the real ES3.1 bindings with the existing context/generation guard.</summary>
internal static class GpuComputeDispatch
{
    internal static int CreateShader()
    {
#if TRAINZLAB_ANDROID
        Android.GlesGateway.RequireCurrent();
        return OpenTK.Graphics.ES30.GL.CreateShader((OpenTK.Graphics.ES30.ShaderType)0x91B9);
#else
        return GL.CreateShader(ShaderType.ComputeShader);
#endif
    }
    internal static void Dispatch(int groups)
    {
#if TRAINZLAB_ANDROID
        Android.GlesGateway.RequireCurrent();OpenTK.Graphics.ES30.GL.DispatchCompute(groups,1,1);
#else
        GL.DispatchCompute(groups,1,1);
#endif
    }
    internal static void Barrier(MemoryBarrierFlags flags)
    {
#if TRAINZLAB_ANDROID
        Android.GlesGateway.RequireCurrent();OpenTK.Graphics.ES30.GL.MemoryBarrier((OpenTK.Graphics.ES30.MemoryBarrierMask)(int)flags);
#else
        GL.MemoryBarrier(flags);
#endif
    }
    internal static void DrawIndirect(int byteOffset=0)
    {
#if TRAINZLAB_ANDROID
        Android.GlesGateway.RequireCurrent();OpenTK.Graphics.ES30.GL.DrawElementsIndirect(OpenTK.Graphics.ES30.PrimitiveType.Triangles,OpenTK.Graphics.ES30.DrawElementsType.UnsignedInt,(nint)byteOffset);
#else
        GL.DrawElementsIndirect(PrimitiveType.Triangles,DrawElementsType.UnsignedInt,(nint)byteOffset);
#endif
    }
}
