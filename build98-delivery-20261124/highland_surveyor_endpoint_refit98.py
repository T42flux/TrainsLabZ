"""Supply a source-checked same-sector Highland Surveyor endpoint move overlay."""

add("AuthoredRouteData.HighlandEndpointMove98.cs")
add("HighlandEndpointCohort98.cs")

edit("NativeRailCurve.cs",
    """        var curve = new NativeRailCurve(coefficients);
        var arc = new float[129];
        Vector3 previous = curve.Evaluate(0f);""",
    """        var curve = FitHighlandCurve98(coefficients);
        if (!(savedLength > 0f) || BitConverter.SingleToUInt32Bits(curve.Length) != BitConverter.SingleToUInt32Bits(savedLength))
            throw new InvalidDataException("Highland source cubic and 128-interval length differ.");
        return curve;
    }

    internal static NativeRailCurve FitHighlandCurve98(float[] coefficients)
    {
        var curve = new NativeRailCurve(coefficients);
        var arc = new float[129];
        Vector3 previous = curve.Evaluate(0f);""")

edit("NativeRailCurve.cs",
    """        if (!(savedLength > 0f) || BitConverter.SingleToUInt32Bits(arc[^1]) != BitConverter.SingleToUInt32Bits(savedLength))
            throw new InvalidDataException("Highland source cubic and 128-interval length differ.");
        curve._arc = arc;""",
    """        if (!(arc[^1] > 0f) || !float.IsFinite(arc[^1]))
            throw new InvalidDataException("Highland source curve requires a finite positive arc length.");
        curve._arc = arc;""")
