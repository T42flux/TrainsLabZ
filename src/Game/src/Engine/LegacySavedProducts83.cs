namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;

    /// <summary>Actual saved application inventories, never authored defaults
    /// or the unrelated empty VM IndustryProductInfoCollection helper.</summary>
    public static class LegacySavedProducts83
    {
        public const string OriginalSha256="841ba01c129a76fe9162ef2182849e8eacbdf811a6258c345bb04fb2f58f6f08";
        public static Dictionary<uint,NativeProductInventory> Prepare(string exactOriginalSnapshotJson,SessionSnapshotDoc actualDetachedCandidate)
        {
            if(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(exactOriginalSnapshotJson))).ToLowerInvariant()!=OriginalSha256)
                throw new InvalidDataException("Unknown original product history cannot use this recipe.");
            var options=new JsonSerializerOptions{PropertyNameCaseInsensitive=true};
            using var original=JsonDocument.Parse(exactOriginalSnapshotJson);
            var trains=original.RootElement.GetProperty("trains").Deserialize<List<SnapshotTrain>>(options)
                ??throw new InvalidDataException("Original product application roster is absent.");
            var expected=Rows(trains);var actual=Rows(actualDetachedCandidate.Trains);
            if(expected.Count!=actual.Count||expected.Keys.Any(k=>!actual.ContainsKey(k)))
                throw new InvalidDataException("Actual candidate product membership differs from the original saved identities.");
            foreach(var pair in expected)
            {
                var a=actual[pair.Key];var e=pair.Value;
                if(a.Consist!=e.Consist||a.Vehicle!=e.Vehicle||JsonSerializer.Serialize(a.Products)!=JsonSerializer.Serialize(e.Products))
                    throw new InvalidDataException("Actual candidate products differ from authoritative saved queues/identity.");
            }
            return expected.ToDictionary(p=>p.Key,p=>NativeProductInventory.Restore(p.Value.Products));
        }
        private sealed record Row(int? Consist,int? Vehicle,NativeProductInventory.Snapshot Products);
        private static Dictionary<uint,Row> Rows(IEnumerable<SnapshotTrain> trains)
        {
            var rows=new Dictionary<uint,Row>();
            foreach(var train in trains)
            {
                if(train.VehicleDynamics is not{} dynamics||dynamics.Length!=train.Vehicles.Count)
                    throw new InvalidDataException("Saved product physics/vehicle order is incomplete.");
                for(int i=0;i<dynamics.Length;i++)
                {
                    var car=train.Vehicles[i];var products=dynamics[i]?.Products;
                    if(car.NativeIdentity==0||products is null||!products.Valid()||!rows.TryAdd(car.NativeIdentity,new(car.SourceConsistIndex,car.SourceVehicleIndex,products)))
                        throw new InvalidDataException("Saved product identity/queues are absent, duplicated or invalid.");
                }
            }
            return rows;
        }
    }
}
