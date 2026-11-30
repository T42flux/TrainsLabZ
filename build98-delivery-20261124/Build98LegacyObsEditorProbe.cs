using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Backend25;
using TrainzLab.Engine.Surveyor.Native;

string originals = Environment.GetEnvironmentVariable("B98_LEGACY_OBS_SOURCE") ?? throw new InvalidOperationException("Supply the native OBS8 source.");
string editorBank = Environment.GetEnvironmentVariable("B98_LEGACY_OBS_INPUT") ?? throw new InvalidOperationException("Supply the verified editor bank.");
string output = args[1];
var checks = new List<(string Name, bool Passed)>();
void Check(string name, bool passed) => checks.Add((name, passed));
bool Refused(Action read)
{
    try { read(); return false; }
    catch (InvalidDataException) { return true; }
    catch (NotSupportedException) { return true; }
}

byte[] source = File.ReadAllBytes(originals);
byte[] bank = File.ReadAllBytes(editorBank);
var raw = new SurveyorNativeRecords(source, 0, 9);
var editor = new SurveyorNativeRecords(bank, 0, 9);
var rawRows = raw.Records.ToDictionary(row => row.Id);
var rows = editor.Records;
var compact = rows.Where(row => row.Tag == 0x6d6f6273).ToArray();
var typed = rows.Where(row => row.Tag != 0x6d6f6273).ToArray();
Check("OBS8 retains all 22,326 ordered source identities and exact KUIDs", rows.Count == 22326 &&
    rows.Select(row => (row.Id, row.Tag, row.Asset)).SequenceEqual(raw.Records.Select(row => (row.Id, row.Tag, row.Asset))));
Check("Each of 21,607 compact rows retains every original pose word and an explicit Actor1 layer zero",
    compact.Length == 21607 && compact.All(row => row.PayloadLength == 30 &&
        bank[row.PayloadOffset] == 1 && bank[row.PayloadOffset + 29] == 0 &&
        rawRows[row.Id].PayloadLength == 29 && bank.AsSpan(row.PayloadOffset + 1, 28)
            .SequenceEqual(source.AsSpan(rawRows[row.Id].PayloadOffset + 1, 28))));
Check("The 719 typed rows retain tint, pose, name and class-specific tails from the exact original bank",
    typed.Length == 719 && typed.All(row =>
    {
        var before = rawRows[row.Id];
        int a = before.PayloadOffset, b = row.PayloadOffset;
        return row.PayloadLength == before.PayloadLength + 2 && bank[b] == 4 && bank[b + 8] == 0 &&
            bank[b + 9] == 1 && bank[b + 38] == 0 && source.AsSpan(a + 4, 4).SequenceEqual(bank.AsSpan(b + 4, 4)) &&
            source.AsSpan(a + 9, 28).SequenceEqual(bank.AsSpan(b + 10, 28)) &&
            source.AsSpan(a + 37, before.PayloadLength - 37).SequenceEqual(bank.AsSpan(b + 39, row.PayloadLength - 39));
    }));
Check("Reading the legacy editor bank preserves the exact OBS8 bytes", editor.Encode().AsSpan().SequenceEqual(bank));

var references = SurveyorObsLayerAuthority25.ReadAll(bank);
Check("Layer authority reopens every compact and typed actor", references.Count == 22326 && references.All(row => row.Layer == 0));
var example = compact.First(row => row.Asset.Content == 500694 && row.Asset.PackedUser == ((2u << 25) | 33404u));
var exampleTyped = typed[0];
byte[] layered = SurveyorObsLayerAuthority25.Rewrite(bank, [example.Id, exampleTyped.Id], 1);
byte[] layerExpected = (byte[])bank.Clone();
layerExpected[example.PayloadOffset + 29] = 1;
layerExpected[exampleTyped.PayloadOffset + 38] = 1;
Check("Compact and typed layer edits change exactly two original layer bytes", layered.AsSpan().SequenceEqual(layerExpected));

var reopened = new SurveyorNativeRecords(layered, 0, 9);
var actor = reopened.ReadActor(example.Id);
var moved = actor.Position with { ZBits = BitConverter.SingleToUInt32Bits(actor.Position.Z + 2f) };
const uint yaw = 0x3f800000;
reopened.SetActorPose(actor.Id, moved, yaw);
byte[] saved = reopened.Encode();
byte[] poseExpected = (byte[])layerExpected.Clone();
BinaryPrimitives.WriteSingleLittleEndian(poseExpected.AsSpan(example.PayloadOffset + 13), moved.Z);
BinaryPrimitives.WriteUInt32LittleEndian(poseExpected.AsSpan(example.PayloadOffset + 17), yaw);
var savedActor = new SurveyorNativeRecords(saved, 0, 9).ReadActor(actor.Id);
Check("A previously unwitnessed compact KUID can move, rotate and reopen in OBS8 with exact saved bytes",
    saved.AsSpan().SequenceEqual(poseExpected) && savedActor.Asset == example.Asset &&
    savedActor.Position == moved && savedActor.YawBits == yaw && savedActor.Layer == 1);

var wrongGlobal = (byte[])bank.Clone();
BinaryPrimitives.WriteUInt32LittleEndian(wrongGlobal, 9);
Check("An OBS9 compact actor still requires its resolved-spec suffix",
    Refused(() => new SurveyorNativeRecords(wrongGlobal, 0, 9).ReadActor(example.Id)));
var badTail = (byte[])bank.Clone();
badTail[^8] = 9;
Check("The OBS8 family refuses another member's tail", Refused(() => new SurveyorNativeRecords(badTail, 0, 9)));

bool passed = checks.All(check => check.Passed);
string Fingerprint(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed,
    checks = checks.Select(check => new { name = check.Name, passed = check.Passed }),
    sourceSha256 = Fingerprint(source), editorSha256 = Fingerprint(bank), savedSha256 = Fingerprint(saved),
    assemblySha256 = Fingerprint(File.ReadAllBytes(typeof(SurveyorNativeRecords).Assembly.Location)),
    savedActor.Id, savedActor.Asset, savedActor.Layer
}, new JsonSerializerOptions { WriteIndented = true }));
return passed ? 0 : 1;
