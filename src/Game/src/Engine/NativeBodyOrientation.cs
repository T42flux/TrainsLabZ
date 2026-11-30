using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original look basis (0xb03bd0) and matrix quaternion (0xb02cc4).
/// Native east/north/up axes and float instruction order are retained.</summary>
public static class NativeBodyOrientation
{
    /// <summary>Optional original pitch then roll adjustments. The Euler
    /// conversion remains an explicit native service; callers must supply its
    /// recovered implementation rather than assume a library convention.</summary>
    public static Quaternion Adjust(Quaternion basis, float pitchRate, float speed,
        float rollRate, float lateral, Func<Vector3, Quaternion> euler)
    {
        if (pitchRate != 0) basis = Multiply(basis, euler(new(pitchRate * speed, 0, 0)));
        if (rollRate != 0) basis = Multiply(basis, euler(new(0, rollRate * lateral, 0)));
        return basis;
    }

    /// <summary>0x190ebc: no renormalization, cross/weighted-sum order retained.</summary>
    public static Quaternion Multiply(Quaternion a, Quaternion b)
    {
        float x = a.Y * b.Z - a.Z * b.Y;
        float y = a.Z * b.X - a.X * b.Z;
        float z = a.X * b.Y - a.Y * b.X;
        x += b.X * a.W; y += b.Y * a.W; z += b.Z * a.W;
        x += a.X * b.W; y += a.Y * b.W; z += a.Z * b.W;
        float dot = a.Y * b.Y; dot += a.X * b.X; dot += a.Z * b.Z;
        return new(x, y, z, a.W * b.W - dot);
    }

    public static Quaternion FromBogiePoints(NativeVehicleTrackPoint bogie0,
        NativeVehicleTrackPoint bogie1, byte spanHeightFlag)
    {
        var span = NativePortDirection.Difference(bogie0.Coordinates, bogie1.Coordinates);
        if (spanHeightFlag == 0) span.Z += NativeBodyPlacement.BaseHeight;
        float square = span.Y * span.Y;
        square += span.X * span.X; square += span.Z * span.Z;
        if (square == 0 || (double)(square * (1f / MathF.Sqrt(square))) <= .0001)
            return new(0, 0, 0, 1);
        return Look(new(-span.X, -span.Y, -span.Z), new(0, 0, 1));
    }

    public static Quaternion Look(Vector3 forward, Vector3 up)
    {
        float square = forward.Y * forward.Y;
        square += forward.X * forward.X;
        square += forward.Z * forward.Z;
        float reciprocal = square == 0 ? 0 : 1f / MathF.Sqrt(square);
        float x = reciprocal * forward.X, y = reciprocal * forward.Y, z = reciprocal * forward.Z;
        float sy = z * up.X - x * up.Z;
        float sx = y * up.Z - z * up.Y;
        float sz = x * up.Y - y * up.X;
        float sideSquare = sy * sy;
        sideSquare += sx * sx;
        sideSquare += sz * sz;
        float ux, uy, uz;
        if (sideSquare == 0 || (double)(sideSquare * (1f / MathF.Sqrt(sideSquare))) <= .0001)
        { sx = 1; sy = 0; sz = 0; ux = 0; uy = 1; uz = 0; }
        else
        {
            reciprocal = 1f / MathF.Sqrt(sideSquare);
            sx *= reciprocal; sy *= reciprocal; sz *= reciprocal;
            ux = z * sy - y * sz;
            uy = x * sz - z * sx;
            uz = y * sx - x * sy;
        }
        Span<float> matrix93=stackalloc float[]{sx, sy, sz, x, y, z, ux, uy, uz};
        return FromMatrix(matrix93);
    }

    public static Quaternion FromMatrix(float[] m)=>FromMatrix((ReadOnlySpan<float>)m);
    /// <summary>Same arithmetic as the array form; lets per-car callers use stack memory.</summary>
    public static Quaternion FromMatrix(ReadOnlySpan<float> m)
    {
        float x,y,z,w;
        float sum = m[0] + m[4];
        float trace = sum + m[8];
        float root, scale;
        if (trace >= 0)
        {
            root = (float)Math.Sqrt((double)(trace + 1f)); scale = .5f / root;
            w = root * .5f; x = (m[5] - m[7]) * scale;
            y = (m[6] - m[2]) * scale; z = (m[1] - m[3]) * scale;
        }
        else if (m[8] > (m[0] >= m[4] ? m[0] : m[4]))
        {
            root = (float)Math.Sqrt((double)((m[8] - sum) + 1f)); scale = .5f / root;
            z = root * .5f; x = (m[2] + m[6]) * scale;
            y = (m[7] + m[5]) * scale; w = (m[1] - m[3]) * scale;
        }
        else if (m[0] >= m[4])
        {
            root = (float)Math.Sqrt((double)((m[0] - (m[4] + m[8])) + 1f)); scale = .5f / root;
            x = root * .5f; y = (m[3] + m[1]) * scale;
            z = (m[2] + m[6]) * scale; w = (m[5] - m[7]) * scale;
        }
        else
        {
            root = (float)Math.Sqrt((double)((m[4] - (m[0] + m[8])) + 1f)); scale = .5f / root;
            y = root * .5f; z = (m[7] + m[5]) * scale;
            x = (m[3] + m[1]) * scale; w = (m[6] - m[2]) * scale;
        }
        float norm = y * y;
        norm += x * x; norm += z * z; norm += w * w;
        norm = MathF.Sqrt(norm);
        return new(x / norm, y / norm, z / norm, w / norm);
    }
}
