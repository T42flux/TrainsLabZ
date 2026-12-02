using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

/// <summary>Local import of intact Surveyor exports with a packaged New Route source.</summary>
internal static class LocalRoutePackages98
{
    internal sealed record Batch(int Installed, int Refused, string? LastRefusal);

    private const string MissingGroundPrefix98 = "Local route requires ground texture ";

    private sealed class PendingGroundTexture98(SurveyorNativeKuid key)
        : IOException(MissingGroundPrefix98 + key) { }

    internal const string ReimportRequest98 = "reimport.request";

    private static void RequeueRetiredRoute98(string state, string directory, string digest, string receipt)
    {
        if (!File.Exists(receipt)) return;
        try
        {
            const string prefix = "user-session:";
            using var previous = ReadSmallRouteRecord98(receipt);
            var row = previous.RootElement;
            string? session = row.GetProperty("session").GetString();
            if (row.GetProperty("status").GetString() != "installed" ||
                row.GetProperty("digest").GetString() != digest || session is null ||
                !session.StartsWith(prefix, StringComparison.Ordinal)) return;
            string id = session[prefix.Length..];
            if (!Guid.TryParseExact(id, "N", out var parsed) || parsed.ToString("N") != id) return;

            string root = PlayerDataLayout98.UserSessions(state);
            UserSessionRegistry93.NoLinks(root);
            string active = Path.Combine(root, "user-sessions", id);
            UserSessionRegistry93.NoLinks(active);
            if (Directory.Exists(active)) return;
            string retired = Path.Combine(root, "deleted-user-sessions");
            UserSessionRegistry93.NoLinks(retired);
            if (!Directory.Exists(retired)) return;
            foreach (var folder in Directory.EnumerateDirectories(retired, id + "-??????????????"))
            {
                string suffix = Path.GetFileName(folder)[(id.Length + 1)..];
                if (suffix.Length != 14 || !suffix.All(char.IsAsciiDigit)) continue;
                string locator = Path.Combine(folder, "editor-context.json");
                string manifest = Path.Combine(folder, "manifest.json");
                UserSessionRegistry93.NoLinks(locator);
                UserSessionRegistry93.NoLinks(manifest);
                if (!File.Exists(locator) || !File.Exists(manifest)) continue;
                using var publication = ReadSmallRouteRecord98(manifest);
                var metadata = publication.RootElement;
                if (metadata.GetProperty("UserId").GetString() != id ||
                    metadata.GetProperty("Files").GetProperty("editor-context.json").GetString() !=
                        UserSessionSourceCoordinator93.HashFile(locator, 64 * 1024)) continue;
                using var context = ReadSmallRouteRecord98(locator);
                if (context.RootElement.GetProperty("ManifestSha256").GetString() != digest) continue;
                string history = Path.Combine(directory, "receipt-retired-" + id + ".json");
                UserSessionRegistry93.NoLinks(history);
                File.Move(receipt, history);
                return;
            }
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            Console.Error.WriteLine($"Local route reimport {digest}: {error.Message}");
        }
    }

