"""Keep queued native routes retryable until their exact local ground texture is installed."""

edit('LocalRoutePackages98.cs', r'''    internal sealed record Batch(int Installed, int Refused, string? LastRefusal);

    internal static Batch AdmitPending''',
    r'''    internal sealed record Batch(int Installed, int Refused, string? LastRefusal);

    private const string MissingGroundPrefix98 = "Local route requires ground texture ";

    private sealed class PendingGroundTexture98(SurveyorNativeKuid key)
        : IOException(MissingGroundPrefix98 + key) { }

    internal static Batch AdmitPending''')

edit('LocalRoutePackages98.cs', r'''            FileStream? claim=null;
            try
            {
                UserSessionRegistry93.NoLinks(directory);
                UserSessionRegistry93.NoLinks(receipt);
                if (File.Exists(receipt)) continue;
                claim=TryClaim(Path.Combine(directory,"import.lock"));
                if (claim is null || File.Exists(receipt)) continue;
                string? destination''',
    r'''            FileStream? claim=null;
            bool replaceReceipt = false;
            try
            {
                UserSessionRegistry93.NoLinks(directory);
                UserSessionRegistry93.NoLinks(receipt);
                if (File.Exists(receipt) && !IsLegacyGroundRefusal98(receipt, digest)) continue;
                claim=TryClaim(Path.Combine(directory,"import.lock"));
                if (claim is null) continue;
                replaceReceipt = File.Exists(receipt);
                if (replaceReceipt && !IsLegacyGroundRefusal98(receipt, digest)) continue;
                string? destination''')

edit('LocalRoutePackages98.cs', r'''WriteReceipt(receipt,"installed",digest,published.Session,published.Route.ToString(),published.Profile.ToString(),null);''',
    r'''WriteReceipt(receipt,"installed",digest,published.Session,published.Route.ToString(),published.Profile.ToString(),null,replaceReceipt);''')

edit('LocalRoutePackages98.cs', r'''try { WriteReceipt(receipt,"refused",digest,null,null,null,error.Message); }''',
    r'''try { WriteReceipt(receipt,"refused",digest,null,null,null,error.Message,replaceReceipt); }''')

edit('LocalRoutePackages98.cs', r'''    private static FileStream? TryClaim(string path)''',
    r'''    private static bool IsLegacyGroundRefusal98(string path, string digest)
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

    private static FileStream? TryClaim(string path)''')

edit('LocalRoutePackages98.cs', r'''                    throw new InvalidDataException("Local route requires ground texture " + exact);''',
    r'''                    throw new PendingGroundTexture98(exact);''')

edit('LocalRoutePackages98.cs', r'''        string? route, string? profile, string? error)
    {
        string temporary = path + ".pending";''',
    r'''        string? route, string? profile, string? error, bool replaceReceipt)
    {
        string temporary = path + ".pending";''')

edit('LocalRoutePackages98.cs', r'''        File.Move(temporary, path);''',
    r'''        File.Move(temporary, path, overwrite: replaceReceipt);''')
