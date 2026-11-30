namespace TrainzLab.Engine;

public sealed partial class NativeJunctionController
{
    /// <summary>The original saved-coordinate to lever knot producer
    /// (0x3639b0 -> 0x5ee6f4), through this session's actual native length owner.</summary>
    public bool TryResolveLeverKnot(uint handle, float distance, bool forward, out uint knot)
    {
        knot = uint.MaxValue;
        return handle <= int.MaxValue && Source.Links.ContainsKey(handle) &&
            route.Route.TryLength((int)handle, out float length) &&
            NativeJunctionDisplay.TryResolveKnot(Source, handle, distance, forward, length, out knot);
    }
}
