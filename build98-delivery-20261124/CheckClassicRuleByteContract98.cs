using System.Buffers.Binary;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Engine;

const string Script = "worktable.gs";
const string Class = "WorkTable";
const string Method = "$string@WorkTable::GetChildRelationshipIcon(ScenarioBehavior)";
const string Literal = "none";
byte[] baseline = File.ReadAllBytes(args[0]);
byte[] provider = File.ReadAllBytes(args[1]);
Dictionary<string, object> checks = [];

Verify("original extension", baseline, provider, true);
Verify("missing extension", baseline, baseline);
Verify("truncated container", baseline, provider[..^1]);
Verify("mislinked header", baseline, Change(provider, 57));
Verify("changed class", baseline, Replace(provider, "WorkTable\0", "WorkTablf\0"));
Verify("changed constant", baseline, Replace(provider, "none\0", "icon\0"));
Verify("changed executable", baseline, ChangeLastMethod(provider));
Verify("changed existing literal", baseline, Replace(provider, "worktable.gs\0", "worktablf.gs\0"));
Verify("changed dispatch", baseline, ChangedDispatch(provider));

File.WriteAllText(args[2], JsonSerializer.Serialize(new { checks }, new JsonSerializerOptions { WriteIndented = true }));

void Verify(string name, byte[] stock, byte[] source, bool expected = false)
{
    bool result = ClassicRuleByteContract98.Extends(stock, source, Script, Class, Method, Literal);
    checks.Add(name, new { expected, result, providerSha256 = Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant() });
    if (result != expected)
    {
        var read = typeof(ClassicRuleByteContract98).GetMethod("Read", BindingFlags.NonPublic | BindingFlags.Static)!;
        _ = read.Invoke(null, [stock, Script]);
        _ = read.Invoke(null, [source, Script]);
        throw new InvalidOperationException(name + " returned " + result);
    }
    Console.WriteLine("PASS " + name);
}

static byte[] Change(byte[] data, int offset)
{
    byte[] bytes = (byte[])data.Clone();
    bytes[offset] ^= 1;
    return bytes;
}

static byte[] Replace(byte[] data, string search, string replacement)
{
    byte[] pattern = Encoding.Latin1.GetBytes(search);
    int offset = data.AsSpan().LastIndexOf(pattern);
    if (offset < 0 || search.Length != replacement.Length)
        throw new InvalidOperationException("Control did not find a matching span.");
    byte[] bytes = (byte[])data.Clone();
    Encoding.Latin1.GetBytes(replacement).CopyTo(bytes, offset);
    return bytes;
}

static uint U32(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));

static int Section(byte[] bytes, int index)
{
    int offset = 24 + (int)U32(bytes, 20);
    offset += (int)U32(bytes, offset);
    for (int i = 0; i < index; i++)
        offset += (int)U32(bytes, offset);
    return offset;
}

static byte[] ChangedDispatch(byte[] provider)
{
    int section = Section(provider, 2);
    return Change(provider, section + 20);
}

static byte[] ChangeLastMethod(byte[] provider)
{
    int position = provider.AsSpan().LastIndexOf("lgbd"u8);
    if (position < 0 || U32(provider, provider.Length - 24) != 20)
        throw new InvalidOperationException("Unexpected constructor comparison fixture.");
    return Change(provider, provider.Length - 2);
}
