using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>One dispatch composes opaque visual bone/slot-to-actor matrices,
/// tests their bounds and writes stable instance streams/indirect commands.
/// Native clocks, interpolation, events, physics and exact CPU queries stay CPU.</summary>
internal sealed class GpuVisualPoseBatch:IDisposable
{
    internal static bool Enabled=>GpuAccelerationPolicy.Enabled("TRAINZLAB_GPU_POSES");
    private static readonly bool TrainInstancing931=Environment.GetEnvironmentVariable("TRAINZLAB_TRAIN_INSTANCING")!="0";
    [StructLayout(LayoutKind.Sequential)]private struct Input{public Matrix4 Local,Parent;public Vector4 Min,Max;}
    private sealed class Entry(int index,Mesh.PoseView view)
    {
        internal readonly int Index=index;internal readonly Mesh.PoseView View=view;internal long Stamp;
        internal VisualPosePublication? LastPose;internal long LastRevision931;internal int LastInputStart=-1;
    }
    private readonly Dictionary<ConsistDraw,Entry> _entries=[];
    private readonly Dictionary<ConsistDraw,VisualPosePublication> _rigid930=[];
    internal bool TryGetRigid930(ConsistDraw draw,out Matrix4 model)
    {
        if(_rigid930.TryGetValue(draw,out var pose)){model=pose.Local[0]*pose.Parent;return true;}
        model=default;return false;
    }
    private Input[] _inputs=[];private Vector4i[] _batches=[];
    private readonly Vector4[] _planes=new Vector4[6];
    private int _program,_input,_metadata,_output,_commands,_capacity,_inputCount,_batchCount;
    private readonly int _maximumBytes,_maximumEntries,_planesLocation;
    private long _stamp;private WeakReference<Scene>? _scene;
    private bool _inputDirty,_metadataDirty;
    private int _lastBatchCount;
    internal int OutputBuffer=>_output;
    internal int CommandBuffer=>_commands;
    private GpuVisualPoseBatch(int maximumBytes)
    {
        _maximumBytes=maximumBytes;_maximumEntries=Math.Min(8192,maximumBytes/(128*64));
        try
        {
            if(Marshal.SizeOf<Input>()!=160)throw new NotSupportedException("Unexpected visual pose input layout.");
            _program=GpuInstanceVisibility.CompileKernel(Source);_planesLocation=GL.GetUniformLocation(_program,"uPlanes[0]");
            _input=GL.GenBuffer();_metadata=GL.GenBuffer();_output=GL.GenBuffer();_commands=GL.GenBuffer();
        }
        catch{Dispose();throw;}
    }
    internal static GpuVisualPoseBatch? TryCreate(out string status)
    {
        GL.GetInteger(GetPName.MajorVersion,out int major);GL.GetInteger(GetPName.MinorVersion,out int minor);
#if TRAINZLAB_ANDROID
        bool version=major>3||major==3&&minor>=1;
#else
        bool version=major>4||major==4&&minor>=3;
#endif
        status="CPU visual pose fallback.";if(!version)return null;
        GL.GetInteger((GetPName)0x90DB,out int blocks);GL.GetInteger((GetPName)0x90DE,out int bytes);
        if(blocks<4||bytes<8192)return null;
        try{var result=new GpuVisualPoseBatch(bytes);status="GPU visual pose composition available.";return result;}
        catch(Exception e) when(e is NotSupportedException or InvalidOperationException){status="CPU pose fallback: "+e.Message;return null;}
    }
    internal void BeginFrame(Scene scene)
    {
        Scene? previous=null;_scene?.TryGetTarget(out previous);
        if(!ReferenceEquals(previous,scene))
        {
            previous?.SetGpuPoseConsumer(false);foreach(var e in _entries.Values)e.View.Dispose();_entries.Clear();_scene=new(scene);
        }
        _rigid930.Clear();
        _stamp++;_inputCount=_batchCount=0;_inputDirty=_metadataDirty=false;
    }
    internal void Add(ConsistDraw draw,VisualPosePublication pose)
    {
        int count=pose.Local.Count;
        if(count==1&&TrainInstancing931)
        {_rigid930[draw]=pose;return;}if(count<1||count>128||(_inputCount+(long)count)*160>_maximumBytes)return;
        if(!_entries.TryGetValue(draw,out var entry))
        {
            if(_entries.Count>=_maximumEntries)return;
            var view=draw.Mesh.CreatePoseView(_output,_entries.Count*128*64);if(view is null)return;
            entry=new(_entries.Count,view);_entries.Add(draw,entry);
        }
        if(!entry.View.Live)return;
        if(_inputs.Length<_inputCount+count)Array.Resize(ref _inputs,Math.Max(_inputCount+count,Math.Max(128,_inputs.Length*2)));
        if(_batches.Length<=_batchCount)Array.Resize(ref _batches,Math.Max(32,_batches.Length*2));
        var metadata=new Vector4i(_inputCount,count,entry.Index*128,draw.Mesh.IndexCount);
        if(_batches[_batchCount]!=metadata){_batches[_batchCount]=metadata;_metadataDirty=true;}
        _batchCount++;
        // Publications own immutable local data and a captured actor matrix.
        // Unchanged snapshots/order need neither CPU repacking nor GPU uploads;
        // visibility still dispatches for every current camera/frustum.
        if(entry.Stamp!=_stamp-1||!ReferenceEquals(entry.LastPose,pose)||entry.LastRevision931!=pose.Revision931||entry.LastInputStart!=_inputCount)
        {
            for(int i=0;i<count;i++)_inputs[_inputCount+i]=new(){Local=pose.Local[i],Parent=pose.Parent,Min=new(pose.Min,0),Max=new(pose.Max,0)};
            _inputDirty=true;entry.LastPose=pose;entry.LastRevision931=pose.Revision931;entry.LastInputStart=_inputCount;
        }
        _inputCount+=count;
        entry.Stamp=_stamp;
    }
    internal void Dispatch(Frustum frustum)
    {
        if(_batchCount==0)return;
        GpuComputeDispatch.Barrier(MemoryBarrierFlags.ShaderStorageBarrierBit);
        if(_capacity<_entries.Count)
        {
            _capacity=Math.Min(_maximumEntries,Math.Max(_entries.Count,Math.Max(32,_capacity*2)));
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer,_output);GL.BufferData(BufferTarget.ShaderStorageBuffer,_capacity*128*64,IntPtr.Zero,BufferUsageHint.DynamicDraw);
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer,_commands);GL.BufferData(BufferTarget.ShaderStorageBuffer,_capacity*20,IntPtr.Zero,BufferUsageHint.DynamicDraw);
        }
        if(_inputDirty)
        {
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer,_input);GL.BufferData(BufferTarget.ShaderStorageBuffer,_inputCount*160,IntPtr.Zero,BufferUsageHint.StreamDraw);
            GL.BufferSubData(BufferTarget.ShaderStorageBuffer,IntPtr.Zero,_inputCount*160,_inputs);
        }
        if(_metadataDirty||_batchCount!=_lastBatchCount)
        {
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer,_metadata);GL.BufferData(BufferTarget.ShaderStorageBuffer,_batchCount*16,IntPtr.Zero,BufferUsageHint.StreamDraw);
            GL.BufferSubData(BufferTarget.ShaderStorageBuffer,IntPtr.Zero,_batchCount*16,_batches);_lastBatchCount=_batchCount;
        }
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,0,_input);GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,1,_metadata);
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,2,_output);GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,3,_commands);
        GL.UseProgram(_program);frustum.CopyPlanes(_planes);for(int i=0;i<6;i++)GL.Uniform4(_planesLocation+i,_planes[i]);
        GpuComputeDispatch.Dispatch(_batchCount);
        GpuComputeDispatch.Barrier(MemoryBarrierFlags.VertexAttribArrayBarrierBit|MemoryBarrierFlags.CommandBarrierBit|MemoryBarrierFlags.ShaderStorageBarrierBit);
        for(int i=0;i<4;i++)GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,i,0);
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer,0);
    }
    internal bool TryGetDraw(ConsistDraw draw,out Mesh.PoseView? view,out int offset)
    {
        view=null;offset=0;
        if(!_entries.TryGetValue(draw,out var entry)||entry.Stamp!=_stamp||!entry.View.Live)return false;
        view=entry.View;offset=entry.Index*20;return true;
    }
    public void Dispose()
    {
        if(_scene is {} weak&&weak.TryGetTarget(out var scene))scene.SetGpuPoseConsumer(false);_scene=null;
        foreach(var e in _entries.Values)e.View.Dispose();_entries.Clear();
        if(_program!=0)GL.DeleteProgram(_program);
        foreach(int buffer in new[]{_input,_metadata,_output,_commands})if(buffer!=0)GL.DeleteBuffer(buffer);
        _program=_input=_metadata=_output=_commands=0;
    }
    private const string Source="""
        layout(local_size_x=128) in;
        struct Input {mat4 local;mat4 parent;vec4 lo;vec4 hi;};
        layout(std430,binding=0) readonly buffer Inputs {Input items[];};
        layout(std430,binding=1) readonly buffer Batches {ivec4 batches[];};
        layout(std430,binding=2) writeonly buffer Output {mat4 models[];};
        layout(std430,binding=3) writeonly buffer Commands {uint args[];};
        uniform vec4 uPlanes[6];shared uint scan[128];
        bool visible(uint i,mat4 world){
            vec3 lo=vec3(3.402823466e38),hi=-lo;
            for(int c=0;c<8;c++){
                vec3 p=vec3((c&1)==0?items[i].lo.x:items[i].hi.x,(c&2)==0?items[i].lo.y:items[i].hi.y,(c&4)==0?items[i].lo.z:items[i].hi.z);
                vec3 v=(world*vec4(p,1)).xyz;lo=min(lo,v);hi=max(hi,v);
            }
            for(int p=0;p<6;p++){
                vec4 plane=uPlanes[p];vec3 v=vec3(plane.x>=0.0?hi.x:lo.x,plane.y>=0.0?hi.y:lo.y,plane.z>=0.0?hi.z:lo.z);
                float d=plane.x*v.x+plane.y*v.y+plane.z*v.z+plane.w;
                float t=(abs(plane.x*v.x)+abs(plane.y*v.y)+abs(plane.z*v.z)+abs(plane.w))*0.000001;
                if(!(d>=-t))return false;
            }
            return true;
        }
        void command(ivec4 batch,uint count){uint k=uint(batch.z/128)*5u;args[k]=uint(batch.w);args[k+1u]=count;args[k+2u]=0u;args[k+3u]=0u;args[k+4u]=0u;}
        void main(){
            ivec4 batch=batches[gl_WorkGroupID.x];uint lane=gl_LocalInvocationID.x;
            if(batch.y==1){
                if(lane==0u){uint i=uint(batch.x);mat4 world=items[i].parent*items[i].local;uint alive=visible(i,world)?1u:0u;if(alive!=0u)models[uint(batch.z)]=world;command(batch,alive);}
                return;
            }
            uint alive=0u;mat4 world=mat4(1);
            if(lane<uint(batch.y)){uint i=uint(batch.x)+lane;world=items[i].parent*items[i].local;alive=visible(i,world)?1u:0u;}
            scan[lane]=alive;barrier();
            for(uint step=1u;step<128u;step*=2u){uint n=lane>=step?scan[lane-step]:0u;barrier();scan[lane]+=n;barrier();}
            if(alive!=0u)models[uint(batch.z)+scan[lane]-1u]=world;
            if(lane==127u)command(batch,scan[lane]);
        }
        """;
}
