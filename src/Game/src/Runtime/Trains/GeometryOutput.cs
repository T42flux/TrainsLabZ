using OpenTK.Mathematics;

namespace TrainzLab.Runtime.Trains;

public readonly record struct GeometryOutput(Vector3 Position,Matrix4 Rotation,float AttitudeDegrees)
{
    public Vector3 Endpoint(float longitudinalOffset)
        =>ScalarGeometryKernel.Endpoint(Position,Rotation,longitudinalOffset);
}
