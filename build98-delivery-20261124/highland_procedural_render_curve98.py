"""Bind Highland drawing to the verified CachedSpline table used by the original renderer."""

add("HighlandRenderCurve98.cs")

edit("NativeRailCurve.cs",
    "    private float[]? _arc;",
    "    private float[]? _arc;\n    private float[]? _highlandRenderParameters98;")
edit("NativeRailCurve.cs",
    "    private float[] GetArc97f11()",
    """    internal static NativeRailCurve FromHighlandRendererCache98(IEnumerable<float> coefficients,
        float[] arcs, float[] parameters) => new(coefficients) { _arc = arcs, _highlandRenderParameters98 = parameters };

    private float[] GetArc97f11()""")
edit("NativeRailCurve.cs",
    "        return (low + (distance - arc[low]) / (arc[high] - arc[low])) / intervals;",
    """        float fraction = (distance - arc[low]) / (arc[high] - arc[low]);
        if (_highlandRenderParameters98 is { } parameters)
            return parameters[low] + (parameters[high] - parameters[low]) * fraction;
        return (low + fraction) / intervals;""")

edit("HighlandProceduralTrackPlan98.cs",
    "        return FromNativeLayout(route, data, document.RootElement);",
    """        if (route.HighlandCurves98 is not { } curves || !curves.TryGetValue(Handle, out var physical))
            throw new InvalidDataException("Highland native track bank has no saved procedural curve.");
        var render = HighlandRenderCurve98.Read(shapeDirectory, declaration.GetProperty("renderCurveSha256").GetString(), physical);
        return FromNativeLayout(route, data, render, document.RootElement);""")
edit("HighlandProceduralTrackPlan98.cs",
    """        JsonElement layout)
    {
        if (route.Sha256 != Graph || route.HighlandCurves98 is not { } curves ||""",
    """        HighlandStoredCurve98 curve, JsonElement layout)
    {
        if (route.Sha256 != Graph || layout.GetProperty("renderCurveSha256").GetString() != HighlandRenderCurve98.Sha256 ||""")
edit("HighlandProceduralTrackPlan98.cs", "        var curve = curves[Handle];\n", "")
