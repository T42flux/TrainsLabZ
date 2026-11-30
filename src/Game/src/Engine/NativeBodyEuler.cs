using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original 0xb02f9c Euler service and its matrix producers.
/// Trigonometry is an explicit owning service because the Android libm
/// rounding policy is separate from these recovered float operations.</summary>
public static class NativeBodyEuler
{
    public static Quaternion FromAngles(Vector3 angles, Func<float,float> sin, Func<float,float> cos)
    {
        var x = Axis(angles.X, 0, 0, sin, cos);
        var y = Axis(0, angles.Y, 0, sin, cos);
        var z = Axis(0, 0, angles.Z, sin, cos);
        return NativeBodyOrientation.FromMatrix(MatrixMultiply(MatrixMultiply(z, y), x));
    }

    private static float[] Axis(float x, float y, float z, Func<float,float> sin, Func<float,float> cos)
    {
        float sx = x == 0 ? 0 : sin(x), cx = x == 0 ? 1 : cos(x);
        float sy = y == 0 ? 0 : sin(y), cy = y == 0 ? 1 : cos(y);
        float sz = z == 0 ? 0 : sin(z), cz = z == 0 ? 1 : cos(z);
        // Translate the original register operations, including identity terms
        // that preserve signed zero. Do not substitute half-angle quaternions.
        float s10 = sy * cz, s11 = sy * sz;
        float s14 = s10 * sx; s14 += cx * sz;
        float s15 = s11 * sx; s15 = cx * cz - s15;
        float s13 = sx * cy, s23 = cy * cz, s0 = -(cy * sz);
        float s5 = s13 * 0f, s6 = 0f * s14, s7 = s15 * 0f;
        float s8 = s13 * 0f, s9 = s13 * 1f;
        float s12 = 1f * s14;
        float a = s11 * cx; a += sx * cz;
        float b = s10 * cx; b = sx * sz - b;
        float m0 = 0f * s14, m3 = s15 * 0f, m4 = s15 * 1f;
        s5 = 0f * sy - s5; s6 += 0f * s23; s7 += 0f * s0;
        s8 = 1f * sy - s8; s9 = 0f * sy - s9;
        m0 += 1f * s23; s12 += 0f * s23; m3 += 1f * s0; m4 += 0f * s0;
        float c = cx * cy;
        s6 += 1f * b; s5 += c * 1f; s7 += a * 1f;
        s8 += c * 0f; s9 += c * 0f; m0 += 0f * b; s12 += 0f * b;
        m3 += a * 0f; m4 += a * 0f;
        return new[]{m0, s12, s6, m3, m4, s7, s8, s9, s5};
    }

    private static float[] MatrixMultiply(float[] a, float[] b)
    {
        var result = new float[9];
        for (int row=0; row<3; row++)
            for (int col=0; col<3; col++)
            {
                float value = a[3+col] * b[row*3+1];
                value += a[col] * b[row*3];
                value += a[6+col] * b[row*3+2];
                result[row*3+col] = value;
            }
        return result;
    }
}
