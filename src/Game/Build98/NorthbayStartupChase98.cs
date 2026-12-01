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
        float halfHeight = MathF.Tan(MathHelper.DegreesToRadians(camera.EffectiveFovDegrees) * .5f);
        float halfWidth = halfHeight * FramebufferSize.X / Math.Max(1, FramebufferSize.Y);

        // The near engine house is alongside the rail. Keep eye height and
        // distance, and select the smallest clear orbit once at route startup.
        if (!Obstructed(initial)) return;
        ReadOnlySpan<int> arcs = [15, -15, 30, -30, 45, -45];
        foreach (int angle in arcs)
        {
            float radians = MathHelper.DegreesToRadians(angle);
            float cosine = MathF.Cos(radians), sine = MathF.Sin(radians);
            Vector3 candidate = new(initial.X * cosine - initial.Z * sine, initial.Y,
                initial.X * sine + initial.Z * cosine);
            if (Obstructed(candidate)) continue;
            _driverCameraOffset = candidate;
            UpdateDriverCamera();
            PublishCameraOwner();
            Console.WriteLine($"Northbay startup Chase: cleared near scenery at {angle} degrees and radius {orbit:F2} m.");
            return;
        }

        bool Obstructed(Vector3 offset)
        {
            Vector3 eye = focus + offset;
            Vector3 forward = -offset / orbit;
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
            Vector3 up = Vector3.Cross(right, forward);
            Span<Vector3> rays = stackalloc Vector3[8];
            rays[0] = forward;
            rays[1] = Vector3.Normalize(forward - up * (.35f * halfHeight));
            rays[2] = Vector3.Normalize(forward - up * (.6f * halfHeight));
            rays[3] = Vector3.Normalize(forward - up * (.85f * halfHeight));
            rays[4] = Vector3.Normalize(rays[2] + right * (.4f * halfWidth));
            rays[5] = Vector3.Normalize(rays[2] - right * (.4f * halfWidth));
            rays[6] = Vector3.Normalize(rays[3] - right * (.4f * halfWidth));
            rays[7] = Vector3.Normalize(rays[3] + right * (.4f * halfWidth));
            float reach = orbit * .45f;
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
                    foreach (Vector3 ray in rays)
                        if (SurveyorWideCatalog97.RayBoxEntry98(eye, ray, lo, hi, 0f, out float entry) && entry < reach)
                            return true;
                }
            }
            return false;
        }
    }
}
