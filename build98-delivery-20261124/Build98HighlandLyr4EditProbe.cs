using System.Buffers.Binary;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.CoreOperations18;
using TrainzLab.Engine.Surveyor.Native;

string output = Path.GetFullPath(args[1]);
string delivery = Path.GetDirectoryName(output)!;
string raw = Path.Combine(delivery, "trainz22-route-dependencies-live98");
string rawSession = Path.Combine(raw, "highland-steaming-chips-session-source");
byte[] route = File.ReadAllBytes(Path.Combine(raw, "highland-trs22-map-source", "mapfile.lyr"));
byte[] session = File.ReadAllBytes(Path.Combine(rawSession, "profile.lyr"));
byte[] profile = File.ReadAllBytes(Path.Combine(rawSession, "profile.dat"));
byte[] track = File.ReadAllBytes(Path.Combine(delivery, "r563-highland-surveyor-cohort-core-r2", "maps",
    "highland-valley-industries-trs22", "surveyor", "bundles", "852338-100185", "route", "mapfile.trk"));
Require(Hash(route) == "9747d09e910e3671ea1fb3bd027d9c11ba8e58cf52dde9f5ed2b146479f1553f" &&
    Hash(session) == "ae989a0ed700c6ffa8bce92c663913bfcf64db582ade60270366044e68fe6b7d", "Wrong source LYR4 banks.");
var baseline = new SurveyorLayerMembership18(route, session);
var bank = new SurveyorLayerMembership18(route, session);
Require(bank.Encode(1).AsSpan().SequenceEqual(route) && bank.Encode(2).AsSpan().SequenceEqual(session) &&
    bank.Row(0).Flags == 1 && bank.Row(128).Flags == 1 && bank.EffectiveFlags(0) == 1,
    "Original LYR4 no-op, slots or flags changed.");

byte[] routeName = Encoding.UTF8.GetBytes("Highland — Renamed Route Layer\0");
byte[] sessionName = Encoding.UTF8.GetBytes("Тест сессии\0");
Require(bank.Rename(0, routeName) && !bank.Rename(0, routeName) && bank.Rename(128, sessionName), "Rename callbacks differ.");
Require(bank.SetRawFlags(0, 3) && !bank.SetRawFlags(0, 3) && bank.SetRawFlags(128, 5), "Lock/visibility row callbacks differ.");
Require(bank.SetExistingRouteVisibilityOverride(0, true) && !bank.SetExistingRouteVisibilityOverride(0, true),
    "Existing profile visibility override callbacks differ.");
bank.ValidateSave(route, session, Array.Empty<byte>(), Array.Empty<byte>());

byte[] wantedRoute = Expected(route, 6, routeName, 3);
byte[] wantedSession = Expected(session, 9, sessionName, 5);
wantedSession[6] = 4;
var reopened = new SurveyorLayerMembership18(bank.Encode(1), bank.Encode(2));
Require(reopened.Encode(1).AsSpan().SequenceEqual(wantedRoute) && reopened.Encode(2).AsSpan().SequenceEqual(wantedSession) &&
    reopened.Row(0).NameBytes.AsSpan().SequenceEqual(routeName) && reopened.Row(128).NameBytes.AsSpan().SequenceEqual(sessionName) &&
    reopened.EffectiveFlags(0) == 7 && reopened.EffectiveFlags(128) == 5,
    "Edited LYR4 reopen changed bytes outside the selected fields or lost the original effective flags.");

var document = baseline.ExistingDocument();
Require(document.Rename(0, routeName) && document.Rename(128, sessionName) && document.SetRawFlags(0, 3) &&
    document.SetRawFlags(128, 5) && document.SetExistingRouteVisibilityOverride(0, true) &&
    document.Encode(1).AsSpan().SequenceEqual(wantedRoute) && document.Encode(2).AsSpan().SequenceEqual(wantedSession),
    "The existing-slot owner diverged from the main editor membership writer.");

