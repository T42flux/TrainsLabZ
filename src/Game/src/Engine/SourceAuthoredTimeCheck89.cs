using System.Globalization;

namespace TrainzLab.Engine;

internal static class SourceAuthoredTimeCheck89
{
    internal static double Seconds(float sourceFraction)
    {
        float day = sourceFraction + .5f;
        if (day >= 1f) day -= 1f;
        return day * 86400d;
    }

    internal static bool Evaluate(double timeOfDaySeconds, string text)
    {
        var (hours, minutes, seconds) = ReadTime(text);
        return (float)(timeOfDaySeconds / 86400d) >= Threshold(hours, minutes, seconds);
    }

    internal static (string Time, float Threshold) Parse(string text)
    {
        var (hours, minutes, seconds) = ReadTime(text);
        return (string.Create(CultureInfo.InvariantCulture, $"{hours:00}:{minutes:00}:{seconds:00}"),
            Threshold(hours, minutes, seconds));
    }

    private static (int Hours, int Minutes, int Seconds) ReadTime(string text)
    {
        ReadOnlySpan<char> parts = text;
        int end = text.IndexOf('\0');
        if (end >= 0) parts = parts[..end];
        int hours = Math.Clamp(ReadPart(ref parts), 0, 23);
        int minutes = Math.Max(ReadPart(ref parts), 0);
        int seconds = Math.Clamp(ReadPart(ref parts), 0, 59);
        // The original assigns 59 to hours when its minute field is over 59.
        if (minutes > 59) hours = 59;
        return (hours, minutes, seconds);
    }

    private static int ReadPart(ref ReadOnlySpan<char> parts)
    {
        while (!parts.IsEmpty && parts[0] == ':') parts = parts[1..];
        int separator = parts.IndexOf(':');
        if (separator < 0)
        {
            int last = ReadInteger(parts);
            parts = default;
            return last;
        }
        int value = ReadInteger(parts[..separator]);
        parts = parts[(separator + 1)..];
        return value;
    }

    private static float Threshold(int hours, int minutes, int seconds)
        => hours / 24f + minutes / 1440f + seconds / 86400f;

    internal static int ReadInteger(ReadOnlySpan<char> text)
    {
        // Original Str::ToInt uses ARM32 Bionic atoi's decimal prefix and signed saturation.
        int index = 0;
        while (index < text.Length && text[index] is ' ' or >= '\t' and <= '\r') index++;
        bool negative = index < text.Length && text[index] == '-';
        if (index < text.Length && text[index] is '-' or '+') index++;
        long limit = negative ? -(long)int.MinValue : int.MaxValue;
        long result = 0;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            result = result * 10 + (text[index++] - '0');
            if (result > limit) return negative ? int.MinValue : int.MaxValue;
        }
        return (int)(negative ? -result : result);
    }
}
