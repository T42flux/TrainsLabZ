using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;

internal static class Build98WindowsSceneZipInboxProbe
{
    private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;

    public static int Main(string[] args)
    {
        string stock = args[0], state = args[1], output = args[2], phase = args[4];
        string user = Path.Combine(state, "UserData");
        string inbox = Path.Combine(user, "editing", "kuid-inbox");
        string scenes = Path.Combine(inbox, "prepared-scenes");
        var fixture = JsonNode.Parse(File.ReadAllBytes(args[3]))!;
        JsonNode[] rows = fixture["cases"]!.AsArray().Select(row => row!).ToArray();
        var checks = new List<string>();
        string? failure = null;
        Directory.CreateDirectory(inbox);
        var stockMembers = new[] { Path.Combine(stock, "manifest.json"), Path.Combine(stock, "catalog/authored_sessions.json") };
        string[] stockHashes = stockMembers.Select(Hash).ToArray();

        try
        {
            switch (phase)
            {
                case "before":
                    File.Copy(Field(rows[0], "document"), Drop(0));
                    Require(Start() == stock && Hash(Drop(0)) == Field(rows[0], "documentSha256"),
                        "The baseline must reproduce the prepared ZIP omission with the original inbox bytes untouched.");
                    checks.Add("Unmodified desktop startup leaves the prepared route ZIP invisible and byte-identical");
                    string picker = Path.Combine(state, "separate-picker");
                    Require(PreparedRuntimeScenes98.TryQueueArchive(picker, Drop(0), default), "The shared document receiver refused the public ZIP.");
                    Verify(PreparedRuntimeScenes98.Resolve(stock, picker), picker, rows[0], true);
                    checks.Add("The same exact ZIP registers the route and playable profile through the existing document receiver");
                    break;

                case "add":
                    for (int i = 0; i < rows.Length; i++) File.Copy(Field(rows[i], "document"), Drop(i));
                    foreach (var rejected in fixture["archiveRefusals"]!.AsObject())
                        File.Copy(Field(rejected.Value!, "path"), BadDrop(rejected.Key));
                    CopyReferenceSaves();
                    string view = Start();
                    VerifyBoth(view);
                    CheckSources(0, retired: false);
                    CheckSources(1, retired: false);
                    checks.Add("Ordinary startup installs two exact public picker ZIPs and retains both original archive copies");
                    VerifyRejected();
                    checks.Add("Three malformed sibling ZIPs stay in the inbox beside the two active authored scenes");
                    // Recreate the on-disk transaction state immediately after claiming an original.
                    string claimed = ArchiveFolders(0, retired: false).Single();
                    string pending = Path.Combine(scenes, ".windows-archive-pending", Guid.NewGuid().ToString("N"));
                    Directory.Move(claimed, pending);
                    break;

                case "restart":
                    string restarted = Start();
                    VerifyBoth(restarted);
                    CheckSources(0, retired: false);
                    CheckSources(1, retired: false);
                    VerifyRejected();
                    checks.Add("A new process restores both routes, including the interrupted archive claim, without a duplicate registration");
                    string removal = (string)typeof(PreparedRuntimeScenes98).GetMethod("QueueLibraryRemoval98", Hidden)!
                        .Invoke(null, [restarted, state, Field(rows[0], "map"), Field(rows[0], "sceneSha256")])!;
                    Require(removal.StartsWith("Route removal queued.", StringComparison.Ordinal), removal);
                    VerifyBoth(restarted);
                    checks.Add("The Imported Content removal owner defers the selected exact revision until restart");
                    break;

                case "after-removal":
                case "still-removed":
                    string withdrawn = Start();
                    Verify(withdrawn, state, rows[0], false);
                    Verify(withdrawn, state, rows[1], true);
                    CheckSources(0, retired: true);
                    CheckSources(1, retired: false);
                    VerifyRejected();
                    checks.Add("A new process leaves the withdrawn route absent, the other route playable, and the exact archive copies intact");
                    break;

                case "reimport":
                    File.Copy(Field(rows[0], "document"), Drop(0));
                    goto case "after-reimport";
                case "after-reimport":
                    VerifyBoth(Start());
                    CheckSources(0, retired: true);
                    CheckSources(0, retired: false);
                    CheckSources(1, retired: false);
                    VerifyRejected();
                    checks.Add("The explicit same-path ZIP re-drop restores one exact pair and keeps its earlier withdrawn copy");
                    break;

                case "raced-claim":
                    string active = ArchiveFolders(0, retired: false).Single();
                    string unverified = Path.Combine(scenes, ".windows-archive-pending", Guid.NewGuid().ToString("N"));
                    foreach (string member in Directory.EnumerateFiles(active, "*", SearchOption.AllDirectories))
                    {
                        string target = Path.Combine(unverified, Path.GetRelativePath(active, member));
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        File.Copy(member, target);
                    }
                    string replacement = Path.Combine(unverified, ".original-archive", Path.GetFileName(Drop(0)));
                    File.Copy(BadDrop("tampered"), replacement, overwrite: true);
                    VerifyBoth(Start());
                    CheckSources(0, retired: false);
                    Require(File.Exists(replacement) && Hash(replacement) == Field(fixture["archiveRefusals"]!["tampered"]!, "sha256") &&
                        DebugLog.Snapshot().Any(entry => entry.Message.Contains("The claimed prepared scene ZIP changed before publication.", StringComparison.Ordinal)),
                        "Recovery did not recognize or preserve a concurrent replacement.");
                    checks.Add("A replaced original in claimed state remains untouched and creates no active route source");
                    break;

                default: throw new ArgumentException("Unknown phase " + phase);
            }
            Require(stockMembers.Select(Hash).SequenceEqual(stockHashes), "An installed stock registry changed.");
            foreach (var row in rows)
                Require(Hash(Field(row, "document")) == Field(row, "documentSha256"), "An external source ZIP changed.");
            if (phase != "before")
            {
                VerifyReferenceSaves();
                checks.Add("Stock, source archives and the 29 existing native Surveyor and Driver save files keep their hashes");
            }
        }
        catch (Exception error) { failure = error.ToString(); }
        File.WriteAllText(output, JsonSerializer.Serialize(new
        {
            passed = failure is null, phase, process = Environment.ProcessId,
            dllSha256 = Hash(typeof(AssetLoader).Assembly.Location), checks, failure,
            sceneDiagnostics = DebugLog.Snapshot().Where(row => row.Source == "prepared-runtime-scene")
                .Select(row => row.Message).ToArray()
        }, new JsonSerializerOptions { WriteIndented = true }));
        return failure is null ? 0 : 1;

        string Start()
        {
            // This is the actual order used by the Windows executable.
            string view = PreparedRuntimeScenes98.Resolve(stock, state);
            typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", Hidden)!.Invoke(null, [view, state]);
            return view;
        }

        string Drop(int i) => Path.Combine(inbox, $"user-pair-{i + 1}.ZIP");
        string BadDrop(string kind) => Path.Combine(inbox, "invalid-" + kind + ".zip");

        IEnumerable<string> ArchiveFolders(int i, bool retired)
        {
            string parent = retired ? Path.Combine(scenes, ".retired", Field(rows[i], "sceneSha256")) : scenes;
            if (!Directory.Exists(parent)) return [];
            return Directory.EnumerateDirectories(parent).Where(folder => !Path.GetFileName(folder).StartsWith('.') &&
                File.Exists(Path.Combine(folder, ".original-archive", Path.GetFileName(Drop(i)))));
        }

        void CheckSources(int i, bool retired)
        {
            string folder = ArchiveFolders(i, retired).Single();
            string file = Path.Combine(folder, ".original-archive", Path.GetFileName(Drop(i)));
            Require(!File.Exists(Drop(i)) && Hash(file) == Field(rows[i], "documentSha256") &&
                Hash(Path.Combine(folder, "scene.json")) == Field(rows[i], "sceneSha256"),
                "The accepted inbox ZIP or scene receipt changed during the archive lifecycle.");
        }

        void VerifyBoth(string view)
        {
            foreach (var row in rows) Verify(view, state, row, true);
        }

        void VerifyRejected()
        {
            foreach (var entry in fixture["archiveRefusals"]!.AsObject())
                Require(Hash(BadDrop(entry.Key)) == Field(entry.Value!, "sha256"), "A refused ZIP was moved or changed.");
            string pending = Path.Combine(scenes, ".windows-archive-pending");
            Require(!Directory.Exists(pending) || !Directory.EnumerateFileSystemEntries(pending).Any(),
                "An invalid source or completed conversion left a pending claim.");
        }

        IEnumerable<(string Source, string Saved)> ReferenceSaves()
        {
            string root = Field(rows[0], "sourceState");
            foreach (string relative in new[] { "saves", "local/sessions", "local/routes/surveyor" })
                foreach (string file in Directory.EnumerateFiles(Path.Combine(root, relative), "*", SearchOption.AllDirectories))
                    yield return (file, Path.Combine(user, Path.GetRelativePath(root, file)));
        }

        void CopyReferenceSaves()
        {
            foreach (var (source, saved) in ReferenceSaves())
            {
                Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
                File.Copy(source, saved);
            }
        }

        void VerifyReferenceSaves()
        {
            var members = ReferenceSaves().ToArray();
            Require(members.Length == 29 && members.All(pair => Hash(pair.Source) == Hash(pair.Saved)),
                "A real saved native editor or Driver file changed.");
            string checkpoint = Path.Combine(user, Field(rows[0], "checkpoint"));
            Require(Hash(checkpoint) == Field(rows[0], "checkpointSha256"), "The signed checkpoint reference changed.");
        }
    }

