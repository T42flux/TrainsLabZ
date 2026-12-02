internal static partial class Build98AndroidClassicSafProbe
{
    private static void BoardFontChecks(string boards, string fonts, string mixed, string output, Action<string, Action> check)
    {
        string stock = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_STOCK")!;
        const string board = "8123456:197172:2", signal = "8123456:197173:2";
        string[] keys = ["8123456:197171:2", board, signal];
        var oracle = JsonNode.Parse(File.ReadAllBytes(Path.Combine(fonts, "fixture.json")))!;
        foreach (var choice in new[] { ("plain", false), ("plain.cdp2", false), ("mixed-owners", true), ("mixed.cdp2", true) })
        {
            check("Android picker installs no-limit board and signal " + choice.Item1, () =>
            {
                var (name, fixedPlate) = choice;
                bool document = name.EndsWith(".cdp2", StringComparison.Ordinal);
                string source = Path.Combine(fixedPlate ? mixed : boards, name);
                string[] before = BakedSnapshot(source);
                string root = Path.Combine(output, "board-font-" + name);
                string user = Path.Combine(root, "UserData");
                var picker = new PickerActivity(root);
                if (document) picker.Document(source); else picker.Folder(source);
                string inbox = Path.Combine(user, "editing", "kuid-inbox");
                Require(Directory.EnumerateFiles(inbox, "*.tlkuid").Count() == 1 &&
                    TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows.Count == 0,
                    "The mixed Track Objects choice did not stage one package until restart.");
                BakedStartup("Android", stock, user);
                var rows = TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows;
                Require(rows.Count == keys.Length && keys.All(key => rows.Any(row => row.Kuid == key && row.Kind == "trackside")),
                    "Track Objects did not publish the three exact owners.");
                string local = Path.Combine(user, "local");
                string boardConfig = Path.Combine(local, OriginalPrefix(board), "config.chump");
                string sourceConfig = Path.Combine(fixedPlate ? Path.Combine(mixed, "mixed-owners") : Path.Combine(boards, "plain"),
                    OriginalPrefix(board), "config.chump");
                var native = new TrainzLab.Engine.Surveyor.Native.SurveyorNativeConfig(File.ReadAllBytes(boardConfig));
                Require(FileHash(boardConfig) == FileHash(sourceConfig) && native.ReadText("kind") == "mospeedboard" &&
                    (fixedPlate ? native.Fields.Any(field => field.Name == "___" && field.Kind == 5 && field.Value.Length == 0)
                                : native.Fields.All(field => field.Name != "___")), "The original Classic board config or separator changed.");
                JsonNode Asset(string key) => JsonNode.Parse(File.ReadAllBytes(Path.Combine(local, "converted",
                    key.Replace(':', '-'), "asset.json")))!;
                var data = Asset(board)["trackside"]!;
                Require(rows.Single(row => row.Kuid == board).Name == "Authored Crossing Board" &&
                    BitConverter.SingleToUInt32Bits(data["offset"]!.GetValue<float>()) == 0x3ed00001u &&
                    !data.AsObject().ContainsKey("speedMps") && !data.AsObject().ContainsKey("signal"),
                    "The board acquired a restriction or its signed offset changed.");
                if (fixedPlate)
                {
                    var asset = Asset(signal);
                    string image = asset["materials"]![0]!["texture"]!.GetValue<string>()["addons/".Length..];
                    var decoded = StbImageSharp.ImageResult.FromMemory(File.ReadAllBytes(Path.Combine(local, image)),
                        StbImageSharp.ColorComponents.RedGreenBlueAlpha);
                    var signalData = asset["trackside"]!["signal"]!;
                    int[] lamps = [9, 2];
                    Require(decoded.Width == oracle["width"]!.GetValue<int>() && decoded.Height == oracle["height"]!.GetValue<int>() &&
                        Convert.ToHexString(SHA256.HashData(decoded.Data)).ToLowerInvariant() == oracle["rgbaSha256"]!.GetValue<string>() &&
                        signalData["lights"]!.AsArray().Select(row => row!["index"]!.GetValue<int>()).SequenceEqual(lamps) &&
                        signalData["aspects"]!["0"]!.AsArray().Select(row => row!.GetValue<int>()).SequenceEqual(lamps),
                        "The fixed signal plate pixels or native lamp/aspect order changed.");
                    foreach (var member in oracle["originals"]!["fixed-plate"]!.AsObject())
                        Require(FileHash(Path.Combine(local, OriginalPrefix(signal), member.Key)) == member.Value!.GetValue<string>(),
                            "The fixed plate lost an exact original member.");
                }
                Require(BakedSnapshot(source).SequenceEqual(before), "The importer changed its selected source.");
            });
        }

        foreach (var (name, diagnostic) in new (string, string)[]
        {
            ("active-trigger", "crossing trigger needs its own runtime receiver"),
            ("nonempty-separator", "runtime support: ___"), ("wrong-separator-kind", "runtime support: ___"),
            ("surveyor-only", "runtime support: surveyor-only"),
        })
        foreach (bool document in new[] { false, true })
        {
            string input = document ? name + ".cdp2" : name;
            RejectBoardFont(Path.Combine(boards, input), input, diagnostic, document);
        }
        RejectBoardFont(Path.Combine(fonts, "active-name"), "active-name", "world text renderer", false);
        RejectBoardFont(Path.Combine(fonts, "unrelated-anchor"), "unrelated-anchor", "unique a.light attachment", false);
        RejectBoardFont(Path.Combine(fonts, "invalid-style"), "invalid-style", "three finite RGB", false);

        void RejectBoardFont(string source, string name, string diagnostic, bool document)
        {
            check("Android picker refuses unsupported or malformed board/font " + name, () =>
            {
                string[] before = BakedSnapshot(source);
                string root = Path.Combine(output, "board-font-" + name);
                string user = Path.Combine(root, "UserData");
                string inbox = Path.Combine(user, "editing", "kuid-inbox");
                var picker = new PickerActivity(root);
                Refuses(() => { if (document) picker.Document(source); else picker.Folder(source); }, diagnostic);
                Require((!Directory.Exists(inbox) || !Directory.EnumerateFileSystemEntries(inbox).Any()) &&
                    TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows.Count == 0 &&
                    BakedSnapshot(source).SequenceEqual(before), "An invalid selection left partial staged content or changed source.");
            });
        }
    }
}
