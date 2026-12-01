"""Clear the measured logging engine house with a small startup orbit change."""

edit("NorthbayStartupChase98.cs", '''        Vector3 forward = -initial / orbit;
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
            if (Obstructed(focus + candidate, orbit * scale)) continue;''', '''        float halfHeight = MathF.Tan(MathHelper.DegreesToRadians(camera.EffectiveFovDegrees) * .5f);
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
            if (Obstructed(candidate)) continue;''')

edit("NorthbayStartupChase98.cs", '''            Console.WriteLine($"Northbay startup Chase: cleared near scenery at radius {orbit * scale:F2} m.");''',
    '''            Console.WriteLine($"Northbay startup Chase: cleared near scenery at {angle} degrees and radius {orbit:F2} m.");''')

edit("NorthbayStartupChase98.cs", '''        bool Obstructed(Vector3 eye, float distance)
        {
            float reach = distance / 3f;
            Vector3 radius = new(reach);''', '''        bool Obstructed(Vector3 offset)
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
            Vector3 radius = new(reach);''')

edit("NorthbayStartupChase98.cs", '''                    if (SurveyorWideCatalog97.RayBoxEntry98(eye, forward, lo, hi, 0f, out float front) && front < reach ||
                        SurveyorWideCatalog97.RayBoxEntry98(eye, lower, lo, hi, 0f, out float bottom) && bottom < reach)
                        return true;''', '''                    foreach (Vector3 ray in rays)
                        if (SurveyorWideCatalog97.RayBoxEntry98(eye, ray, lo, hi, 0f, out float entry) && entry < reach)
                            return true;''')
