using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Source interface-table text for recovered Driver world events.
/// The event's raw constructor flag is not treated as a message priority.</summary>
public sealed class NativeDriverMessageText
{
    private static readonly ConcurrentDictionary<string,NativeDriverMessageText> Cache=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> strings;
    private NativeDriverMessageText(byte[] bytes)
    {
        using var doc=JsonDocument.Parse(bytes);
        if(doc.RootElement.GetProperty("schema").GetString()!="original-script-global-strings/1")
            throw new InvalidDataException("Unknown original interface string-table schema.");
        string table=doc.RootElement.GetProperty("default").GetString()!;
        strings=doc.RootElement.GetProperty("tables").GetProperty(table).EnumerateObject()
            .Where(p=>p.Value.ValueKind==JsonValueKind.String).ToDictionary(p=>p.Name,p=>p.Value.GetString()!,StringComparer.Ordinal);
    }
    public static NativeDriverMessageText Load(string assetsDirectory)
    {
        byte[] bytes=File.ReadAllBytes(Path.Combine(assetsDirectory,"backend","script-global-strings-v1.json"));
        string hash=Convert.ToHexString(SHA256.HashData(bytes));
        return Cache.GetOrAdd(hash,_=>new(bytes));
    }
    internal string InterfaceText98(string key) => strings.TryGetValue(key,out string? text)
        ? text : throw new InvalidDataException("Original interface text is absent: " + key);

    public string Format(NativeWorldDriverMessages.Event message)
    {
        NativeWorldDriverMessages.Validate(message);
        if(!strings.TryGetValue(message.FormatKey,out string? text))
            throw new InvalidDataException("Original driver-message text is absent: "+message.FormatKey);
        if (message.JunctionName98 is { } junctionName)
            return text.Replace("$(JUNCTION_NAME)", junctionName, StringComparison.Ordinal);
        // Original 0x86f704 stores a 32-bit signed integer in the formatting pack.
        string consistId = unchecked((int)message.ConsistId).ToString(CultureInfo.InvariantCulture);
        text = message.SecondConsistId is uint secondConsistId
            ? text.Replace("$(CONSIST_ID1)", consistId, StringComparison.Ordinal)
                .Replace("$(CONSIST_ID2)", unchecked((int)secondConsistId).ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            : text.Replace("$(CONSIST_ID)", consistId, StringComparison.Ordinal);
        if(text.Contains("$(",StringComparison.Ordinal))
            throw new InvalidDataException("Original driver-message parameters have not been supplied: "+message.FormatKey);
        return text;
    }
}
