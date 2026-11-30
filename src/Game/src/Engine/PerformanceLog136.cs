using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Transport for the existing one-second CPU sample. Not GPU timing.</summary>
internal static class PerformanceLog136
{
    internal static void Emit<T>(T sample)
    {
        // Keep each logcat record below its payload limit, even when the source
        // sample gains fields. Reassemble numbered parts with the same id.
        string json=JsonSerializer.Serialize(sample);
        int id=System.Threading.Interlocked.Increment(ref _sequence);
        const int size=768; // <=3072 UTF8 bytes, including escaped unicode worst case.
        int parts=(json.Length+size-1)/size;
        for(int part=0;part<parts;part++)
            Console.WriteLine($"TrainzLab.Perf136 cpu sample={id} part={part+1}/{parts} {json.Substring(part*size,Math.Min(size,json.Length-part*size))}");
    }
    private static int _sequence;
}
