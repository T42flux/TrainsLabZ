using System.Text;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed partial class NativeKinAnimation
{
    internal const string PullmanSourceSha98 = "12ab889d74992fe9e73654df9dac086792166c2c1ee5ae9f1e52755044c3acd8";
    internal const string PullmanScaleSha98 = "dadd284fafb1187e9d6f0eacf27c402ec090326477e9a73f2ee6a24cff5b76cb";
    private Vector3[][]? _pullmanScales98;
    internal bool HasPullmanScale98 => _pullmanScales98 is not null;

    internal NativeKinPose SamplePullmanPose98(int bone, NativeAnimationState clock)
    {
        if (clock.Blend == 0 || clock.FrameA == clock.FrameB) return Frame(checked((int)clock.FrameA), bone);
        if (clock.Blend == 1) return Frame(checked((int)clock.FrameB), bone);
        return SampleUnbound(bone, clock);
    }

    internal Vector3 SamplePullmanScale98(int bone, NativeAnimationState clock)
    {
        if (_pullmanScales98 is not { } scales || clock.FrameCount != FrameCount)
            throw new InvalidDataException("The Pullman scale clock differs from its source clip.");
        Vector3 first = scales[checked((int)clock.FrameA)][bone];
        if (clock.Blend == 0 || clock.FrameA == clock.FrameB) return first;
        Vector3 second = scales[checked((int)clock.FrameB)][bone];
        return clock.Blend == 1 ? second : Vector3.Lerp(first, second, clock.Blend);
    }

    internal static NativeKinAnimation ReadPullman98(byte[] source, byte[] scale)
    {
        if (PreparedLocalVehicleStore98.Hash(source) != PullmanSourceSha98 ||
            PreparedLocalVehicleStore98.Hash(scale) != PullmanScaleSha98)
            throw new InvalidDataException("The Pullman KIN or scale companion differs from its authored source.");
        int at = 0, scaleAt = 0;
        WordTag("JIRF");
        WordTag("ANIMINFO");
        Expect(257); Expect(0);
        const int frames = 29, fps = 30;
        Expect(frames); Expect(fps); Expect(0x3f800000); Expect(2);
        WordTag("EVNT");
        Expect(100); Expect(0);
        byte[] events = source.AsSpan(at - 8, 8).ToArray();
        WordTag("SKEL"); Expect(100);
        string[] names = ["r.xyz", "r.w3", "r.w2", "r.w1"];
        var bones = new Bone[names.Length];
        for (int bone = 0; bone < names.Length; bone++)
        {
            WordTag("BONE"); Expect(100);
            int length = checked((int)U(source, ref at));
            if (length != names[bone].Length || Encoding.ASCII.GetString(source, at, length) != names[bone])
                throw new InvalidDataException("Unexpected Pullman animation bone name.");
            at += length;
            Expect(bone == 0 ? 3u : 0u);
            bones[bone] = new(names[bone], bone == 0 ? -1 : 0);
        }

        var poses = new NativeKinPose[frames][];
        var scales = new Vector3[frames][];
        for (int frame = 0; frame < frames; frame++)
        {
            WordTag("FRAM"); Expect(101); Expect((uint)frame);
            poses[frame] = new NativeKinPose[bones.Length];
            scales[frame] = new Vector3[bones.Length];
            for (int bone = 0; bone < bones.Length; bone++)
            {
                Vector3 t = new(F(source, ref at), F(source, ref at), F(source, ref at));
                Quaternion q = new(F(source, ref at), F(source, ref at), F(source, ref at), F(source, ref at));
                if (!source.AsSpan(at, 12).SequenceEqual(scale.AsSpan(scaleAt, 12)))
                    throw new InvalidDataException("The Pullman scale companion differs from its raw frame.");
                Vector3 affine = new(F(source, ref at), F(source, ref at), F(source, ref at));
                scaleAt += 12;
                if (bone == 0 && (t != Vector3.Zero || q != Quaternion.Identity || affine != Vector3.One))
                    throw new InvalidDataException("The Pullman root has changed from its authored identity transform.");
                // Every wheel's source parent is the identity root in every frame.
                poses[frame][bone] = NativeKinMath.NormalizeV100(t, q);
                scales[frame][bone] = affine;
            }
        }
        if (at != source.Length || scaleAt != scale.Length)
            throw new InvalidDataException("Unconsumed Pullman KIN or scale fields.");
        return new NativeKinAnimation(PullmanSourceSha98, "", 257, frames, fps, bones, poses, events)
            { _pullmanScales98 = scales };

        void WordTag(string label)
        {
            if (Encoding.ASCII.GetString(source, at, label.Length) != label)
                throw new InvalidDataException("Unexpected Pullman animation chunk.");
            at += label.Length;
            Expect(0);
        }

        void Expect(uint word)
        {
            if (U(source, ref at) != word) throw new InvalidDataException("Unexpected Pullman animation field.");
        }
    }
}
