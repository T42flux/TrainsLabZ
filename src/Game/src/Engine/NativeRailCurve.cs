using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>ANG1 cubic evaluator 0x349338, 128-entry arc cache 0x605d64,
/// and inverse arc lookup 0x115f60. Coordinates are native (east, north, height);
/// authored controls, route selection and terrain adjustment are separate owners.</summary>
public sealed class NativeRailCurve
{
    private readonly float[] _coefficients;
    private float[]? _arc;
    private float[]? _highlandRenderParameters98;
    public float Length => GetArc97f11()[^1];
    public IReadOnlyList<float> ArcSamples => Array.AsReadOnly(GetArc97f11());
    public IReadOnlyList<float> Coefficients => Array.AsReadOnly(_coefficients);

    public NativeRailCurve(IEnumerable<float> coefficients)
    {
        _coefficients = coefficients.ToArray();
        if (_coefficients.Length != 12 || _coefficients.Any(v => !float.IsFinite(v)))
            throw new ArgumentException("A native cubic requires twelve finite coefficients.", nameof(coefficients));
    }

    internal static NativeRailCurve ReadHighlandCurve98(float[] coefficients, float savedLength)
    {
        var curve = FitHighlandCurve98(coefficients);
        if (!(savedLength > 0f) || BitConverter.SingleToUInt32Bits(curve.Length) != BitConverter.SingleToUInt32Bits(savedLength))
            throw new InvalidDataException("Highland source cubic and 128-interval length differ.");
        return curve;
    }

    internal static NativeRailCurve FitHighlandCurve98(float[] coefficients)
    {
        var curve = new NativeRailCurve(coefficients);
        var arc = new float[129];
        Vector3 previous = curve.Evaluate(0f);
        for (int i = 1; i < arc.Length; i++)
        {
            Vector3 point = curve.Evaluate(i * (1f / 128f));
            Vector3 delta = point - previous;
            float square = delta.Y * delta.Y;
            square += delta.X * delta.X;
            square += delta.Z * delta.Z;
            arc[i] = arc[i - 1] + MathF.Sqrt(square);
            previous = point;
        }
        if (!(arc[^1] > 0f) || !float.IsFinite(arc[^1]))
            throw new InvalidDataException("Highland source curve requires a finite positive arc length.");
        curve._arc = arc;
        return curve;
    }

    internal static NativeRailCurve FromHighlandRendererCache98(IEnumerable<float> coefficients,
        float[] arcs, float[] parameters) => new(coefficients) { _arc = arcs, _highlandRenderParameters98 = parameters };

    private float[] GetArc97f11()
    {
        // Source tessellation only evaluates t. Compute the original arc table
        // on the first distance query and publish the complete immutable array.
        if (Volatile.Read(ref _arc) is { } existing) return existing;
        if (ParallelTrack97f8.Active) throw ParallelTrack97f8.NotReady;
        var arc = new float[128];
        float parameter = 0f;
        Vector3 previous = Evaluate(parameter);
        for (int i = 1; i < arc.Length; i++)
        {
            parameter += 1f / 127f;
            Vector3 point = Evaluate(parameter);
            Vector3 delta = point - previous;
            // ARM VMLA rounds the multiply and add separately. Retain its order.
            float square = delta.Y * delta.Y;
            square += delta.X * delta.X;
            square += delta.Z * delta.Z;
            arc[i] = arc[i - 1] + (square == 0f ? 0f : square * (1f / MathF.Sqrt(square)));
            previous = point;
        }
        return Interlocked.CompareExchange(ref _arc, arc, null) ?? arc;
    }

    public static NativeRailCurve FromHermite(Vector3 start, Vector3 startTangent,
        Vector3 end, Vector3 endTangent)
    {
        var coefficients = new float[12];
        for (int axis = 0; axis < 3; axis++)
        {
            float a = start[axis], b = end[axis], m = startTangent[axis], n = endTangent[axis];
            coefficients[axis * 4] = ((a + a) + b * -2f) + m + n;
            coefficients[axis * 4 + 1] = ((b * 3f + a * -3f) + m * -2f) - n;
            coefficients[axis * 4 + 2] = b * 0f + a * 0f + m + n * 0f;
            coefficients[axis * 4 + 3] = a + b * 0f + m * 0f + n * 0f;
        }
        return new(coefficients);
    }

