using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Runtime.Trains;

/// <summary>Pure scalar frame preparation. Admission, lazy providers, track
/// sampling, callbacks and publication remain with the owning train stage.</summary>
public static class ScalarGeometryKernel
{
    public static Vector3 Endpoint(Vector3 position,Matrix4 rotation,float longitudinalOffset)
        =>position+Vector3.TransformVector(new Vector3(0,0,longitudinalOffset),rotation);

    public static GeometryOutput Prepare(in GeometryInput input)
    {
        Quaternion orientation=NativeVisualPlacement.Compose(input.DrawnRailOrientation,
            input.SourceRailOrientation,input.BodyOrientation,out float deviation);
        return new(input.Position,NativeVehicleRenderPlacement.Rotation(orientation),deviation);
    }

    public static void Prepare(ReadOnlySpan<GeometryInput> input,Span<GeometryOutput> output)
    {
        if(output.Length!=input.Length)throw new ArgumentException("Geometry output must match its input range.",nameof(output));
        for(int i=0;i<input.Length;i++)output[i]=Prepare(in input[i]);
    }
}
