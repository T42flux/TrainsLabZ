#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Backend25;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

internal static class SurveyorCompoundExternalJoin98
{
    internal static (uint[] Spans, bool Installed) ReadMoveOwners(byte[] bytes, SurveyorNativeRecord row)
    {
        if (!SurveyorCompositeObs98.IsSupportedTag(row.Tag))
            throw new ArgumentException("Expected a compound actor.", nameof(row));
        var common = SurveyorObsLayerAuthority25.Read(bytes, row);
        if (bytes[row.PayloadOffset + 8] == 0)
            return (SurveyorCompositeObs98.OwnedSpans(
                bytes.AsSpan(row.Offset, 20 + row.PayloadLength).ToArray(), row.Asset), false);

        // The actual MapObject4 authority has already consumed and validated
        // the installed ACS$ script section and Actor1 name.
        int end = checked(row.PayloadOffset + row.PayloadLength);
        int nameLength = NativeBytes.Size(NativeBytes.U32(bytes, common.LayerOffset + 1), 1024 * 1024);
        int suffix = checked(common.LayerOffset + 5 + nameLength);
        if (suffix > end - 12 || NativeBytes.U32(bytes, suffix) != 0)
            throw new InvalidDataException("The installed compound has no supported carried-track suffix.");
        int nodes = NativeBytes.Size(NativeBytes.U32(bytes, suffix + 4), (end - suffix - 12) / 4);
        int spanCountAt = checked(suffix + 8 + nodes * 4);
        int count = NativeBytes.Size(NativeBytes.U32(bytes, spanCountAt), (end - spanCountAt - 4) / 4);
        var spans = new uint[count];
        var seen = new HashSet<uint>();
        for (int i = 0; i < count; i++)
        {
            uint id = NativeBytes.U32(bytes, spanCountAt + 4 + i * 4);
            if (id == uint.MaxValue || !seen.Add(id))
                throw new InvalidDataException("The installed compound has an invalid carried-track owner list.");
            spans[i] = id;
        }
        return (spans, true);
    }

    internal static bool NormalizePose(byte[] original, SurveyorNativeRecord before,
        byte[] edited, SurveyorNativeRecord after)
    {
        if (!SurveyorCompositeObs98.IsSupportedTag(before.Tag)) return false;
        var source = SurveyorObsLayerAuthority25.Read(original, before);
        var current = SurveyorObsLayerAuthority25.Read(edited, after);
        if (before.Tag != after.Tag || before.Id != after.Id || before.Asset != after.Asset ||
            before.PayloadLength != after.PayloadLength || source.LayerOffset - before.Offset != current.LayerOffset - after.Offset)
            throw new InvalidDataException("Compound pose edited the original actor identity or record layout.");
        _ = ReadMoveOwners(original, before);
        // Original pose setter preserves roll, pitch, ACS$ and the carried
        // references. Normalize the exact serialized position and yaw only.
        original.AsSpan(source.LayerOffset - 28, 20).CopyTo(edited.AsSpan(current.LayerOffset - 28, 20));
        return true;
    }
}

public sealed partial class SurveyorS1Source
{
    internal (uint[] Spans, bool Installed) CompoundMoveOwners98(uint id)
    {
        Ready();
        return SurveyorCompoundExternalJoin98.ReadMoveOwners(_bytes, Parse(_bytes).Record(id));
    }
}
#endif
