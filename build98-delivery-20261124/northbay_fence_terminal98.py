"""Fit the last continuous panel to its original terminal instead of its nominal pitch."""

edit("SplineBuilder.cs",
    """                        float finalScale = MathF.Min(1f, (chainLen - nextAt) / period);
                        foreach (var panel in emit.Where(mesh => mesh.LengthM >= .5f))
                        {
                            BendModule(assets, stats, fittedFencePath, chainLen, panel, nextAt, 0f, 0f, lift, finalScale);""",
    """                        float remaining = chainLen - nextAt;
                        foreach (var panel in emit.Where(mesh => mesh.LengthM >= .5f))
                        {
                            float scaleAlongFence = remaining <= period
                                ? remaining / assets.Meshes[panel.MeshId].AabbMax.Z : 1f;
                            BendModule(assets, stats, fittedFencePath, chainLen, panel, nextAt, 0f, 0f, lift, scaleAlongFence);""")
