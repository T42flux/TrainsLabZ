namespace TrainzLab.Engine;

/// <summary>Lossless pages of the original73x73RGBA8 weight fields. Fewer array
/// layers avoid per-layer GPU allocation overhead without changing a texel.</summary>
public readonly record struct GroundWeightAtlas922(int Fields,int Columns,int Rows,int Pages)
{
    public const int FieldSize = 73;
    public int FieldsPerPage => Columns * Rows;
    public int Width => Columns * FieldSize;
    public int Height => Rows * FieldSize;
    public static GroundWeightAtlas922 Create(int fields)
    {
        if (fields < 1) throw new ArgumentOutOfRangeException(nameof(fields));
        //584x584fits the guaranteed GLES3texture-size floor, with exact field
        // edges. Actual array-layer capacity is still checked by the GL owner.
        int columns = Math.Min(fields,8);
        int rows = Math.Min(1+(fields-1)/columns,8);
        int perPage = columns * rows;
        return new(fields,columns,rows,1+(fields-1)/perPage);
    }
    public void CopyField(int field,ReadOnlySpan<byte> rgba,Span<byte> page)
    {
        if ((uint)field >= (uint)Fields || rgba.Length != FieldSize*FieldSize*4 ||
            page.Length != Width*Height*4)
            throw new ArgumentException("Invalid original ground-weight field/page.");
        int tile = field % FieldsPerPage;
        int x = tile % Columns * FieldSize, y = tile / Columns * FieldSize;
        for (int row=0;row<FieldSize;row++)
            rgba.Slice(row*FieldSize*4,FieldSize*4).CopyTo(
                page.Slice(((y+row)*Width+x)*4,FieldSize*4));
    }
}
