using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Assets;

string auditPath = Environment.GetEnvironmentVariable("B98_PRIVILEGES_AUDIT")
    ?? throw new InvalidOperationException("Set B98_PRIVILEGES_AUDIT to the original CDP rights receipt.");
string userDataRoot = Environment.GetEnvironmentVariable("B98_PRIVILEGES_OUT")
    ?? throw new InvalidOperationException("Set B98_PRIVILEGES_OUT to a fresh directory for probe user data.");
using var report = JsonDocument.Parse(File.ReadAllBytes(auditPath));
const BindingFlags InternalStatic = BindingFlags.NonPublic | BindingFlags.Static;
var readConfig = typeof(ClassicSourceGroundTextures98).GetMethod("BinaryConfig", InternalStatic)!;
var rightsRule = typeof(ClassicSourceGroundTextures98).Assembly.GetType("TrainzLab.Assets.ClassicRightsText98", true)!
    .GetMethod("IsUnrestrictedFlag", InternalStatic)!;

foreach (string key in new[] { "405066:35:1", "86105:60600:2", "447264:1132:1" })
{
    var row = report.RootElement.GetProperty("blocks").EnumerateArray()
        .Single(item => item.GetProperty("provider").GetString() == key);
    byte[] archive = File.ReadAllBytes(row.GetProperty("archive").GetString()!);
    byte[] owner = Owner(archive.AsSpan(16), key, out bool hasOtherOwners);
    byte[] config = OwnerConfig(new PrivilegeProbeFrame(owner).Body);
    Require(Convert.ToHexString(SHA256.HashData(config)).Equals(row.GetProperty("configSha256").GetString(),
        StringComparison.OrdinalIgnoreCase), key + " original config bytes");
    var fields = (Dictionary<string, object>)readConfig.Invoke(null, [config, 0])!;
    var privileges = (Dictionary<string, object>)fields["privileges"];
    var expected = row.GetProperty("privileges");
    Require(privileges.Count == expected.EnumerateObject().Count() && expected.EnumerateObject().All(field =>
        privileges.TryGetValue(field.Name, out var actual) && actual is int flag && flag == field.Value[0].GetInt32()),
        key + " exact integer permits");
    Require((bool)rightsRule.Invoke(null, ["privileges", privileges])!, key + " shared rights rule");

    string caseName = key.Replace(':', '-');
    CheckArchive(caseName, archive);
    // A multi-owner CDP can stop on a different asset. Keep the selected frame byte-identical in a single-owner envelope.
    if (hasOtherOwners)
        CheckArchive(caseName + "-isolated", Envelope(Chunk("assets", 0, owner)));
}

const int user = 8123456;
const int textId = 198410;
const int binaryId = 198411;
const string text = """
    kuid <kuid:8123456:198410>
    kind consist
    username "Classic edit and listing permissions"
    privileges
    {
      permit-edit 0
      permit-commit 0
      permit-listing 1
    }
    consist-list
    {
      car0 { car-kuid <kuid:8123456:198412> car-dir 1 }
    }
    """;
var textSource = Encoding.UTF8.GetBytes(text);
ClassicSourceImports98.QueueFolder(State("text-permit"), $"kuid {user} {textId}",
    new (string, Func<Stream>)[] { ("config.txt", () => new MemoryStream(textSource)) });
RequireQueued("text-permit");
Console.WriteLine("Text consist queued with edit, commit and listing permits.");

Queue("binary-permit", BinaryConsist(Chunk("permit-listing", 1, Integer(0))));
RequireQueued("binary-permit");
Console.WriteLine("Binary consist queued with listing disabled.");

try
{
    Queue("binary-payware", BinaryConsist(Chunk("permit-edit", 1, Integer(0)),
        Chunk("is-payware-content", 1, Integer(1))));
    throw new InvalidOperationException("The payware negative control was queued.");
}
catch (InvalidDataException error)
{
    Require(MentionsRights(error), "nested is-payware-content returned the rights refusal");
    Require(!Directory.Exists(Path.Combine(State("binary-payware"), "editing", "kuid-inbox")),
        "payware refusal published no inbox package");
    Console.WriteLine("Nested payware marker refused: " + error.Message);
}

Console.WriteLine("Passed the Classic privilege checks for three retained CDP owners, two permit controls and one payware control.");