    private static JsonDocument ReadSmallRouteRecord98(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length > 64 * 1024) throw new InvalidDataException("Oversized route publication record.");
        return JsonDocument.Parse(input);
    }

    internal static Batch AdmitPending(string state, string assets)
    {
        string inbox = PlayerDataLayout98.RouteInbox(state);
        string currentInbox = Path.Combine(PlayerDataLayout98.Editing(state), "route-inbox");
        // Until the older addons/route-inbox is copied, its queued packages keep their old behaviour.
        var legacy = string.Equals(inbox, currentInbox, StringComparison.OrdinalIgnoreCase)
            ? new Batch(0, 0, null) : ReadInbox(state, assets, inbox, null);
        var current = ReadInbox(state, assets, currentInbox,
            Path.Combine(PlayerDataLayout98.LocalRoutes(state), "imports"));
        return new(legacy.Installed + current.Installed, legacy.Refused + current.Refused,
            current.LastRefusal ?? legacy.LastRefusal);
    }

    internal static bool IsImportedEnvelope98(string state, string envelope)
    {
        if (string.IsNullOrEmpty(envelope)) return false;
        string absolute = AppLinkPolicy95.FromOwnerRoot(envelope);
        string current = Path.Combine(PlayerDataLayout98.LocalRoutes(state), "imports");
        string currentRelative = Path.GetRelativePath(current, absolute);
        if (IsDigest(currentRelative)) return true;
        // Installed packages from the older addons/route-inbox keep their envelope in the UserData inbox.
        string inboxRelative = Path.GetRelativePath(Path.Combine(PlayerDataLayout98.Editing(state), "route-inbox"), absolute);
        if (Path.GetFileName(inboxRelative) == "envelope" && IsDigest(Path.GetDirectoryName(inboxRelative))) return true;
        if (PlayerDataLayout98.LegacyRouteInbox98(state) is not { } legacy) return false;
        string legacyRelative = Path.GetRelativePath(legacy, absolute);
        return Path.GetFileName(legacyRelative) == "envelope" && IsDigest(Path.GetDirectoryName(legacyRelative));
    }

    private static bool IsDigest(string? value)
        => value is { Length: 64 } && value.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static Batch ReadInbox(string state, string assets, string inbox, string? local)
    {
        try { return AdmitInbox(state, assets, inbox, local); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Local route inbox {inbox}: {error.Message}");
            return new Batch(0, 1, error.Message);
        }
    }

    private static Batch AdmitInbox(string state, string assets, string inbox, string? local)
    {
        if (!Directory.Exists(inbox)) return new(0, 0, null);
        UserSessionRegistry93.NoLinks(inbox);
        int installed = 0;
        int refused = 0;
        string? lastRefusal = null;
        foreach (string directory in Directory.EnumerateDirectories(inbox).OrderBy(path => path, StringComparer.Ordinal))
        {
            string digest = Path.GetFileName(directory);
            if (digest.Length != 64 || digest.Any(c => !"0123456789abcdef".Contains(c))) continue;
            string receipt = Path.Combine(directory, "receipt.json");
            FileStream? claim=null;
            bool replaceReceipt = false;
            try
            {
                UserSessionRegistry93.NoLinks(directory);
                UserSessionRegistry93.NoLinks(receipt);
                string request = Path.Combine(directory, ReimportRequest98);
                UserSessionRegistry93.NoLinks(request);
                if (File.Exists(receipt) && !File.Exists(request) && !IsLegacyGroundRefusal98(receipt, digest)) continue;
                claim=TryClaim(Path.Combine(directory,"import.lock"));
                if (claim is null) continue;
                if (File.Exists(request))
                {
                    RequeueRetiredRoute98(state, directory, digest, receipt);
                    // Keep the explicit request if the previous receipt cannot be archived yet.
                    File.Delete(request);
                }
                replaceReceipt = File.Exists(receipt);
                if (replaceReceipt && !IsLegacyGroundRefusal98(receipt, digest)) continue;
                string? destination = local is null ? null : Path.Combine(local, digest);
                // Publication records pin an absolute envelope path. A retry after the
                // rename reuses that exact directory and the registry's existing identity.
                string envelope = Directory.Exists(destination) ? destination! : Path.Combine(directory, "envelope");
                var published = Admit(state, assets, envelope, digest, destination);
                installed++;
                Console.WriteLine($"Local route imported: {published.Route}, {published.Profile}, {published.Session}");
                try
                {
                    WriteReceipt(receipt,"installed",digest,published.Session,published.Route.ToString(),published.Profile.ToString(),null,replaceReceipt);
                }
                catch(Exception receiptError) when(receiptError is IOException or UnauthorizedAccessException)
                {
                    Console.Error.WriteLine($"Local route import {digest}: publication committed, receipt write failed: {receiptError.Message}");
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException
                or InvalidOperationException or InvalidDataException or ArgumentException or KeyNotFoundException
                or FormatException or OverflowException or NotSupportedException)
            {
                refused++;
                lastRefusal = error.Message;
                if (claim is not null && (error is InvalidDataException ||
                    error is not (IOException or UnauthorizedAccessException)))
                {
                    try { WriteReceipt(receipt,"refused",digest,null,null,null,error.Message,replaceReceipt); }
                    catch(Exception receiptError) when(receiptError is IOException or UnauthorizedAccessException)
                    {
                        Console.Error.WriteLine($"Local route import {digest}: could not write refusal receipt: {receiptError.Message}");
                    }
                }
                Console.Error.WriteLine($"Local route import {digest}: {error.Message}");
            }
            finally { claim?.Dispose(); }
        }
        return new(installed, refused, lastRefusal);
    }

    private static bool IsLegacyGroundRefusal98(string path, string digest)
    {
        if (new FileInfo(path).Length > 64 * 1024) return false;
        try
        {
            using var receipt = JsonDocument.Parse(File.ReadAllBytes(path));
            return receipt.RootElement is { ValueKind: JsonValueKind.Object } row &&
                row.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String &&
                status.GetString() == "refused" &&
                row.TryGetProperty("digest", out var pinned) && pinned.ValueKind == JsonValueKind.String &&
                pinned.GetString() == digest &&
                row.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String &&
                error.GetString()!.StartsWith(MissingGroundPrefix98, StringComparison.Ordinal);
        }
        catch (JsonException) { return false; }
    }

    private static FileStream? TryClaim(string path)
    {
        UserSessionRegistry93.NoLinks(path);
        try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return null; }
    }

    private static (string Session, SurveyorNativeKuid Route, SurveyorNativeKuid Profile) Admit(
        string state, string assetsRoot, string envelope, string digest, string? destination)
    {
        UserSessionRegistry93.NoLinks(envelope);
        string manifest = Path.Combine(envelope, "surveyor93.json");
        UserSessionRegistry93.NoLinks(manifest);
        if (UserSessionSourceCoordinator93.HashFile(manifest, 8 * 1024 * 1024) != digest)
            throw new InvalidDataException("Route export manifest no longer matches the queued package.");
        var review = UserSessionSourceCoordinator93.ReviewManualEnvelope(assetsRoot, envelope, state);
        if (review.Base.RuntimeRouteId != NativeRouteContent111.NewRoute97f1)
            throw new NotSupportedException("Local route packages must be exported from the New Route template.");

        string native = review.Native.UserNativeDirectory;
        var route = new SurveyorNativeConfig(File.ReadAllBytes(Path.Combine(native, "route", "config.chump")));
        var profile = new SurveyorNativeConfig(File.ReadAllBytes(Path.Combine(native, "session", "config.chump")));
        var routeKey = route.ReadKuid("kuid");
        var profileKey = profile.ReadKuid("kuid");
        if (route.ReadText("kind") != "map" || profile.ReadText("kind") != "profile" ||
            routeKey == profileKey || profile.ReadKuid("map-kuid") != routeKey ||
            !UserNativeEnvelopeAdmission93.SameBase(routeKey.ToString(), review.Base.NativeRouteKuid) ||
            !UserNativeEnvelopeAdmission93.SameBase(profileKey.ToString(), review.Base.NativeProfileKuid))
            throw new InvalidDataException("The route and profile KUIDs do not match their proven native source and map link.");

        // The manifest digest pins both authoring and the complete native cohort.
        // Reuse a previously saved/imported identical export, including after interruption.
        var registry = new UserSessionRegistry93(state, review.Native.SceneAssetsRoot,
            UserSessionSourceCoordinator93.CataloguePath(review.Native.SceneAssetsRoot, review.Base.RuntimeRouteId));
        foreach (string id in registry.PublishedIds())
        {
            string? publishedDigest;
            try
            {
                string locator = Path.Combine(registry.RequirePublicationDirectory93(id), "editor-context.json");
                UserSessionRegistry93.NoLinks(locator);
                if (new FileInfo(locator).Length > 64 * 1024)
                    throw new InvalidDataException("Oversized route publication locator.");
                using var context = JsonDocument.Parse(File.ReadAllBytes(locator));
                publishedDigest = context.RootElement.GetProperty("ManifestSha256").GetString();
                if (!IsDigest(publishedDigest))
                    throw new InvalidDataException("Malformed route publication digest.");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or
                JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException)
            {
                DebugLog.Add(DebugSeverity.Warning, "user-sessions", "Ignoring unreadable route locator " + id + ": " + error.Message);
                continue;
            }
            if (publishedDigest == digest)
            {
                UserSessionSourceCoordinator93.RequireNative(UserNativeEnvelopeAdmission93.AssessPublished(assetsRoot, registry, id));
                return ("user-session:" + id, routeKey, profileKey);
            }
        }

        using var independentLoad = ShellLoadHooks.SuppressForImport98();
        SceneAssets source = AssetLoader.Load(review.Native.SceneAssetsRoot, review.Base.RuntimeRouteId, false, state);
        source = AuthoredSessionPopulation.Apply(source, review.Base.RuntimeSessionId);
        // A New Route export's physical authoring starts on the empty original
        // profile. Its edited fleet is checked by the native topology projection.
        if (source.Consists.Count != 0)
            throw new InvalidDataException("New Route import requires the actual blank original roster.");
        var targets = CanonicalSessionTargets93.Capture(source, null, review.Native)
            .Targets.Keys.ToHashSet(StringComparer.Ordinal);
        var groundBytes = File.ReadAllBytes(Path.Combine(native, "route", "mapfile.gnd"));
        CheckGroundDependencies(source, new SurveyorNativeGround(groundBytes));
        var current = source.WithBlankRouteGround97f1(groundBytes);
        if (review.Native.Topology93 is { } topology)
            current = new NativeTopologySceneConsumer93(topology).Prepare(current);
        else if (!review.Native.CanUseOriginalPhysicalPopulation && review.Native.LayerMetadata93 is not { OnlyMetadataChanges: true })
            throw new NotSupportedException("Local route export requires its complete native topology and dependency projection.");
        if (current.AuthoredRoute is null)
            throw new InvalidDataException("Local route is missing its authenticated native track source.");

        if (destination is not null && envelope != destination)
        {
            UserSessionRegistry93.NoLinks(destination);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            Directory.Move(envelope, destination);
            envelope = destination;
            if (UserSessionSourceCoordinator93.HashFile(Path.Combine(envelope, "surveyor93.json"), 8 * 1024 * 1024) != digest)
                throw new InvalidDataException("Route export manifest changed during local publication.");
        }
        var opened = UserSessionSourceCoordinator93.PublishManualEnvelope(state, envelope, review.Native, review.Base, targets);
        return (opened.SaveIdentity.RuntimeSessionId, routeKey, profileKey);
    }

    private static void CheckGroundDependencies(SceneAssets source, SurveyorNativeGround ground)
    {
        var original = BlankRouteGround97f1.Available(source.AssetsDir, source.MapId)
            ?? throw new InvalidDataException("New Route template has no installed ground assets.");
        var installed = original.Select(asset => new SurveyorNativeKuid(asset.Content, asset.Packed))
            .Concat(source.LocalAddons98.Ground.Keys).ToHashSet();
        foreach (var section in ground.Sections)
            foreach (var key in ground.PaletteAt(section.X, section.Y))
                if (key is { } exact && !exact.IsNullResource97f11 && !installed.Contains(exact))
                    throw new PendingGroundTexture98(exact);
    }

    private static void WriteReceipt(string path, string status, string digest, string? session,
        string? route, string? profile, string? error, bool replaceReceipt)
    {
        string temporary = path + ".pending";
        UserSessionRegistry93.NoLinks(temporary);
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
            writer.WriteStartObject();
            writer.WriteString("status", status);
            writer.WriteString("digest", digest);
            if (session is not null) writer.WriteString("session", session);
            if (route is not null) writer.WriteString("routeKuid", route);
            if (profile is not null) writer.WriteString("profileKuid", profile);
            if (error is not null) writer.WriteString("error", error);
            writer.WriteEndObject();
            writer.Flush();
            stream.Flush(true);
        }
        File.Move(temporary, path, overwrite: replaceReceipt);
    }
}
