using System;
using System.IO;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>The native Track Objects MOJunction constructor, with no primary window.</summary>
internal static class SurveyorManualJunctionWire98
{
    internal const uint Tag = 0x6a6e4f62;
    internal static readonly SurveyorNativeKuid SwitchLever = new(100553, uint.MaxValue);
    internal static readonly SurveyorNativeKuid QrPointMotor = new(28155, 46415);

    internal static bool Supports(SurveyorNativeKuid asset) => asset == SwitchLever || asset == QrPointMotor;

    internal static bool IsRecord(byte[] bytes, SurveyorNativeRecord row)
    {
        if (row.Tag != Tag || row.PayloadLength != 67 || bytes[row.PayloadOffset + 48] != 0)
            return false;
        try
        {
            var frame = SurveyorJunctionWire25.Read(bytes.AsSpan(row.Offset, 87));
            return IsManual(frame, bytes[row.PayloadOffset + 38] >= 128);
        }
        catch (InvalidDataException) { return false; }
    }

    internal static byte[] Create(SurveyorNativeKuid asset, uint id, SurveyorNativeCoordinate position,
        byte layer, uint handle, float distance, bool forward)
    {
        byte[] prefix = new byte[44];
        NativeBytes.U32(prefix, 0, 4);
        NativeBytes.U32(prefix, 4, Colour(asset));
        prefix[9] = 1;
        position.Bytes().CopyTo(prefix, 10);
        prefix[38] = layer;
        NativeBytes.U32(prefix, 39, 1);
        var frame = new SurveyorJunctionWire25(id, asset.Content, asset.PackedUser, prefix,
            false, 0, 0, handle, BitConverter.SingleToUInt32Bits(distance), forward, 0, 0);
        if (!IsManual(frame, layer >= 128))
            throw new ArgumentException("The manual MOJunction resource, layer or TrackCoordinate is invalid.");
        return frame.Encode();
    }

    internal static bool IsManual(SurveyorJunctionWire25 frame, bool session)
    {
        var prefix = frame.MapObjectPrefix;
        // The factory writes the same no-window wire for installed legacy junction resources.
        // Presence and type of a new owner are checked by the loaded palette and projection.
        if (new SurveyorNativeKuid(frame.Content, frame.PackedUser).IsNullResource97f11 || prefix.Length != 44 ||
            frame.Id >= 1000000 || frame.HasPrimaryWindow || frame.Policy != 0 || frame.SecondaryPolicy != 0 ||
            frame.Handle >= int.MaxValue || !float.IsFinite(BitConverter.UInt32BitsToSingle(frame.DistanceBits)) ||
            BitConverter.UInt32BitsToSingle(frame.DistanceBits) < 0 ||
            NativeBytes.U32(prefix, 0) != 4 || NativeBytes.U32(prefix, 4) != Colour(new(frame.Content, frame.PackedUser)) ||
            prefix[8] != 0 || prefix[9] != 1 || NativeBytes.U32(prefix, 26) != 0 ||
            NativeBytes.U32(prefix, 30) != 0 || NativeBytes.U32(prefix, 34) != 0 ||
            NativeBytes.U32(prefix, 39) != 1 || prefix[43] != 0)
            return false;

        byte layer = prefix[38];
        var position = SurveyorNativeCoordinate.Read(prefix, 10);
        return (session ? layer is >= 128 and < 192 : layer < 64) &&
            position.X is >= 0 and < 720 && position.Y is >= 0 and < 720 && float.IsFinite(position.Z);
    }

    private static uint Colour(SurveyorNativeKuid asset) => asset == QrPointMotor ? 0xff0000ffu : 0xff000000u;
}
