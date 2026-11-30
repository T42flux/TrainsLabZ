namespace TrainzLab.Engine;

/// <summary>One bounded workgroup computes exclusive offsets for large compacted
/// streams. Integer order is exact; counts remain intact beside the offset array.</summary>
internal static class GpuGroupOffsets
{
    // Scenery has one scatter workgroup per count; terrain repeats that same
    // group-prefix sum for up to128 chunk workgroups. Keep the cheap existing
    // path longer for scenery rather than adding a dispatch to small batches.
    internal const int SceneryThreshold=256;
    internal const int TerrainThreshold=8;
    internal static string Define(int threshold)=>"#define GROUP_OFFSET_THRESHOLD "+threshold+"u\n";
    internal const string Source="""
        layout(local_size_x=128) in;
        layout(std430,binding=1) buffer Work {uint data[];};
        uniform int uCountsStart,uGroups;
        shared uint scan[128];
        void main(){
            uint lane=gl_LocalInvocationID.x,groups=uint(uGroups);
            uint span=(groups+127u)/128u,first=lane*span,last=min(first+span,groups);
            uint sum=0u;
            for(uint g=first;g<last;g++)sum+=data[uint(uCountsStart)+g];
            scan[lane]=sum;barrier();
            for(uint step=1u;step<128u;step*=2u){
                uint addend=lane>=step?scan[lane-step]:0u;
                barrier();scan[lane]+=addend;barrier();
            }
            uint before=scan[lane]-sum;
            for(uint g=first;g<last;g++){
                uint count=data[uint(uCountsStart)+g];
                data[uint(uCountsStart)+groups+g]=before;before+=count;
            }
        }
        """;
}