void CheckArchive(string name, byte[] bytes)
{
    try
    {
        Queue(name, bytes);
        Console.WriteLine(name + " queued.");
    }
    catch (InvalidDataException error)
    {
        Require(!MentionsRights(error), name + " stopped in rights validation: " + error.Message);
        Console.WriteLine(name + " subsequent intake gate: " + error.Message);
    }
}

void Queue(string name, byte[] bytes)
{
    using var source = new MemoryStream(bytes, writable: false);
    Require(ClassicSourceImports98.TryQueue(State(name), source), name + " recognized as ACS$");
}

string State(string name) => Path.Combine(userDataRoot, name, "UserData");

void RequireQueued(string name) =>
    Require(Directory.GetFiles(Path.Combine(State(name), "editing", "kuid-inbox"), "*.tlkuid").Length == 1,
        name + " published one package");

byte[] BinaryConsist(params byte[][] permissions) => Envelope(Join(
    Chunk("kuid", 13, Join(Integer(user), Integer(binaryId))),
    Chunk("kind", 3, "consist\0"u8.ToArray()),
    Chunk("username", 3, "Classic listing permissions\0"u8.ToArray()),
    Chunk("privileges", 0, Join(permissions)),
    Chunk("consist-list", 0, Chunk("car0", 0, Join(
        Chunk("car-kuid", 13, Join(Integer(user), Integer(198412))),
        Chunk("car-dir", 1, Integer(1)))))));

static byte[] Owner(ReadOnlySpan<byte> document, string key, out bool hasOtherOwners)
{
    while (!document.IsEmpty)
    {
        var field = new PrivilegeProbeFrame(document);
        document = document[field.Encoded.Length..];
        if (field.Name != "assets") continue;
        var assets = field.Body;
        while (!assets.IsEmpty)
        {
            var asset = new PrivilegeProbeFrame(assets);
            if (asset.Name == "kuid2:" + key || asset.Name == "<kuid2:" + key + ">")
            {
                hasOtherOwners = assets.Length != field.Body.Length || asset.Encoded.Length != assets.Length;
                return asset.Encoded.ToArray();
            }
            assets = assets[asset.Encoded.Length..];
        }
    }
    throw new InvalidDataException("CDP does not contain original owner " + key);
}

static byte[] OwnerConfig(ReadOnlySpan<byte> owner)
{
    using var config = new MemoryStream();
    while (!owner.IsEmpty)
    {
        var field = new PrivilegeProbeFrame(owner);
        if (field.Name is not ("files" or "compression" or "dsid")) config.Write(field.Encoded);
        owner = owner[field.Encoded.Length..];
    }
    return Envelope(config.ToArray());
}

static byte[] Envelope(byte[] body) => Join("ACS$"u8.ToArray(), Integer(1), Integer(0), Integer(body.Length), body);

static byte[] Chunk(string field, byte kind, byte[] body)
{
    byte[] name = Encoding.UTF8.GetBytes(field + "\0");
    return Join(Integer(name.Length + body.Length + 2), [(byte)name.Length], name, [kind], body);
}

static byte[] Integer(int value)
{
    var bytes = new byte[4];
    BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
    return bytes;
}

static byte[] Join(params byte[][] chunks) => chunks.SelectMany(chunk => chunk).ToArray();

static bool MentionsRights(InvalidDataException error) =>
    error.Message.Contains("rights-restricted", StringComparison.OrdinalIgnoreCase) ||
    error.Message.Contains("privileges", StringComparison.OrdinalIgnoreCase);

static void Require(bool pass, string label)
{
    if (!pass) throw new InvalidOperationException(label);
}

readonly ref struct PrivilegeProbeFrame
{
    public readonly string Name;
    public readonly ReadOnlySpan<byte> Encoded, Body;

    public PrivilegeProbeFrame(ReadOnlySpan<byte> source)
    {
        if (source.Length < 6) throw new InvalidDataException("Truncated CDP fixture field.");
        int extent = checked(4 + BinaryPrimitives.ReadInt32LittleEndian(source));
        int nameLength = source[4];
        int valueOffset = 6 + nameLength;
        if (nameLength == 0 || extent < valueOffset || extent > source.Length || source[valueOffset - 2] != 0)
            throw new InvalidDataException("Invalid CDP fixture field.");
        Name = Encoding.UTF8.GetString(source.Slice(5, nameLength - 1));
        Encoded = source[..extent];
        Body = Encoded[valueOffset..];
    }
}
