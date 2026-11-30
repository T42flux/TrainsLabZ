using System.Text;

namespace TrainzLab.Engine;

internal sealed record SourceMenuItem98<T>(byte[] Caption, T Value, bool IsChild = false,
    SourceMenuItem98<T>[]? Group = null)
{
    internal SourceMenuItem98(string caption, T value, bool isChild = false)
        : this(Encoding.UTF8.GetBytes(caption), value, isChild) { }

    internal string Text => Encoding.UTF8.GetString(Caption);
}

internal static class SourceMenuSubdivision98
{
    // 0x2f838c operates on the stored UTF-8 bytes and retains the source row identity.
    internal static SourceMenuItem98<T>[] Apply<T>(IReadOnlyList<SourceMenuItem98<T>> source, bool sort = true)
    {
        const int rowLimit = 25, retainedChildLimit = 11, maxGroupLength = 27;
        var sorted = source.Where(row => row.Caption.Length != 0 && row.Caption[0] != '.').ToArray();
        if (!sort && sorted.Length < rowLimit) return source.ToArray();

        // The original swaps as it compares each pair. A stable sort would change case ties.
        for (int i = 0; i < sorted.Length - 1; i++)
        for (int j = i + 1; j < sorted.Length; j++)
            if (Compare(sorted[i].Caption, sorted[j].Caption) > 0)
                (sorted[i], sorted[j]) = (sorted[j], sorted[i]);

        if (sorted.Length < rowLimit) return sorted;
        var children = sorted.Where(row => row.IsChild).ToArray();
        bool keepChildren = children.Length < retainedChildLimit;
        var pending = keepChildren ? sorted.Where(row => !row.IsChild).ToArray() : sorted;
        var result = new List<SourceMenuItem98<T>>();
        if (keepChildren) result.AddRange(children);
        int columns = rowLimit - result.Count;
        int groups = (pending.Length + columns - 1) / columns;
        int step = (pending.Length + groups - 1) / groups;
        int start = 0, boundary = step, end = 0;
        while (end < pending.Length)
        {
            end++;
            if (end < pending.Length && end <= boundary && end - start <= maxGroupLength) continue;
            int cut = end;
            if (end < pending.Length)
            {
                while (cut > start + 1 && pending[cut - 1].Caption[0] == pending[cut].Caption[0]) cut--;
                if (cut <= start + 1) cut = end;
            }
            byte first = pending[start].Caption[0], last = pending[cut - 1].Caption[0];
            // Native's %c format keeps one byte even when the first character spans several.
            byte[] caption = first == last ? [first, 32, 62] : [first, 32, 45, 32, last, 32, 62];
            result.Add(new(caption, default!, true, pending[start..cut]));
            start = end = cut;
            boundary += step;
        }
        return result.ToArray();
    }

    private static int Compare(byte[] left, byte[] right)
    {
        for (int i = 0; i < Math.Min(left.Length, right.Length); i++)
        {
            int difference = Fold(left[i]) - Fold(right[i]);
            if (difference != 0) return difference;
        }
        return left.Length - right.Length;
    }

    private static int Fold(byte value) => value is >= (byte)'A' and <= (byte)'Z' ? value + 32 : value;
}
