using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

/// <summary>Direct translations of the installed Achievements.gs methods. Text,
/// ordering, source assets and conditions come from the original catalog, while
/// the native Browser packet retains the existing desktop renderer contract.</summary>
public sealed class DirectAchievementRuntime83
{
    public const string SourceSha83 = "3f1946e781145ab4339cf5d63f2b71bd069411e8b5a251fdb9cd5e3f1b83570d";
    public const string DriverSha83 = "3827aebfdda385bc6b8697bfc457764d85dec019934467184e1bdb9ac9a76a23";
    public const string TutorialSha83 = "da387df9eab69a8ecf3677958aa2e62701a27a7461894088d326030aeb6646c5";
    private sealed record Category(string Kuid, string Name, string Image);
    private sealed record Achievement(string Key, string Group, string Name, string Description,
        string Category, JsonObject Conditions, JsonObject Strings, string? Html);
    private readonly List<Category> categories = [];
    private readonly List<Achievement> achievements = [];
    private readonly Dictionary<string, string> images;
    private readonly JsonObject strings;
    private readonly DirectAchievementStore83 store;
    private static string T(int index) => DirectAchievementTemplates83.Values[index];
    private string selectedCategory = "", selectedAchievement = "";
    private bool mainVisible;
    private int width = 1258, height = 600;
    private int[] mainRect = [346, 83, 906, 521];
    private string mainHtml = "";
    private SourceAchievementAward78? award;
    private string? awardKey;
    private int browserSequence;
    private int awardId;
    private float lastDrivingClock;
    public sealed record PendingGrant83(ulong Sequence, string AchievementKey);
    private List<PendingGrant83> pendingGrants83 = [];
    private ulong grantSequence83;
    public IReadOnlyList<PendingGrant83> PendingGrants83 => pendingGrants83.ToArray();
    public string ContextToken { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    public DirectAchievementStore83 Store => store;
    public int AchievementCount => achievements.Count;
    public string CatalogSha256 { get; }

    public DirectAchievementRuntime83(string assets, string? storePath, bool deferred)
        : this(assets, storePath, deferred, evaluateCommittedConditions: true) { }

    public DirectAchievementRuntime83(string assets, string? storePath, bool deferred, bool evaluateCommittedConditions)
    {
        string backend = Path.Combine(Path.GetFullPath(assets), "backend");
        byte[] providerBytes = File.ReadAllBytes(Path.Combine(backend, "achievements-source78.json"));
        var provider = JsonNode.Parse(providerBytes)!.AsObject();
        if (provider["schema"]?.GetValue<string>() != "original-achievements-source/1" ||
            provider["kuid"]?.GetValue<string>() != DirectAchievementStore83.Owner ||
            provider["compiledLibrary"]?["sha256"]?.GetValue<string>() != SourceSha83)
            throw new InvalidDataException("Original Achievements provider identity differs.");
        CatalogSha256 = Sha(providerBytes);
        byte[] assetBytes = File.ReadAllBytes(Path.Combine(backend, "script-assets-v1.json"));
        if (provider["scriptAssetsSha256"]?.GetValue<string>() != Sha(assetBytes))
            throw new InvalidDataException("Installed Achievements catalog changed.");
        var assetsCatalog = JsonNode.Parse(assetBytes)!["assets"]!.AsObject();
        var script = assetsCatalog["447264:1000:0"]!.AsObject();
        if (script["compiledLibrary"]?["sha256"]?.GetValue<string>() != SourceSha83)
            throw new InvalidDataException("Achievements library body differs.");
        if (assetsCatalog["-16:10240:0"]?["compiledLibrary"]?["sha256"]?.GetValue<string>() != DriverSha83 ||
            assetsCatalog["447264:1010:0"]?["compiledLibrary"]?["sha256"]?.GetValue<string>() != TutorialSha83)
            throw new InvalidDataException("Achievements direct issuer source body differs.");
        strings = (JsonObject)script["config"]!["string-table"]!.DeepClone();
        images = provider["images"]!.Deserialize<Dictionary<string, string>>()!;
        foreach (var row in provider["installedAchievements"]!.AsArray())
        {
            var config = row!["config"]!.AsObject();
            string kuid = config["kuid"]!["kuid"]!.GetValue<string>();
            string kind = config["kind"]!.GetValue<string>();
            if (kind == "achievement-category")
                categories.Add(new(kuid, Text(config, "username"), Text(config, "award-image")));
            else if (kind == "achievement-group")
            {
                var text = config["string-table"]!.AsObject();
                foreach (var (name, raw) in config["achievements"]!.AsObject())
                {
                    var definition = raw!.AsObject();
                    // Source parseAchievementGroup admits definitions with >3 tags.
                    if (definition.Count <= 3) continue;
                    achievements.Add(new("<kuid:" + kuid + ">-" + name, kuid,
                        Text(text, Text(definition, "name"), S("error-missing-name")),
                        Text(text, Text(definition, "description"), S("error-missing-description")),
                        definition["category"]!["kuid"]!.GetValue<string>(),
                        (JsonObject)definition["conditions"]!.DeepClone(), (JsonObject)text.DeepClone(),
                        definition["html"]?.GetValue<string>()));
                }
            }
        }
        categories.Sort((a, b) => CompareKuid(a.Kuid, b.Kuid));
        if (categories.Select(c => c.Kuid).Distinct().Count() != categories.Count ||
            achievements.Select(c => c.Key).Distinct().Count() != achievements.Count ||
            achievements.Any(a => !categories.Any(c => c.Kuid == a.Category)))
            throw new InvalidDataException("Achievements category/group identities differ.");
        selectedCategory = categories.FirstOrDefault()?.Kuid ?? "";
        store = new(storePath, deferred);
        // Explicit new-version migration observes only after acceptance.
        if (evaluateCommittedConditions) CheckConditions();
    }

    public SourceAchievements78? Request(string action, int displayWidth, int displayHeight, string? url = null)
    {
        if (displayWidth is < 240 or > 8192 || displayHeight is < 240 or > 8192)
            throw new InvalidDataException("Unsupported UI display input.");
        width = displayWidth; height = displayHeight;
        switch (action)
        {
            case "open":
                mainVisible = true;
                int h = Math.Min(height - 160, 512);
                int left = Math.Max(36, (width - 768) / 2), top = Math.Max(83, (height - h) / 2);
                mainRect = [left, top, left + 768, top + h - 10];
                mainHtml = T(98) + T(99) + (h - 112) + T(100) + (h - 112) + T(101);
                break;
            case "refresh": break;
            case "close":
                if (!mainVisible) throw new InvalidOperationException("Achievements browser is no longer current.");
                mainVisible = false; break;
            case "close-award":
                if (award is null) throw new InvalidOperationException("Achievements award browser is no longer current.");
                award = null; awardKey = null; break;
            case "click":
                if (!mainVisible) throw new InvalidOperationException("Achievements browser is no longer current.");
                var links = Regex.Matches(LeftHtml() + RightHtml(), "href=['\"]([^'\"]+)")
                    .Select(m => m.Groups[1].Value);
                if (url is null || !links.Contains(url, StringComparer.Ordinal))
                    throw new InvalidDataException("Achievements link is absent from the current original page.");
                if (url.StartsWith("live://category/", StringComparison.Ordinal))
                {
                    selectedCategory = categories[int.Parse(url[16..], CultureInfo.InvariantCulture)].Kuid;
                    selectedAchievement = "";
                }
                else if (url.StartsWith("live://achievement/", StringComparison.Ordinal)) selectedAchievement = url[19..];
                else if (url.StartsWith("live://showgrant/", StringComparison.Ordinal)) DisplayGranted(url[17..]);
                break;
            default: throw new InvalidDataException("Unknown Achievements UI action.");
        }
        return !mainVisible && award is null ? null : new(mainHtml, [.. mainRect], S("achievements-title"),
            new() { ["leftpane"] = new() { ["background-style"] = "1", ["html"] = LeftHtml() },
                ["rightpane"] = new() { ["background-style"] = "1", ["html"] = RightHtml() } },
            ImagesFor("447264:1000"), award, mainVisible);
    }

    // These two issuers are the exact installed direct variable producers. A
    // token remains an object belonging to this runtime, never a KUID-only grant.
    public sealed class VariableToken83
    {
        internal readonly DirectAchievementRuntime83 Context;
        internal readonly object Issuer;
        internal readonly string Kuid;
        internal VariableToken83(DirectAchievementRuntime83 context, object issuer, string kuid)
        { Context = context; Issuer = issuer; Kuid = kuid; }
    }
    public VariableToken83 IssueSourceToken83(object issuer, string kuid, string sourceSha256)
    {
        ArgumentNullException.ThrowIfNull(issuer);
        if (!(kuid == "-16:10240" && sourceSha256 == DriverSha83) &&
            !(kuid == "447264:1010" && sourceSha256 == TutorialSha83))
            throw new InvalidDataException("Achievements issuing body differs.");
        return new(this, issuer, kuid);
    }
    private bool Allowed(VariableToken83 token, object issuer) =>
        ReferenceEquals(token.Context, this) && ReferenceEquals(token.Issuer, issuer) && !Disabled();
    public bool RegisterVariable83(VariableToken83 token, object issuer, string name, float value)
    {
        if (!Allowed(token, issuer)) return false;
        RequireValue(value);
        string key = VariableKey(token.Kuid, name);
        if (store.Get(key) is JsonObject old && old.Count != 0) return false;
        store.Set(key, new JsonObject { ["value"] = value, ["owner"] = "<kuid:" + token.Kuid + ">" });
        return true;
    }
    public float ReadVariable83(string issuerKuid, string name) => Number(store.Get(VariableKey(issuerKuid, name))?["value"]);
    public bool RegisterNewParticipantVariable83(VariableToken83 token, object issuer, string name, float value)
    {
        if(!Allowed(token,issuer))return false;
        RequireValue(value);
        return store.RegisterNewParticipantInitial83(VariableKey(token.Kuid,name),
            new JsonObject { ["value"] = value, ["owner"] = "<kuid:" + token.Kuid + ">" });
    }
    public bool UpdateVariable83(VariableToken83 token, object issuer, string name, float value)
    {
        if (!Allowed(token, issuer)) return false;
        RequireValue(value);
        string key = VariableKey(token.Kuid, name);
        var next = store.Get(key) as JsonObject ?? new JsonObject();
        next["value"] = value;
        store.Set(key, next);
        CheckConditions();
        return true;
    }
    public void IncrementVariable83(VariableToken83 token, object issuer, string name, int value) =>
        UpdateVariable83(token, issuer, name, ReadVariable83(token.Kuid, name) + value);
    public void Adopt(string context) { RequireContext(context); store.Commit(); }
    public void Abort() => store.Abort();

    // Exact DriverModule::UpdateAchievementVariables: elapsed source-world time
    // is counted only after .5s and within the original 900s activity window.
    public void BeginNewObservationEpoch83(float clock)
    {
        RequireValue(clock);
        if(clock < lastDrivingClock) throw new InvalidDataException("New observation epoch cannot rewind the source clock.");
        lastDrivingClock = clock;
    }

    public void ObserveDriving83(VariableToken83 token, object issuer, float clock,
        bool allowsUserControl, int physicsModel, float cabinIdleSeconds, int engineType,
        bool hasDccPanel, float dccActivityTimestamp)
    {
        RequireValue(clock);
        bool cab = allowsUserControl && physicsModel == 2;
        bool active = allowsUserControl && (cab ? cabinIdleSeconds < 900 : hasDccPanel && clock - dccActivityTimestamp < 900);
        float elapsed = clock - lastDrivingClock;
        if (active && elapsed > .5f)
        {
            IncrementVariable83(token, issuer, cab ? engineType == 2 ? "driving-experience-steam" :
                "driving-experience-cab" : "driving-experience-dcc", (int)elapsed);
            lastDrivingClock = clock;
        }
    }
    public bool SetTutorialProgress83(VariableToken83 token, object issuer, string profileKuid, float progress,
        bool driverModule, bool modifiedProfile)
    {
        if (!driverModule || modifiedProfile || token.Kuid != "447264:1010") return false;
        string name = "tutorial-<kuid:" + profileKuid + ">-progress";
        RegisterVariable83(token, issuer, name, 0);
        UpdateVariable83(token, issuer, name, Math.Clamp(progress, 0, 1));
        return true; // Original wrapper returns1 even if the disabled ledger refused writes.
    }
    public void ObserveSwitching83(VariableToken83 token, object issuer, bool derailed,
        bool hasTrain, bool allowsUserControl, bool trainHasMoved)
    {
        if (!derailed && hasTrain && allowsUserControl && trainHasMoved)
            IncrementVariable83(token, issuer, "switching-moves", 1);
    }
    private void CheckConditions()
    {
        foreach (var item in achievements)
        foreach (var (variable, threshold) in item.Conditions)
        {
            if (Number(store.Get("variable-" + variable)?["value"]) < Number(threshold)) continue;
            var progress = store.Get("progress-" + item.Key) as JsonObject ?? new JsonObject();
            if (Number(progress[variable]) >= 1) continue;
            progress[variable] = 1;
            if (item.Conditions.All(c => Number(progress[c.Key]) >= 1))
            {
                progress["master"] = 1; DisplayGranted(item.Key);
                pendingGrants83.Add(new(checked(++grantSequence83), item.Key));
            }
            store.Set("progress-" + item.Key, progress);
        }
    }
    internal (float Progress,string Name) QuickDriveRequirement98(string group,string name)
    {
        string key="<kuid:"+group+">-"+name;
        var achievement=achievements.FirstOrDefault(item=>item.Key==key);
        return achievement is null ? (0f,"") : (GetAchievementProgress83(key),achievement.Name);
    }

    public float GetAchievementProgress83(string key)
    {
        var progress = store.Get("progress-" + key) as JsonObject;
        if (progress is null) return 0;
        if (Number(progress["master"]) >= 1) return 1;
        var item = achievements.Single(a => a.Key == key);
        if (item.Conditions.Count == 0) return 1;
        float total = 0;
        foreach (var (variable, threshold) in item.Conditions)
            total += Number(progress[variable]) >= 1 ? 1 :
                Math.Clamp(Number(store.Get("variable-" + variable)?["value"]) / Number(threshold), 0, 1);
        return total / item.Conditions.Count;
    }
    private string LeftHtml()
    {
        var html = new StringBuilder();
        if (categories.Count == 0) return T(47) + S("error-no-categories") + T(49) + T(50);
        html.Append(T(40));
        for (int i = 0; i < categories.Count; i++)
            html.Append(categories[i].Kuid == selectedCategory ? T(41) + S("highlight-colour") + T(42) : T(43))
                .Append(T(44)).Append(i).Append(T(42)).Append(T(122)).Append(T(123)).Append(T(124))
                .Append(Quote(Quote(categories[i].Name))).Append(T(80)).Append(T(123)).Append(T(46)).Append(T(45));
        return html.Append(T(46)).Append(T(50)).ToString();
    }
    private string ProgressHtml(Achievement item)
    {
        if (GetAchievementProgress83(item.Key) >= 1)
            return T(52) + item.Key + T(53) + S("completed") + T(55) + item.Key + T(56);
        int progress = (int)(120 * GetAchievementProgress83(item.Key));
        return T(57) + item.Key + T(58) + progress + T(60) + T(61) + (120 - progress) + T(62);
    }
    private string ConditionHtml(Achievement item, string variable)
    {
        if (Number(store.Get("progress-" + item.Key)?[variable]) >= 1) return T(63);
        float ratio = Math.Clamp(Number(store.Get("variable-" + variable)?["value"]) / Number(item.Conditions[variable]), 0, 1);
        int progress = (int)(100 * ratio);
        return T(64) + progress + T(60) + T(65) + (100 - progress) + T(66);
    }
    private string RightHtml()
    {
        var html = new StringBuilder(T(67)); bool any = false;
        foreach (var item in achievements.Where(a => a.Category == selectedCategory))
        {
            if (!any) { html.Append(T(72)); any = true; }
            html.Append(T(73));
            string colour = S("highlight-colour");
            if (selectedAchievement == item.Key)
            {
                html.Append(T(74)).Append(colour).Append(T(75)).Append(Quote(item.Name)).Append(T(76)).Append(ProgressHtml(item))
                    .Append(T(77)).Append(colour).Append(T(78)).Append(colour).Append(T(79)).Append(Quote(item.Description)).Append(T(80));
                foreach (var (variable, _) in item.Conditions)
                    html.Append(T(74)).Append(colour).Append(T(82)).Append(T(83))
                        .Append(Quote(Text(item.Strings, variable + "-name", S("error-missing-description"))))
                        .Append(T(84)).Append(ConditionHtml(item, variable)).Append(T(80));
                html.Append(T(85));
            }
            else html.Append(T(86)).Append(item.Key).Append(T(42)).Append(T(87)).Append(Quote(item.Name)).Append(T(88))
                .Append(T(89)).Append(ProgressHtml(item)).Append(T(80));
            html.Append(T(85));
        }
        return html.Append(any ? T(46) : T(47) + S("error-no-achievements-in-category") + T(49)).Append(T(50)).ToString();
    }
    private void DisplayGranted(string key)
    {
        var item = achievements.Single(a => a.Key == key);
        var category = categories.Single(c => c.Kuid == item.Category);
        string html = item.Html ?? T(92) + category.Image + T(93) + T(94) + Quote(item.Name) + T(95) +
            Quote(AsciiUpper(category.Name)) + T(96) + Quote(item.Description) + T(97);
        int size = Math.Min(Math.Min(width, height) - 160, 512);
        int left = Math.Max(36, (width - size) / 2), top = Math.Max(83, (height - size) / 2);
        award = new(html, [left, top, left + size, top + size], ImagesFor(item.Html is null ? category.Kuid : item.Group), false);
        awardKey = key; awardId = ++browserSequence;
    }
    public IReadOnlyList<GslAchievementBrowser83> Browsers => award is null ? [] :
        [new(awardId, [.. award.Rect], "", 0, false, award.CloseEnabled, [5, 0], true, award.Html, [], new(award.Images))];
    public void BrowserEvent(string context, int id, string major, string minor)
    {
        RequireContext(context);
        if (award is null || id != awardId || !((major == "Browser-Button" && minor == "ok") || major == "Browser-Closed"))
            throw new InvalidDataException("Award event has no current source Browser handler.");
        award = null; awardKey = null;
    }
    /// <summary>The original condition owner posts Achievement/Granted after
    /// displaying a newly completed master. Manual show-grant links never post.
    /// A refused native enqueue retains the exact undelivered suffix.</summary>
    public int PublishGranted83(Func<PendingGrant83, bool> publish)
    {
        ArgumentNullException.ThrowIfNull(publish);
        int delivered = 0;
        while (pendingGrants83.Count != 0)
        {
            if (!publish(pendingGrants83[0])) break;
            pendingGrants83.RemoveAt(0); delivered++;
        }
        return delivered;
    }
    public sealed record RuntimeState83(string Schema, string CatalogSha256, float DrivingClock, int BrowserSequence,
        int AwardId, string? AwardKey, int Width, int Height, ulong GrantSequence = 0, PendingGrant83[]? PendingGrants = null);
    public RuntimeState83 Capture() => new("trainzlab-direct-achievements/2", CatalogSha256,
        lastDrivingClock, browserSequence, awardId, awardKey, width, height, grantSequence83, pendingGrants83.ToArray());
    public void Restore(RuntimeState83 state)
    {
        bool legacy = state.Schema == "trainzlab-direct-achievements/1";
        var grants = state.PendingGrants ?? [];
        if ((!legacy && state.Schema != "trainzlab-direct-achievements/2") || state.CatalogSha256 != CatalogSha256 ||
            !float.IsFinite(state.DrivingClock) || state.DrivingClock < 0 || state.BrowserSequence < 0 ||
            state.AwardId < 0 || state.AwardId > state.BrowserSequence || state.Width is < 240 or > 8192 ||
            state.Height is < 240 or > 8192 || (state.AwardKey is not null && !achievements.Any(a => a.Key == state.AwardKey)) ||
            legacy && (state.GrantSequence != 0 || state.PendingGrants is not null) ||
            !legacy && state.PendingGrants is null || grants.Length > achievements.Count ||
            grants.Any(g => g is null || g.Sequence == 0 || g.Sequence > state.GrantSequence || !achievements.Any(a => a.Key == g.AchievementKey)) ||
            grants.Select(g => g.AchievementKey).Distinct(StringComparer.Ordinal).Count() != grants.Length ||
            grants.Zip(grants.Skip(1), (a, b) => a.Sequence >= b.Sequence).Any(invalid => invalid))
            throw new InvalidDataException("Achievements continuation source/owner differs.");
        width = state.Width; height = state.Height;
        if (state.AwardKey is not null) DisplayGranted(state.AwardKey); else { award = null; awardKey = null; }
        lastDrivingClock = state.DrivingClock; browserSequence = state.BrowserSequence; awardId = state.AwardId;
        grantSequence83 = state.GrantSequence; pendingGrants83 = grants.ToList();
        // Main-menu Browser is native transient UI; ordinary world saves retain
        // an active earned award only. Global ledger is never rolled back.
        mainVisible = false;
    }
    private Dictionary<string, string> ImagesFor(string uid)
    {
        string prefix = uid == "447264:1000" ? "" : uid + "/";
        return images.Where(kv => prefix.Length == 0 ? !kv.Key.Contains('/') || kv.Key.StartsWith("achievement/") ||
                kv.Key.StartsWith("condition/") : kv.Key.StartsWith(prefix, StringComparison.Ordinal))
            .ToDictionary(kv => kv.Key[prefix.Length..], kv => kv.Value, StringComparer.Ordinal);
    }
    private string S(string key) => Text(strings, key);
    private static string Text(JsonObject obj, string key, string fallback = "") => obj[key]?.GetValue<string>() is { Length: > 0 } text ? text : fallback;
    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static int CompareKuid(string a, string b)
    {
        var left = a.Split(':').Select(long.Parse).ToArray();
        var right = b.Split(':').Select(long.Parse).ToArray();
        int user = left[0].CompareTo(right[0]);
        return user != 0 ? user : left[1].CompareTo(right[1]);
    }
    private static string VariableKey(string kuid, string name) => "variable-<kuid:" + kuid + ">-" + name;
    private bool Disabled() => Number(store.Get("settings")?["AchievementsDisabled"]) != 0;
    private void RequireContext(string context)
    {
        if (context != ContextToken) throw new InvalidDataException("Achievements request belongs to a different runtime context.");
    }
    private static float Number(JsonNode? value)
    {
        if (value is JsonArray list) value = list.FirstOrDefault();
        if (value?.GetValueKind() == JsonValueKind.True) return 1;
        if (value?.GetValueKind() == JsonValueKind.False) return 0;
        return value is null ? 0 : float.Parse(value.ToJsonString(), CultureInfo.InvariantCulture);
    }
    private static void RequireValue(float value)
    { if (!float.IsFinite(value)) throw new InvalidDataException("Nonfinite Achievements value."); }
    private static string AsciiUpper(string value) => string.Concat(value.Select(c => c is >= 'a' and <= 'z' ? (char)(c - 32) : c));
    private static string Quote(string value) => Regex.Replace(value.Split('\0')[0].Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;"), "\r\n|\n\r|\r|\n", "<br>");
}

internal sealed class DirectAchievementsHost83 : IAchievementsHost83
{
    private readonly DirectAchievementRuntime83 owner;
    public DirectAchievementsHost83(string assets, string store) => owner = new(assets, store, false);
    public SourceAchievements78? Request(string action, int width, int height, string? url = null) => owner.Request(action, width, height, url);
    public void Dispose() { }
}
