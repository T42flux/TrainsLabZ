"""Derive a focused Edit Route rule regression from the original UI check."""

import argparse
from pathlib import Path

from prepare_r710_classic_drive_checks98 import ACTIVATION, HERE, replace


def span(source, start, end, updated):
    left = source.index(start)
    right = source.index(end, left)
    return source[:left] + updated + source[right:]


def prepare():
    source = (HERE / "Build98ClassicLocalSessionWindowProbe.cs").read_text(encoding="utf-8-sig")
    source = replace(source, "class Build98ClassicLocalSessionWindowProbe", "class Build98ClassicRouteRuleDraftCheck")
    source = span(source, "    private const string Name", "    public static int Main", """
    private const string Name = "Route rule draft review";
    private const string SiblingName = "Independent session review";
    private const string Layer = "Route draft check layer\\0";
    private const string RuleTitle = "Message Popup";
    private const string RuleMessage = "The yard inspection is complete.";
    private sealed record RuleStamp(string Key, string RuntimeSession, string PropertiesSha);
    private sealed record SaveStamp(string Id, string Folder, string Manifest);
    private sealed record Receipt(int Process, string Assembly, string Map, Dictionary<string, string> Sources,
        int Slot, string LayerSha, string RouteLocatorSha, SaveStamp Session, SaveStamp Sibling, RuleStamp Rule);

""".lstrip("\n"))
    source = span(source, "        bool stockTest", "        string stage", "")
    source = span(source, "        string driverEvidence", "        string saves", "")
    source = span(source, "        PlacedTrain? authoredTrain", "        TrainzLabWindow? window", "        object? evidence = null;\n")
    source = span(source, "            Require(phase", '            AppContext.SetData', """
            Require(phase is "write" or "reopen", "Use write or reopen.");
            Require(File.Exists(stateEvidence) == (phase == "reopen"), "Use fresh writer state or its exact cold reader state.");
            Require(phase != "write" || !Directory.Exists(state), "The writer state must start absent.");
            using var descriptorContent = JsonDocument.Parse(File.ReadAllBytes(descriptor));
            string sourceBundle = Path.Combine(assets, descriptorContent.RootElement.GetProperty("profiles")[0].GetProperty("bundle").GetString()!);
            var hashes = Directory.GetFiles(Path.Combine(sourceBundle, "route"))
                .ToDictionary(path => Path.GetFileName(path), Hash, StringComparer.Ordinal);
            var sourceHashes = Directory.EnumerateFiles(sourceBundle, "*", SearchOption.AllDirectories)
                .ToDictionary(path => Path.GetRelativePath(sourceBundle, path), Hash, StringComparer.Ordinal);
            sourceHashes.Add("route-only descriptor", Hash(descriptor));
            string marker = Path.Combine(saves, map == "northbay-county-ts10" ? "northbay-route-editor98" : "classic-route-editor98-" + map);
""".lstrip("\n"))
    source = replace(source, "            window = new TrainzLabWindow", "            using var activation = new StockActivationGuard();\n            window = new TrainzLabWindow")
    source = replace(source, '            Call(window, "OnLoad");', '            Call(window, "OnLoad");\n            RequireBackground();')
    source = replace(source, "                GLFW.PollEvents();", "                GLFW.PollEvents();\n                RequireBackground();")
    source = span(source, "            void AddRule", "            void Pass", "")
    source = span(source, "            Receipt Read(", "        catch (Exception failure)",
                  (HERE / "Build98ClassicRouteRuleDraftBody98.cs.txt").read_text(encoding="utf-8"))
    source = span(source, "            { passed = error is null", "            new JsonSerializerOptions",
                  "            { passed = error is null, phase, map, step, assets, assemblyHash, checks, evidence, error },\n")
    source = span(source, "    private static NativeTrackCoordinate PlacementFront", "    private static void Require", "")
    source = replace(source, "        => HashBytes(File.ReadAllBytes(path));", """    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }""")
    source = replace(source, "    private static void Show(TrainzLabWindow window)",
                     ACTIVATION + "\n"
                     '    [DllImport("user32.dll")]\n'
                     "    private static extern uint GetWindowThreadProcessId(nint window, out uint process);\n"
                     "    private static void Show(TrainzLabWindow window)")
    source = replace(source, "        int width = (work.Right - work.Left) / 2 - 24;",
                     '        Require(GetWindowThreadProcessId(handle, out uint owner) != 0 && owner == Environment.ProcessId,\n'
                     '            "Cannot locate the owned test window process.");\n'
                     "        ProtectStockWindow(handle);\n"
                     "        int width = (work.Right - work.Left) / 2 - 24;")
    return replace(source, '        int left = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "left"\n'
                           "            ? work.Left + 12 : work.Right - width - 12;",
                   '        int left = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") switch\n'
                   "        {\n"
                   '            "left" => work.Left + 12,\n'
                   '            "center" => work.Left + (work.Right - work.Left - width) / 2,\n'
                   "            _ => work.Right - width - 12\n"
                   "        };")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(prepare(), encoding="utf-8")
