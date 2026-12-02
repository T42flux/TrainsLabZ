using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

/// <summary>Validate the map-owned prefix of a prepared authored profile population against its exact TRC.</summary>
internal static class ClassicAuthoredMapRoster98
{
    private const string Trc = "route/mapfile.trc";

    internal static void Verify(SceneAssets assets, JsonElement placement, byte[] sidecar, uint identityCeiling)
    {
        if (!placement.TryGetProperty("mapTrainRoster", out var declaration)) return;

        string path = Path.Combine(assets.AssetsDir, "maps", assets.MapId, "native-source", "route", "mapfile.trc");
        byte[] trc = File.ReadAllBytes(path);
        if (NativeVehicleInitialInputSidecar.Hash(trc) != declaration.GetProperty("sourceSha256").GetString())
            throw new InvalidDataException("Prepared authored map trains differ from the original TRC.");
        var original = new NativeVehiclePopulation93(new Dictionary<string, byte[]> { [Trc] = trc }, routeOnly98: true);
        JsonElement groups = placement.GetProperty("trains");
        if (original.Trains.Count == 0 || original.Trains.Count != declaration.GetProperty("trainCount").GetInt32() ||
            original.Trains.Count > groups.GetArrayLength())
            throw new InvalidDataException("Prepared authored map train counts differ from the original TRC.");

        using var input = JsonDocument.Parse(sidecar);
        JsonElement payload = input.RootElement.GetProperty("payload");
        JsonElement headers = payload.GetProperty("trains"), cars = payload.GetProperty("vehicles");
        if (headers.GetArrayLength() != groups.GetArrayLength() || cars.GetArrayLength() < original.Vehicles.Count)
            throw new InvalidDataException("Prepared authored map train inputs omit the original population.");

        int ordinal = 0;
        for (int i = 0; i < original.Trains.Count; i++)
        {
            var train = original.Trains[i];
            var group = groups[i];
            var header = headers[i];
            int headerOffset = train.RecordOffset + sizeof(uint);
            if (train.Key.Id > identityCeiling || group.GetProperty("sourceMember").GetString() != Trc ||
                group.GetProperty("sourceRecordId").GetUInt32() != train.Key.Id ||
                group.GetProperty("sourceRecordSha256").GetString() != train.RecordSha256 ||
                group.GetProperty("sourceTrainOffset").GetInt32() != headerOffset ||
                header.GetProperty("offset").GetInt32() != headerOffset ||
                !Convert.FromHexString(header.GetProperty("headerHex").GetString()!).AsSpan()
                    .SequenceEqual(trc.AsSpan(headerOffset, 28)) ||
                group.GetProperty("declaredVehicles").GetInt32() != train.Vehicles.Count ||
                group.GetProperty("vehicles").GetArrayLength() != train.Vehicles.Count)
                throw new InvalidDataException("Prepared authored map manager differs from the original TRC.");

            for (int j = 0; j < train.Vehicles.Count; j++)
            {
                var car = train.Vehicles[j];
                var row = group.GetProperty("vehicles")[j];
                var coordinate = cars[ordinal++];
                var proof = coordinate.GetProperty("profileEvidence");
                JsonElement kuid = row.GetProperty("kuid");
                int offset = car.CoordinateOffset;
                if (kuid.GetArrayLength() != 3 || kuid[0].GetInt32() != car.Resource.User ||
                    kuid[1].GetUInt32() != car.Resource.Content || kuid[2].GetUInt32() != car.Resource.Version ||
                    row.GetProperty("name").GetString() != car.Name || row.GetProperty("bodySha256").GetString() != car.BodySha256 ||
                    row.GetProperty("sourceOffset").GetInt32() != offset ||
                    coordinate.GetProperty("consist").GetInt32() != i || coordinate.GetProperty("vehicle").GetInt32() != j ||
                    !Words("direction", car.BodyOffset - 9, 4) || !Words("version", car.BodyOffset, 4) ||
                    !Words("coordinate", offset, 16) || !Words("hoses", offset + 34, 2))
                    throw new InvalidDataException("Prepared authored map vehicle differs from the original TRC.");

                bool Words(string key, int start, int length) =>
                    Convert.FromHexString(proof.GetProperty(key).GetString()!).AsSpan().SequenceEqual(trc.AsSpan(start, length));
            }
        }

        if (groups.EnumerateArray().Skip(original.Trains.Count).Any(row => row.TryGetProperty("sourceMember", out _)))
            throw new InvalidDataException("Unexpected original map train after the declared map population.");
    }
}
