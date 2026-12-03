using OpenTK.Mathematics;
using Carz = TrainzLab.Assets.ClassicSourceGroundTextures98.ClassicCarzAssetBinding98;

namespace TrainzLab.Engine;

internal static class ClassicCarzRenderFrame98
{
    internal readonly record struct Part(Carz.Part Source, Matrix4 Model, float Opacity, bool AmbientOnly);

    internal static bool TryAppend(ClassicRoadTrafficDriver98.Draw draw, float nightOpacity, List<Part> destination)
    {
        if (draw.Pose.Model != draw.Model.Owner.Key || !float.IsFinite(nightOpacity) || nightOpacity is < 0 or > 1)
            throw new InvalidDataException("Moving Classic Carz frame disagrees with its source binding.");
        Vector3 position = draw.Pose.Position, forward = draw.Pose.Forward;
        float length = forward.Length;
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z) ||
            !float.IsFinite(length) || length <= 0)
            return false;
        forward /= length;

        // TS12 CarObject uses Jet::Quaternion::SetYAxis with native +Z up.
        // The Classic IM receiver maps native +Y to model -Z and native +Z to model +Y.
        Vector3 right = Vector3.Cross(forward, Vector3.UnitY);
        float rightLength = right.Length;
        // The moving owner must supply the retained direction when the new basis is singular.
        if (rightLength <= .0001f) return false;
        right /= rightLength;
        Vector3 up = Vector3.Cross(right, forward);
        Matrix4 model = new(new(right, 0), new(up, 0), new(-forward, 0), new(position, 1));
        bool ambient = draw.Model.Owner.AmbientOnly;

        foreach (var part in draw.Model.Day.Parts)
            destination.Add(new(part, model, part.Material.BaseColor[3], ambient));
        if (nightOpacity > 0)
            foreach (var part in draw.Model.Night.Parts)
                destination.Add(new(part, model, part.Material.BaseColor[3] * nightOpacity, ambient));
        return true;
    }
}
