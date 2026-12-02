using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

string input = args.Single();
using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(input, "fixture.json")));
int passed = 0;
foreach (var row in manifest.RootElement.EnumerateArray())
{
    string name = row.GetProperty("case").GetString()!;
    string? reason = row.GetProperty("reason").GetString();
    var source = File.ReadAllBytes(Path.Combine(input, name + ".im"));
    try
    {
        var parts = ClassicStaticIm98.Read(source, name);
        if (reason is not null) throw new Exception("Expected rejection: " + name);
        var goldens = row.GetProperty("parts").EnumerateArray().ToArray();
        if (parts.Length != goldens.Length) throw new Exception("Part count differs: " + name);
        var bankParts = new (ClassicStaticIm98.Part Geometry, int MaterialIndex, string Name)[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            string materialDigest = Convert.ToHexString(SHA256.HashData(parts[i].Material.Span)).ToLowerInvariant();
            if (parts[i].ChunkId != goldens[i].GetProperty("id").GetUInt32() || materialDigest != goldens[i].GetProperty("matlSha256").GetString())
                throw new Exception("Part identity, order or source MATL body differs: " + name);
            bankParts[i] = (parts[i], goldens[i].GetProperty("materialId").GetInt32(), goldens[i].GetProperty("name").GetString()!);
        }
        var packed = ClassicStaticIm98.Pack(bankParts);
        if (!packed.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(input, name + ".tlcm"))))
            throw new Exception("Portable geometry differs from the host writer: " + name);
        Console.WriteLine($"PASS {name} {parts.Length} parts, {packed.Length} identical host TLCM bytes");
    }
    catch (InvalidDataException invalid) when (reason is not null && invalid.Message.Contains(reason, StringComparison.Ordinal) &&
        invalid.Message.Contains(name, StringComparison.Ordinal))
    {
        Console.WriteLine("PASS " + invalid.Message);
    }
    passed++;
}
var sample = ClassicStaticIm98.Read(File.ReadAllBytes(Path.Combine(input, "two-asymmetric-parts-v101.im")), "budget")[0];
// Reusing one geometry part does not bypass the portable bank's total budget.
var large = sample with { Vertices = new float[32 * 1024] };
try
{
    _ = ClassicStaticIm98.Pack(Enumerable.Repeat((large, 0, "Budget probe"), 600).ToArray());
    throw new Exception("Prepared bank exceeded the output ceiling");
}
catch (InvalidDataException invalid) when (invalid.Message.Contains("portable member limit", StringComparison.Ordinal))
{
    Console.WriteLine("PASS packed bank budget with repeated source geometry");
    passed++;
}
using var cancellation = new CancellationTokenSource();
cancellation.Cancel();
try
{
    _ = ClassicStaticIm98.Read(ReadOnlyMemory<byte>.Empty, "cancelled", cancellation.Token);
    throw new Exception("Cancellation was ignored");
}
catch (OperationCanceledException)
{
    Console.WriteLine("PASS canceled before input read or allocation");
    passed++;
}
Console.WriteLine($"{passed} checks passed.");