    private static void Verify(string view, string state, JsonNode row, bool present)
    {
        string map = Field(row, "map");
        var menu = new ShellMenuModel(view);
        var menuRoute = menu.Routes.SingleOrDefault(item => item.Id == map);
        var libraryRoute = ImportedContentInventory98.Read(view, state).Rows.SingleOrDefault(entry =>
            entry.Kind == "map" && entry.Kuid == Field(row, "routeKuid"));
        Require((menuRoute is not null) == present && (libraryRoute is not null) == present,
            "The ordinary Routes and Imported Content lists disagree with the expected admission for " + map);
        if (!present) return;
        Require(menuRoute!.SourceIdentity == Field(row, "routeKuid"), "The route has a different source KUID.");
        var session = menu.Sessions(map).Single(item => item.AuthoredProfileId == Field(row, "session"));
        Require(session.SourceIdentity == Field(row, "profileKuid") && session.Name == Field(row, "profileTitle") &&
            session.Kind == "authored-profile" && session.State == "playable", "The route's authored session was not installed exactly.");
        string route = Path.Combine(view, "maps", map);
        Require(File.ReadAllText(Path.Combine(route, "prepared-runtime-origin98.json")) == Field(row, "sceneSha256"),
            "The route lost its exact prepared package binding.");
        var bundle = SurveyorEditorContent.LoadBundle(Path.Combine(route, "surveyor", "bundles", Field(row, "session"))).Bundle;
        var members = bundle.EncodeFiles();
        Require(bundle.RouteId.ToString() == Field(row, "routeKuid") && bundle.SessionId.ToString() == Field(row, "profileKuid") &&
            members.Count == 14 && Digest(members["session/profile.dat"]) == Field(row, "datSha256"),
            "The authored route and session did not reach the exact native editor reader.");
    }

    private static string Field(JsonNode row, string name) => row[name]!.GetValue<string>();
    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
