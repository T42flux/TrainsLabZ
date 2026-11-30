using OpenTK.Mathematics;

namespace TrainzLab.Runtime.Trains;

/// <summary>Value-only inputs captured after the owning thread has resolved the
/// route, supported body and current attitude. No live vehicle/provider escapes.</summary>
public readonly record struct GeometryInput(
    Vector3 Position,
    Quaternion DrawnRailOrientation,
    Quaternion SourceRailOrientation,
    Quaternion BodyOrientation);
