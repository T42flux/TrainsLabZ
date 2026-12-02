using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using TrainzLab.Assets;

internal static class Build98ClassicTextConsistProbe
{
    private static int Main(string[] args)
    {
        string output = args[1];
        string source = Environment.GetEnvironmentVariable("B98_CLASSIC_TEXT_CONSIST")!;
        string state = Path.Combine(output, "state", "UserData");
        string[] paths = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
        Exception? failure = null;
        try
        {
            ClassicSourceImports98.QueueFolder(state, Path.GetFileName(source), paths.Select(path =>
                (Path.GetRelativePath(source, path).Replace('\\', '/'), (Func<Stream>)(() => File.OpenRead(path)))));
        }
        catch (Exception error) { failure = error; }
        string queue = Path.Combine(state, "editing", "kuid-inbox");
        var packages = Directory.Exists(queue) ? Directory.GetFiles(queue, "*.tlkuid") : Array.Empty<string>();
        File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
        {
            passed = failure is null && packages.Length == 1, source, packages,
            assembly = typeof(ClassicSourceImports98).Assembly.Location, error = failure?.ToString()
        }, new JsonSerializerOptions { WriteIndented = true }));
        return failure is null && packages.Length == 1 ? 0 : 1;
    }
}
