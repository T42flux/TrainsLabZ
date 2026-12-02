using System.Buffers.Binary;
using System.Text;

namespace TrainzLab.Engine;

internal static class NativeVehicleNumberField98
{
    // Vehicle11's first archive pass, ANG1 0x54a000 / 0x535534. The
    // variable CString begins 61 bytes after the actual TrackCoordinate.
    internal const int FromCoordinate = 61;

    internal static ReadOnlySpan<byte> Read(ReadOnlySpan<byte> body, int coordinate)
    {
        if (body.Length < sizeof(uint) || BinaryPrimitives.ReadUInt32LittleEndian(body) != 11) return default;
        int start = checked(coordinate + FromCoordinate);
        if ((uint)start > (uint)body.Length)
            throw new InvalidDataException("Vehicle11 has no bounded original running number.");
        var remainder = body[start..];
        _ = NativeRunningNumberArchive129.ReadPresent(remainder, out int size);
        return remainder[..size];
    }

    internal static string Logical(ReadOnlySpan<byte> field) =>
        Encoding.Latin1.GetString(NativeRunningNumberArchive129.ReadPresent(field, out _));

    internal static byte[] Encode(string value)
    {
        if (value.Length >= ushort.MaxValue || value.Any(c => c is '\0' or > (char)byte.MaxValue))
            throw new InvalidDataException("The edited running number exceeds the original CString format.");
        // The original stock writer emits an allocated CString with a terminal
        // NUL even for its empty logical number.
        var field = new byte[sizeof(uint) + value.Length + 1];
        BinaryPrimitives.WriteInt32LittleEndian(field, value.Length + 1);
        Encoding.Latin1.GetBytes(value, field.AsSpan(sizeof(uint)));
        return field;
    }
}
