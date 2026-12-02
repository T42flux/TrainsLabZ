"""Compose the shared Classic source dispatcher with the existing consist and package owners."""


def apply(edit, add):
    add("ClassicSourceImports98.cs")
    add("ClassicSourceImports98.Cdp.cs")
    add("ClassicSourceGroundTextures98.cs")
    add("ClassicSourceGroundTextureInput98.cs")

    owner = "ClassicSourceConsists98.cs"
    for old, new in (
        ("private sealed record Member(", "internal sealed record Member("),
        ("private sealed record Converted(", "internal sealed record Converted("),
        ("private readonly ref struct Frame(", "internal readonly ref struct Frame("),
        ("private static bool IsKuidLeaf(", "internal static bool IsKuidLeaf("),
        ("private static bool IsBucket(", "internal static bool IsBucket("),
        ("private static void RequireConfigPathIdentity(", "internal static void RequireConfigPathIdentity("),
        ("private static (HashSet<SurveyorNativeKuid>? Contents, HashSet<SurveyorNativeKuid> References) ReadPackageEnvelope(",
         "internal static (HashSet<SurveyorNativeKuid>? Contents, HashSet<SurveyorNativeKuid> References) ReadPackageEnvelope("),

        ("private static Frame Next(", "internal static Frame Next("),
        ("private static string ReadNativeText(", "internal static string ReadNativeText("),
        ("private static Converted ConvertConfig(", "internal static Converted ConvertConfig("),
        ("private static void Publish(string", "internal static void Publish(string"),
    ):
        edit(owner, old, new)

    edit(owner, '''    private static void RequireIdentity(Match owner, SurveyorNativeKuid key)
''', '''    internal static void RequireArchiveIdentity(string name, SurveyorNativeKuid key)
    {
        if (name.StartsWith('<') && name.EndsWith('>')) name = name[1..^1];
        RequireIdentity(ArchiveIdentity.Match(name), key);
    }

    private static void RequireIdentity(Match owner, SurveyorNativeKuid key)
''')

    edit(owner, '''        if (manifest.Length > 4 * MaximumConfigBytes)
            throw new InvalidDataException("Classic consist package manifest exceeds 4 MiB.");

        cancellation.ThrowIfCancellationRequested();
        string inbox = Path.Combine(userData, "editing", "kuid-inbox");
''', '''        QueuePreparedMembers(userData, "classic-consists-", manifest, members, cancellation);

        static string Parent(string name) => name[..name.LastIndexOf('/')];
    }

    internal static void QueuePreparedMembers(string userData, string prefix, byte[] manifest,
        IEnumerable<Member> members, CancellationToken cancellation)
    {
        if (manifest.Length > 4 * MaximumConfigBytes)
            throw new InvalidDataException("Classic source package manifest exceeds 4 MiB.");
        cancellation.ThrowIfCancellationRequested();
        string inbox = Path.Combine(userData, "editing", "kuid-inbox");
''')
    edit(owner, '''        string target = Path.Combine(inbox, "classic-consists-" + Hash(manifest) + LocalKuidPackage98.Extension);''',
         '''        string target = Path.Combine(inbox, prefix + Hash(manifest) + LocalKuidPackage98.Extension);''')
    edit(owner, '''        finally { File.Delete(scratch); }

        static string Parent(string name) => name[..name.LastIndexOf('/')];
    }
''', '''        finally { File.Delete(scratch); }
    }
''')

    # The separate ground fixture can still exercise its standalone API from the workspace sources.
    # The game gets only the stream/member entry points in ClassicSourceImports98.
    file = "ClassicSourceGroundTextures98.cs"
    edit(file, "    /// <summary>Reads the complete listing of one asset directory, relative to that asset's root.</summary>",
         "#if CLASSIC_GROUND_STANDALONE_PROBE\n    /// <summary>Reads the complete listing of one asset directory, relative to that asset's root.</summary>")
    edit(file, "    internal static Package ConvertOwner(", "#endif\n\n    internal static Package ConvertOwner(")
    file = "ClassicSourceGroundTextureInput98.cs"
    edit(file, "    private static List<Source> ReadCdp(", "#if CLASSIC_GROUND_STANDALONE_PROBE\n    private static List<Source> ReadCdp(")
    edit(file, "    internal static byte[] DecodeFile(", "#endif\n\n    internal static byte[] DecodeFile(")
    edit(file, "    private readonly ref struct Frame(", "#if CLASSIC_GROUND_STANDALONE_PROBE\n    private readonly ref struct Frame(")
    edit(file, "    internal static byte[] Envelope(", "#endif\n\n    internal static byte[] Envelope(")


apply(edit, add)
