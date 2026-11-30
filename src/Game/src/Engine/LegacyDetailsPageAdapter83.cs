namespace TrainzLab.Engine
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;

    /// <summary>Restore the actual old Details-page absence without opening a
    /// Browser, changing vehicle products/schedules or copying a fresh host.</summary>
    public static class LegacyDetailsPageAdapter83
    {
        public const string OriginalSha256="841ba01c129a76fe9162ef2182849e8eacbdf811a6258c345bb04fb2f58f6f08";
        public static JsonElement Prepare(string exactOriginalSnapshotJson,byte[] actualDetailsSource,byte[] actualProductSource)
        {
            string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
            if(Hash(Encoding.UTF8.GetBytes(exactOriginalSnapshotJson))!=OriginalSha256)throw new InvalidDataException("No original Details-page recipe for this file; visible/selected page state cannot be reset.");
            using var source=JsonDocument.Parse(actualDetailsSource);using var products=JsonDocument.Parse(actualProductSource);
            if(source.RootElement.GetProperty("schema").GetString()!="original-vehicle-details-source/1"||source.RootElement.GetProperty("core").GetString()!="-3:10126"||
                products.RootElement.GetProperty("schema").GetString()!="original-vehicle-details-products/1")
                throw new InvalidDataException("Original Details/products provider identity differs.");
            using var snapshot=JsonDocument.Parse(exactOriginalSnapshotJson);
            using var vm=JsonDocument.Parse(snapshot.RootElement.GetProperty("vmStatics").GetString()!);
            // A source Browser helper does not mean a native Details Browser
            // exists. Actual file has no Browser receiver or Details page class.
            foreach(var node in vm.RootElement.GetProperty("nodes").EnumerateArray())
                if(node.GetProperty("type").GetString()=="GSObject")
                {
                    string? clazz=node.GetProperty("fields").GetProperty("class_name").GetString();
                    if(clazz is "Browser" or "VehicleDetails" or "VehicleDetailsBrowser")
                        throw new InvalidDataException("Original Details/native Browser requires its page adapter; it is not empty.");
                }
            return JsonSerializer.SerializeToElement(new{sourceSha256=Hash(actualDetailsSource),productsSha256=Hash(actualProductSource),pages=Array.Empty<object>()});
        }
    }
}
