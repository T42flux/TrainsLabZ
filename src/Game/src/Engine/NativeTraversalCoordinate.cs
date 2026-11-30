namespace TrainzLab.Engine;

/// <summary>Raw coordinate publication (0x4b9788), registration owner
/// (0x4b9cfc), and the detached branch of 0x540e30.</summary>
public static class NativeTraversalCoordinate
{
    public interface IServices
    {
        bool NormalizeEnabled { get; }
        void Normalize(NativeTraversalFailure.State state);
        uint Lookup(uint registry, uint handle);
        void Remove(uint node);
        void Insert(uint node);
        void Notify();
        void AttachedPlacement();
    }

    public static bool Set(NativeTraversalFailure.State state, ref uint registeredNode,
        uint registry, uint handle, uint distanceBits, byte facing, IServices services)
    {
        float oldDistance = BitConverter.UInt32BitsToSingle(state.DistanceBits);
        float distance = BitConverter.UInt32BitsToSingle(distanceBits);
        float epsilon = BitConverter.UInt32BitsToSingle(0x3a83126f);
        if (state.Registry == registry && state.Handle == handle && state.Facing == facing
            && MathF.Abs(oldDistance - distance) < epsilon) return false;
        state.Registry = registry;
        state.Handle = handle;
        state.DistanceBits = distanceBits;
        state.Facing = facing;
        if (services.NormalizeEnabled) services.Normalize(state);
        uint node = state.Registry == 0 ? 0 : services.Lookup(state.Registry, state.Handle);
        if (registeredNode != 0) services.Remove(registeredNode);
        registeredNode = node;
        if (node != 0) services.Insert(node);
        services.Notify();
        state.CacheFlags |= 0x800;
        if (state.Registry != 0) services.AttachedPlacement();
        return true;
    }
}