    /// <summary>0x602dd0's ordinary endpoint/control branch. Directions are
    /// supplied by the port owner, not normalized or inferred here.</summary>
    public static NativeRailCurve FromPortDirections(Vector3 start, Vector3 startDirection,
        Vector3 end, Vector3 endDirection)
    {
        Vector3 delta = start - end;
        float square = delta.Y * delta.Y;
        square += delta.X * delta.X;
        square += delta.Z * delta.Z;
        float span = square == 0f ? 0f : square * (1f / MathF.Sqrt(square));
        return FromHermite(start, startDirection * span, end, endDirection * span);
    }

    internal bool HasSameCoefficientBits98(NativeRailCurve other)
        => System.Runtime.InteropServices.MemoryMarshal.AsBytes(_coefficients.AsSpan())
            .SequenceEqual(System.Runtime.InteropServices.MemoryMarshal.AsBytes(other._coefficients.AsSpan()));

    public Vector3 Evaluate(float parameter) => EvaluateCoefficients97f11(_coefficients, parameter);

    internal static Vector3 EvaluateCoefficients97f11(float[] coefficients, float parameter)
    {
        float square = parameter * parameter;
        float cube = parameter * square;
        float Component(int offset)
        {
            float value = square * coefficients[offset + 1];
            value += cube * coefficients[offset];
            value += parameter * coefficients[offset + 2];
            return value + coefficients[offset + 3];
        }
        return new(Component(0), Component(4), Component(8));
    }

    public float ParameterAt(float distance)
    {
        if (distance <= 0f) return 0f;
        var arc = GetArc97f11();
        if (distance >= arc[^1]) return 1f;
        int intervals = arc.Length - 1;
        int low = 0, high = intervals;
        while (high > low + 1)
        {
            int middle = (high + low) >> 1;
            if (arc[middle] > distance) high = middle;
            else low = middle;
        }
        float fraction = (distance - arc[low]) / (arc[high] - arc[low]);
        if (_highlandRenderParameters98 is { } parameters)
            return parameters[low] + (parameters[high] - parameters[low]) * fraction;
        return (low + fraction) / intervals;
    }

    public Vector3 PositionAt(float distance)
    {
        float parameter = ParameterAt(distance);
        Vector3 position = Evaluate(parameter);
        if (distance > 0f && distance < Length) return position;
        float twice = parameter + parameter;
        float tripleSquare = parameter * parameter * 3f;
        float Component(int offset)
        {
            float value = twice * _coefficients[offset + 1];
            value += tripleSquare * _coefficients[offset];
            return value + _coefficients[offset + 2];
        }
        // 0x116d04 uses the planar derivative 0x34964c for extrapolation,
        // not the three-dimensional derivative 0x34954c.
        var tangent = new Vector3(Component(0), Component(4), 0f);
        float square = tangent.Y * tangent.Y;
        square += tangent.X * tangent.X;
        square += tangent.Z * tangent.Z;
        if (square != 0f)
        {
            float magnitude = square * (1f / MathF.Sqrt(square));
            if (magnitude > 0f) tangent = new(tangent.X / magnitude, tangent.Y / magnitude, tangent.Z / magnitude);
        }
        return position + tangent * (distance <= 0f ? distance : distance - Length);
    }

    /// <summary>0x34964c's normalized planar derivative, used by the original
    /// direction/curvature owner. Height remains positive zero before the
    /// coordinate-facing owner optionally negates the vector.</summary>
    public Vector3 PlanarTangentAt(float distance) => PlanarTangentAtParameter98(ParameterAt(distance));

    internal Vector3 PlanarTangentAtParameter98(float parameter) => TangentAtParameter98(parameter, false);

    /// <summary>0x34954c's normalized derivative retains all three axes.</summary>
    internal Vector3 FullTangentAt98(float distance) => TangentAtParameter98(ParameterAt(distance), true);

    private Vector3 TangentAtParameter98(float parameter, bool followGradient)
    {
        float twice=parameter+parameter;
        float tripleSquare=parameter*parameter*3f;
        float Component(int offset)
        {
            float value=twice*_coefficients[offset+1];value+=tripleSquare*_coefficients[offset];return value+_coefficients[offset+2];
        }
        var tangent = new Vector3(Component(0), Component(4), followGradient ? Component(8) : 0f);
        float square = tangent.Y * tangent.Y;
        square += tangent.X * tangent.X;
        square += tangent.Z * tangent.Z;
        if(square!=0)
        {
            float length=square*(1f/MathF.Sqrt(square));
            if(length>0)tangent=new(tangent.X/length,tangent.Y/length,tangent.Z/length);
        }
        return tangent;
    }
}
