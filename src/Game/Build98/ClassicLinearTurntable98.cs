using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

/// <summary>Source KIN motion for a nonlooping traverser with one translating deck.</summary>
internal sealed class ClassicLinearTurntable98
{
    internal const int MaximumClipBytes = 1024 * 1024;

    private readonly NativeKinAnimation _clip;

    internal ClassicLinearTurntable98(float[] stops, float rate, ReadOnlySpan<byte> animation,
        ClassicRigidImSkeleton98.Bone deck)
    {
        if (animation.Length is 0 or > MaximumClipBytes)
            throw new InvalidDataException("Invalid Classic traverser animation extent.");
        _clip = NativeKinAnimation.Read(animation);
        if (_clip.Bones.Count != 2 || _clip.Bones[1].Name != deck.Name || _clip.Bones[1].Parent != 0 ||
            _clip.Events.Count != 0 || _clip.FrameCount < 2 || stops[^1] > _clip.FrameCount + 1)
            throw new InvalidDataException("Classic traverser needs the authored fixed root and translating deck clip.");

        var rest = new Vector3(deck.Translation[0], deck.Translation[1], deck.Translation[2]);
        for (int frame = 0; frame < _clip.FrameCount; frame++)
        {
            var root = _clip.Frame(frame, 0);
            var platform = _clip.Frame(frame, 1);
            if (root.Translation != Vector3.Zero || root.Rotation != Quaternion.Identity ||
                platform.Rotation != Quaternion.Identity || !float.IsFinite(platform.Translation.LengthSquared))
                throw new InvalidDataException("Classic traverser animation changes a fixed root or rotates its deck.");
        }
        if (_clip.Frame(0, 1).Translation != rest)
            throw new InvalidDataException("Classic traverser clip starts at a different deck bind pose.");

        Stops = Array.AsReadOnly(stops);
        Rate = rate;
    }

    internal IReadOnlyList<float> Stops { get; }
    internal float Rate { get; }

    internal static bool CanJoin(Vector3 a, Vector3 b) =>
        (a - b).LengthSquared < ClassicSourceGroundTextures98.RawFixedTrack98.WeldDistanceSquared;

    internal bool ValidState(float frame, int stop, bool moving) =>
        (uint)stop < (uint)Stops.Count && float.IsFinite(frame) && frame >= Stops[0] && frame <= Stops[^1] &&
        moving == (frame != Stops[stop]);

    internal Vector3 DeckDisplacement(float frame, float renderYaw)
    {
        // ANG1 0x500110 divides by resource frame count plus one. 0x98fbd8
        // then uses count minus one for frame interpolation.
        float phase = Math.Clamp(frame / (_clip.FrameCount + 1), 0f, 1f);
        float sample = (_clip.FrameCount - 1) * phase;
        int first = (int)sample;
        int last = Math.Min(first + 1, _clip.FrameCount - 1);
        Vector3 position = NativeKinMath.Sample(_clip.Frame(first, 1), _clip.Frame(last, 1), sample - first).Translation;
        Vector3 native = position - _clip.Frame(0, 1).Translation;
        Vector3 render = new(native.X, native.Z, -native.Y);
        return Vector3.TransformVector(render, Matrix4.CreateRotationY(MathHelper.DegreesToRadians(renderYaw)));
    }
}
