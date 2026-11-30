#if TRAINZLAB_SURVEYOR_90S1
using System.Text;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal static class TrackPriorityMarkerState98
{
    internal const string Property = "TrackPriorityMarker.track-priority";
    internal const string Title = "Track Priority";
    internal const string Prompt = "Select a priority rating for this track:";
    internal static readonly string[] Options = ["1", "2", "3"];
    private const int ScriptFlag = 28;
    private const int ScriptStart = 29;
    private const int HeaderSize = 16;

    internal static bool IsPriorityMarker(SurveyorNativeKuid key) =>
        key.Content == 10190 && key.PackedUser == unchecked((uint)-3);

    private static int ScriptLength(byte[] record)
    {
        if (record.Length < ScriptStart || record[ScriptFlag] > 1)
            throw new InvalidDataException("Invalid Priority Marker MapObject header.");
        if (record[ScriptFlag] == 0) return 0;
        NativeBytes.Bounds(record, ScriptStart, HeaderSize);
        int length = checked(HeaderSize + NativeBytes.Size(NativeBytes.U32(record, ScriptStart + 12)));
        NativeBytes.Bounds(record, ScriptStart, length);
        _ = new SurveyorNativeConfig(record.AsSpan(ScriptStart, length).ToArray());
        return length;
    }

    private static (int Start, int End, int Value) Field(byte[] record, int scriptLength)
    {
        int end = checked(ScriptStart + scriptLength);
        (int Start, int End, int Value) result = default;
        for (int offset = ScriptStart + HeaderSize; offset < end;)
        {
            int size = NativeBytes.Size(NativeBytes.U32(record, offset));
            int next = checked(offset + 4 + size);
            int nameLength = record[offset + 4];
            string name = Encoding.UTF8.GetString(record, offset + 5, nameLength - 1);
            int kind = offset + 5 + nameLength;
            if (string.Equals(name, Property, StringComparison.OrdinalIgnoreCase))
            {
                if (result.Start != 0 || record[kind] != 1 || next - kind != 5)
                    throw new InvalidDataException("Invalid or duplicate original Track Priority field.");
                result = (offset, next, kind + 1);
            }
            offset = next;
        }
        return result;
    }

    internal static uint? Read(byte[] record)
    {
        var field = Field(record, ScriptLength(record));
        if (field.Start == 0) return null;
        uint value = NativeBytes.U32(record, field.Value);
        if (value > 3) throw new InvalidDataException("Track Priority is outside its source list.");
        return value;
    }

    internal static byte[] Set(byte[] record, uint priority)
    {
        if (priority is < 1 or > 3) throw new ArgumentOutOfRangeException(nameof(priority));
        int length = ScriptLength(record);
        var field = Field(record, length);
        if (field.Start != 0)
        {
            var updated = (byte[])record.Clone();
            NativeBytes.U32(updated, field.Value, priority);
            return updated;
        }

        byte[] name = Encoding.ASCII.GetBytes(Property + '\0');
        int size = 6 + name.Length + 4;
        var chunk = new byte[size];
        NativeBytes.U32(chunk, 0, (uint)(size - 4));
        chunk[4] = checked((byte)name.Length);
        name.CopyTo(chunk, 5);
        chunk[5 + name.Length] = 1;
        NativeBytes.U32(chunk, 6 + name.Length, priority);
        byte[] script = length == 0 ? new byte[HeaderSize + size] : new byte[length + size];
        if (length == 0)
        {
            "ACS$"u8.CopyTo(script);
            NativeBytes.U32(script, 4, 1);
        }
        else record.AsSpan(ScriptStart, length).CopyTo(script);
        chunk.CopyTo(script, Math.Max(length, HeaderSize));
        NativeBytes.U32(script, 12, (uint)(script.Length - HeaderSize));
        return ReplaceScript(record, length, script);
    }

    internal static byte[] Remove(byte[] record, bool retainEmptyOwner)
    {
        int length = ScriptLength(record);
        var field = Field(record, length);
        if (field.Start == 0) return record;
        int size = field.End - field.Start;
        if (!retainEmptyOwner && length == HeaderSize + size)
            return ReplaceScript(record, length, []);
        byte[] script = record.AsSpan(ScriptStart, length).ToArray();
        script = NativeBytes.Replace(script, field.Start - ScriptStart, size, []);
        NativeBytes.U32(script, 12, (uint)(script.Length - HeaderSize));
        return ReplaceScript(record, length, script);
    }

    private static byte[] ReplaceScript(byte[] record, int oldLength, byte[] script)
    {
        var updated = NativeBytes.Replace(record, ScriptStart, oldLength, script);
        updated[ScriptFlag] = script.Length == 0 ? (byte)0 : (byte)1;
        NativeBytes.U32(updated, 16, checked((uint)updated.Length - 20));
        return updated;
    }

    internal static void RestoreGraph(SceneAssets assets, NativeTrackGraphContext graph)
    {
        if (assets.NativeRemainingPlan93 is not { } plan) return;
        foreach (var item in plan.Scenery.Actors.Values)
        {
            var actor = item.Actor;
            if (!IsPriorityMarker(actor.Resource) ||
                (item.ResolvedCoordinate ?? actor.Coordinate) is not { Edge: >= 0 } coordinate ||
                Read(actor.Record.Capture()) is not uint value || value == 0) continue;
            graph.Lookup(checked((uint)coordinate.Edge)).Category = value;
        }
    }
}
#endif
