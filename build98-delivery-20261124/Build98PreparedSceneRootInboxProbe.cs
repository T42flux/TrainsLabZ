using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

internal static class Build98PreparedSceneRootInboxProbe
{
    private const string Map = "miniature-import-yard";
    private const string Route = "971234:200001:0";
    private const string Profile = "971234:200002:0";
    private const string Session = "971234-200002";

    public static int Main(string[] args)
    {
        string stock = Path.Combine(args[0], "TrainzResources");
        string source = args[1];
        string state = args[2];
        string output = args[3];
        bool baseline = args[4] == "before";
        bool savedLifecycle = args[4] is "saved" or "saved-ui";
        string inbox = Path.Combine(state, "UserData", "editing", "kuid-inbox");
        string nested = Path.Combine(inbox, "prepared-scenes");
        string direct = Path.Combine(inbox, "chosen-folder");
        string receipt = Path.Combine(source, PreparedRuntimeScenes98.ReceiptName);
        string digest = Hash(receipt);
        var checks = new List<string>();
        string? error = null;
        AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", args[0] + Path.DirectorySeparatorChar);
        try
        {
            if (!savedLifecycle)
            {
                Copy(source, direct);
                Require(!Directory.Exists(nested), "An extra inbox layer was already present.");
                if (!baseline)
                {
                    string raw = Path.Combine(inbox, "independent-raw-scenery");
                    Copy(args[5], raw);
                }
            }
            string view = args[4] == "saved-ui" ? stock : Start();
            Inventory(source, direct);
            if (savedLifecycle)
            {
                if (args[4] == "saved")
                    AssertPair(view);
                using var writer = JsonDocument.Parse(File.ReadAllBytes(args[5]));
                var saveChecks = writer.RootElement.GetProperty("checks").EnumerateArray().ToArray();
                string envelope = saveChecks.Single(check => check.GetProperty("name").GetString() ==
                    "Normal Save writes the authored session edit").GetProperty("facts").GetProperty("envelope").GetString()!;
                var driver = saveChecks.Single(check => check.GetProperty("name").GetString() ==
                    "Save the F2 Driver checkpoint").GetProperty("facts");
                string checkpoint = driver.GetProperty("Path").GetString()!;
                string checkpointHash = driver.GetProperty("Digest").GetString()!;
                Require(writer.RootElement.GetProperty("passed").GetBoolean() && Hash(checkpoint) == checkpointHash,
                    "The exact native editor and F2 writer evidence is required.");
                var before = Members(envelope).ToArray();
                Require(before.Length > 0, "The actual edited session envelope was empty.");
                var retired = args[4] == "saved-ui" ? CompleteWithdrawal() : Withdraw(view);
                Require(retired.Length == 1 && Hash(checkpoint) == checkpointHash && before.SequenceEqual(Members(envelope)),
                    "Route removal changed the real saved Surveyor envelope or F2 Driver checkpoint.");
                Inventory(source, retired[0]);
                Copy(source, direct);
                AssertPair(Start());
                Require(Hash(checkpoint) == checkpointHash && before.SequenceEqual(Members(envelope)),
                    "Direct re-drop changed the real saved editor or Driver bytes.");
                checks.Add("Exact withdrawal and explicit re-drop retain the real edited native envelope and F2 Driver checkpoint");
            }
            else if (baseline)
            {
                Require(view == stock && new ShellMenuModel(view).Routes.All(row => row.Id != Map),
                    "The old startup already recognizes the prepared pair in the ordinary inbox.");
                checks.Add("The ordinary inbox leaves the exact builder output intact and invisible");
                Directory.CreateDirectory(nested);
                Directory.Move(direct, Path.Combine(nested, Path.GetFileName(direct)));
                AssertPair(Start());
                checks.Add("The same route and authored profile register after using the extra nested location");
            }
            else
            {
                AssertPair(view);
                checks.Add("One ordinary Windows startup admits the direct prepared route and its authored profile");
                string archivedRaw = Directory.EnumerateDirectories(Path.Combine(state, "UserData", "editing", "classic-source-imports"))
                    .Select(folder => Path.Combine(folder, "independent-raw-scenery")).Single(Directory.Exists);
                Inventory(args[5], archivedRaw);
                Require(ImportedContentInventory98.Read(view, state).Rows.Any(row => row.Kind == "scenery" && row.Kuid == "8123456:196431:2"),
                    "Prepared scene intake displaced neighboring raw scenery.");
                checks.Add("A raw scenery folder beside the prepared scene installs through its own receiver");

                string duplicate = Path.Combine(nested, Path.GetFileName(direct));
                Copy(source, duplicate);
                Require(Start() == view, "A direct and nested copy of one digest produced a different scene view.");
                AssertPair(view);
                checks.Add("Duplicate direct and nested copies register just one route and one authored profile");

                string malformed = Path.Combine(inbox, "unrelated-scene");
                Directory.CreateDirectory(malformed);
                File.WriteAllText(Path.Combine(malformed, PreparedRuntimeScenes98.ReceiptName), "{");
                File.WriteAllText(Path.Combine(malformed, "package.json"), "ordinary fallback sentinel");
                Require(Start() == view && File.ReadAllText(Path.Combine(malformed, "package.json")) == "ordinary fallback sentinel",
                    "A sibling malformed scene changed the admitted scene or consumed its source.");
                checks.Add("A sibling malformed scene stays in the inbox without affecting the installed view");

                string save = Path.Combine(state, "UserData", "saves", Map, "retained-f2-save.json");
                Directory.CreateDirectory(Path.GetDirectoryName(save)!);
                File.WriteAllText(save, "independent retained user-session bytes");
                string saveHash = Hash(save);
                var retired = Withdraw(view);
                Require(retired.Length == 2 && !Directory.Exists(duplicate) && Hash(save) == saveHash,
                    "Withdrawal lost a duplicate source or changed a user save.");
                foreach (string folder in retired) Inventory(source, folder);
                checks.Add("Exact removal archives both identical sources, retains user saves, and stays removed after another start");
                Copy(source, direct);
                Require(Start() == view, "Explicit re-drop did not restore the same effective scene.");
                AssertPair(view);
                checks.Add("Explicit re-drop restores the same route and profile identity");
                Directory.Move(direct, Path.Combine(nested, Path.GetFileName(direct)));
                Require(Start() == view, "The nested compatibility path changed the scene identity.");
                checks.Add("The established nested Windows transport still resolves the identical view");

                Directory.Move(duplicate, Path.Combine(state, "test-held-nested-source"));
                Require(Start() == stock, "The portable folder selection control still had a loose source.");
                using var sceneStream = new ShortRead(receipt);
                Require(PreparedRuntimeScenes98.TryQueueFolder(state, sceneStream,
                    member => new ShortRead(Path.Combine(source, member)), default), "The portable folder picker refused the matched source.");
                Require(PreparedRuntimeScenes98.Resolve(stock, state) == view, "The portable folder picker changed the exact scene view.");
                AssertPair(view);
                checks.Add("The Android folder receiver accepts the same scene and authored profile through short nonseekable streams");
            }
        }
        catch (Exception failure) { error = failure.ToString(); }

        File.WriteAllText(output, JsonSerializer.Serialize(new
        {
            passed = error is null, baseline, dllSha256 = Hash(typeof(AssetLoader).Assembly.Location),
            digest, checks, error,
        }, new JsonSerializerOptions { WriteIndented = true }));
        return error is null ? 0 : 1;

        string Start()
        {
            string view = PreparedRuntimeScenes98.Resolve(stock, state);
            var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
            startup.Invoke(null, new object[] { view, state });
            return view;
        }

        string[] Withdraw(string view)
        {
            var remove = typeof(PreparedRuntimeScenes98).GetMethod("QueueLibraryRemoval98", BindingFlags.NonPublic | BindingFlags.Static)!;
            string status = (string)remove.Invoke(null, new object[] { view, state, Map, digest })!;
            Require(status.StartsWith("Route removal queued.", StringComparison.Ordinal) && Directory.Exists(direct),
                "The exact withdrawal did not defer to restart.");
            return CompleteWithdrawal();
        }

        string[] CompleteWithdrawal()
        {
            Require(Start() == stock && Start() == stock && !Directory.Exists(direct),
                "Withdrawal restored the dropped scene automatically.");
            return Directory.GetDirectories(Path.Combine(nested, ".retired", digest));
        }

        void AssertPair(string view)
        {
            Require(view != stock && File.ReadAllText(Path.Combine(view, "maps", Map, "prepared-runtime-origin98.json")) == digest,
                "The installed view lost its exact package identity.");
            var model = new ShellMenuModel(view);
            Require(model.Routes.Single(row => row.Id == Map).SourceIdentity == Route &&
                model.Sessions(Map).Single(row => row.AuthoredProfileId == Session) is
                    { Kind: "authored-profile", State: "playable", SourceIdentity: Profile },
                "The normal menus did not register the matched native route and profile as playable.");
        }
    }

    private static void Copy(string source, string target)
    {
        foreach (string member in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string path = Path.Combine(target, Path.GetRelativePath(source, member));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(member, path);
        }
    }

    private static void Inventory(string original, string actual)
        => Require(Members(original).SequenceEqual(Members(actual)), "The exact prepared source members changed.");

    private static IEnumerable<(string Relative, string Digest)> Members(string path) =>
        Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
            .Select(member => (Relative: Path.GetRelativePath(path, member), Digest: Hash(member)))
            .OrderBy(member => member.Relative, StringComparer.Ordinal);

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidDataException(description);
    }

    private sealed class ShortRead(string path) : Stream
    {
        private readonly FileStream input = File.OpenRead(path);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => input.Read(buffer, offset, Math.Min(count, 509));
        public override int Read(Span<byte> buffer) => input.Read(buffer[..Math.Min(buffer.Length, 509)]);
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing) input.Dispose();
            base.Dispose(disposing);
        }
    }
}
