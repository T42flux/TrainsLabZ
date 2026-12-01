using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void FrameNorthbayStartupChase98()
    {
        if (_scene is not { } scene || _camera is not { SourceTunnelForward98: null } camera ||
            _driverCameraMode != "Chase view") return;

        Vector3 initial = _driverCameraOffset;
        float orbit = initial.Length;
        if (!float.IsFinite(orbit) || orbit <= camera.Near) return;
        Vector3 focus = camera.Position - initial;
        Vector3 forward = -initial / orbit;
        Vector3 up = Vector3.Normalize(Vector3.Cross(Vector3.Cross(forward, Vector3.UnitY), forward));
        float halfHeight = MathF.Tan(MathHelper.DegreesToRadians(camera.EffectiveFovDegrees) * .5f);
        Vector3 lower = Vector3.Normalize(forward - up * (.6f * halfHeight));

        // Use the existing scenery draw bounds once, when the port's route-only
        // starter admits the train. Preserve the ordinary orbit angle and focus.
        if (!Obstructed(camera.Position, orbit)) return;
        ReadOnlySpan<float> radii = [.9f, .8f, .7f, .6f];
        foreach (float scale in radii)
        {
            Vector3 candidate = initial * scale;
            if (Obstructed(focus + candidate, orbit * scale)) continue;
            _driverCameraOffset = candidate;
            UpdateDriverCamera();
            PublishCameraOwner();
            Console.WriteLine($"Northbay startup Chase: cleared near scenery at radius {orbit * scale:F2} m.");
            return;
        }

        bool Obstructed(Vector3 eye, float distance)
        {
            float reach = distance / 3f;
            Vector3 radius = new(reach);
            Vector3 nearMin = eye - radius, nearMax = eye + radius;
            foreach (var batch in scene.SceneryBatches)
            {
                if (batch.Material.Blend || batch.Material.AlphaCut) continue;
                for (int i = 0; i < batch.Count; i++)
                {
                    if (batch.HiddenSlots89 is { } hidden && hidden[i]) continue;
                    Vector3 lo = batch.WorldMin[i], hi = batch.WorldMax[i];
                    if (lo.X > nearMax.X || lo.Y > nearMax.Y || lo.Z > nearMax.Z ||
                        hi.X < nearMin.X || hi.Y < nearMin.Y || hi.Z < nearMin.Z) continue;
                    if (SurveyorWideCatalog97.RayBoxEntry98(eye, forward, lo, hi, 0f, out float front) && front < reach ||
                        SurveyorWideCatalog97.RayBoxEntry98(eye, lower, lo, hi, 0f, out float bottom) && bottom < reach)
                        return true;
                }
            }
            return false;
        }
    }
}
