using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>
/// Six clip planes extracted from the view-projection matrix. OpenTK matrices
/// are row-vector, and GLSL consumes them as their transpose, so the planes are
/// the row/column combinations of the row-vector matrix (c3 +/- ci).
/// Plane equation: dot(normal, p) + d >= 0 for points inside.
/// </summary>
public struct Frustum
{
    private Vector4 _left, _right, _bottom, _top, _near, _far;

    internal void CopyPlanes(Span<Vector4> destination)
    {
        if(destination.Length<6)throw new ArgumentException("Six clip planes required.",nameof(destination));
        destination[0]=_left;destination[1]=_right;destination[2]=_bottom;
        destination[3]=_top;destination[4]=_near;destination[5]=_far;
    }

    public static Frustum FromViewProj(Matrix4 m)
    {
        Vector4 c0 = m.Column0, c1 = m.Column1, c2 = m.Column2, c3 = m.Column3;
        return new Frustum
        {
            _left = c3 + c0,
            _right = c3 - c0,
            _bottom = c3 + c1,
            _top = c3 - c1,
            _near = c3 + c2,
            _far = c3 - c2,
        };
    }

    public bool IntersectsAabb(Vector3 min, Vector3 max)
    {
        return Test(_left) && Test(_right) && Test(_bottom) &&
               Test(_top) && Test(_near) && Test(_far);

        bool Test(Vector4 p)
        {
            // Most-positive corner along the plane normal; if it is behind the
            // plane the whole box is outside.
            var v = new Vector3(
                p.X >= 0 ? max.X : min.X,
                p.Y >= 0 ? max.Y : min.Y,
                p.Z >= 0 ? max.Z : min.Z);
            return p.X * v.X + p.Y * v.Y + p.Z * v.Z + p.W >= 0f;
        }
    }
}
