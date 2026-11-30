using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

internal enum DriverScheduleEdit98 { None, Append, Replace }

internal static class SourceDriverSchedule98
{
    internal static DriverScheduleEdit98 SelectEdit(JsonElement properties, bool hasQueue)
    {
        var options = CompiledSessionProperties83.Find(properties, "s_options") ?? default;
        bool classic = CompiledSessionProperties83.Flag(options, "option1", true);
        bool replace = CompiledSessionProperties83.Flag(options, "option2");
        bool append = CompiledSessionProperties83.Flag(options, "option3");
        bool active = CompiledSessionProperties83.Flag(options, "option4");
        classic |= !replace && !append && !active;
        if (!(classic && !hasQueue || replace || append || active && hasQueue)) return DriverScheduleEdit98.None;
        return replace || active ? DriverScheduleEdit98.Replace : DriverScheduleEdit98.Append;
    }

    internal static IEnumerable<(string Hour, string Minute)> ReadInputTableTimes(IEnumerable<JsonElement> inputTables)
    {
        foreach (var input in inputTables)
        {
            if (CompiledSessionProperties83.Find(input, "library") is not { ValueKind: JsonValueKind.Object } library)
                continue;
            foreach (int index in Enumerable.Range(0, library.EnumerateObject().Count()))
            {
                string row = library.TryGetProperty(index.ToString(CultureInfo.InvariantCulture), out var value)
                    ? DriverAssignment.Scalar(value) : "";
                string[] tokens = row.Split(',');
                if (tokens[0].Trim(' ') != "time") continue;
                if (tokens.Length < 3) throw new InvalidDataException("Original InputTable time row has no hour/minute.");
                yield return (tokens[1].Trim(' '), tokens[2].Trim(' '));
            }
        }
    }
}