int rejected = 0;
Reject<NotSupportedException>(() => bank.SetRawFlags(0, 0));
Reject<NotSupportedException>(() => bank.SetRawFlags(0, 9));
Reject<NotSupportedException>(() => bank.SetVisibilityOverride(0, null));
Reject<NotSupportedException>(() => bank.Create(1, routeName, 0));
Reject<NotSupportedException>(() => bank.Create(129, sessionName, 0));
Reject<InvalidDataException>(() => new SurveyorNativeLayers(Changed(wantedRoute, 5, 1), 1));
Reject<InvalidDataException>(() => new SurveyorNativeLayers(Changed(wantedSession, 8, 129), 2));
Reject<InvalidDataException>(() => new SurveyorNativeLayers(Changed(wantedSession, 5, 1), 2));
Reject<InvalidDataException>(() => new SurveyorNativeLayers(Changed(wantedSession, 6, 2), 2));
Reject<InvalidDataException>(() => new SurveyorNativeLayers(Changed(wantedSession, wantedSession.Length - 4, 0), 2));
Reject<InvalidDataException>(() => new SurveyorNativeLayers(Changed(wantedRoute, wantedRoute.Length - 3, 1), 1));
Require(bank.Encode(1).AsSpan().SequenceEqual(wantedRoute) && bank.Encode(2).AsSpan().SequenceEqual(wantedSession),
    "A rejected edit changed the live layer table.");

var retained = typeof(SurveyorNativeLayers).Assembly.GetType("TrainzLab.Engine.Surveyor.Backend20.SurveyorHighlandProfileRetention98", true)!;
var preserve = retained.GetMethod("Preserve", BindingFlags.Static | BindingFlags.NonPublic)!;
var original = Cohort(route, session, profile, track);
var edited = Cohort(wantedRoute, wantedSession, profile, track);
Require(Retained(original, edited) && Retained(edited, edited), "Saved layer changes failed the paired Highland retain/reopen guard.");
Reject<InvalidDataException>(() => Retained(original, Cohort(wantedRoute, wantedSession, Changed(profile, 0, 0xFF), track)));
Reject<InvalidDataException>(() => Retained(original, Cohort(wantedRoute, wantedSession, profile, Changed(track, 0, 0xFF))));
Reject<InvalidDataException>(() => Retained(original, Cohort(wantedRoute, Changed(wantedSession, wantedSession.Length - 4, 0), profile, track)));

Require(reopened.Rename(0, baseline.Row(0).NameBytes) && reopened.Rename(128, baseline.Row(128).NameBytes) &&
    reopened.SetRawFlags(0, 1) && reopened.SetRawFlags(128, 1) && reopened.SetExistingRouteVisibilityOverride(0, false) &&
    reopened.Encode(1).AsSpan().SequenceEqual(route) && reopened.Encode(2).AsSpan().SequenceEqual(session),
    "Restoring the original fields did not restore both source files byte for byte.");
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, rejected, originalRoute = Hash(route), originalSession = Hash(session),
    editedRoute = Hash(wantedRoute), editedSession = Hash(wantedSession), profile = Hash(profile), track = Hash(track),
    routeFootprint = "length and name at 6, flag at end-5", sessionFootprint = "length and name at 9, flag at end-5, visibility entry flag at 6"
}, new JsonSerializerOptions { WriteIndented = true }));

bool Retained(Dictionary<string, byte[]> before, Dictionary<string, byte[]> after)
{
    try { return (bool)preserve.Invoke(null, [before, after])!; }
    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException inner) { throw inner; }
}

void Reject<T>(Action edit) where T : Exception
{
    try { edit(); }
    catch (T) { rejected++; return; }
    throw new InvalidDataException("An unsupported LYR4 change was accepted.");
}

static Dictionary<string, byte[]> Cohort(byte[] route, byte[] session, byte[] profile, byte[] track) => new()
{
    ["route/mapfile.lyr"] = route, ["session/profile.lyr"] = session,
    ["session/profile.dat"] = profile, ["route/mapfile.trk"] = track
};

static byte[] Expected(byte[] source, int lengthOffset, byte[] name, byte flags)
{
    const int authoredNameLength = 30;
    byte[] expected = new byte[source.Length + name.Length - authoredNameLength];
    source.AsSpan(0, lengthOffset).CopyTo(expected);
    BinaryPrimitives.WriteInt32LittleEndian(expected.AsSpan(lengthOffset), name.Length);
    name.CopyTo(expected, lengthOffset + sizeof(int));
    expected[^5] = flags;
    source.AsSpan(source.Length - 4).CopyTo(expected.AsSpan(expected.Length - 4));
    return expected;
}

static byte[] Changed(byte[] bytes, int index, byte value)
{
    byte[] copy = bytes.ToArray();
    copy[index] = value;
    return copy;
}

static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static void Require(bool value, string message)
{
    if (!value) throw new InvalidDataException(message);
}
