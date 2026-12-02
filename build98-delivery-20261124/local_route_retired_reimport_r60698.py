"""Requeue a verified retired route only when the same export is explicitly selected."""

edit('LocalRoutePackages98.cs', r'''    internal static Batch AdmitPending(string state, string assets)''',
    r'''    internal const string ReimportRequest98 = "reimport.request";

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

    internal static Batch AdmitPending(string state, string assets)''')

edit('LocalRoutePackages98.cs', r'''                if (File.Exists(receipt) && !IsLegacyGroundRefusal98(receipt, digest)) continue;
                claim=TryClaim(Path.Combine(directory,"import.lock"));
                if (claim is null) continue;
                replaceReceipt = File.Exists(receipt);''',
    r'''                string request = Path.Combine(directory, ReimportRequest98);
                UserSessionRegistry93.NoLinks(request);
                if (File.Exists(receipt) && !File.Exists(request) && !IsLegacyGroundRefusal98(receipt, digest)) continue;
                claim=TryClaim(Path.Combine(directory,"import.lock"));
                if (claim is null) continue;
                if (File.Exists(request))
                {
                    File.Delete(request);
                    RequeueRetiredRoute98(state, directory, digest, receipt);
                }
                replaceReceipt = File.Exists(receipt);''')
