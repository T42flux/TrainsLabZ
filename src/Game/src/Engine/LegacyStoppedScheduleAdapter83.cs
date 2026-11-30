namespace TrainzLab.Engine
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;

    /// <summary>Finite source-admission recipe for the actual inactive old file.
    /// It does not turn a DriveSchedule asset definition into an executing Train
    /// timetable, and never creates a pending/completed schedule by default.</summary>
    public static class LegacyStoppedScheduleAdapter83
    {
        public const string OriginalSha256="841ba01c129a76fe9162ef2182849e8eacbdf811a6258c345bb04fb2f58f6f08";
        public const string ScheduleSourceSha256="3a62d1c260c9bbecb102ab725f0e9662e9baad5f64825bb2ac06d2826d47b514";
        public sealed record Evidence83(int NativeTrains,int ApplicationDrivers,int DriverQueues,int OriginalThreads,int OriginalMessages,int ScheduleRules,int ScheduleAssetDefinitions);
        public sealed record Prepared83(JsonElement State,Evidence83 Evidence,string Provenance);
        public static Prepared83 Prepare(string originalSnapshotJson,byte[] actualInstalledScheduleSource)
        {
            string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if(Hash(Encoding.UTF8.GetBytes(originalSnapshotJson))!=OriginalSha256)throw new InvalidDataException("No stopped-schedule recipe for this original file; active history cannot be reset.");
            if(Hash(actualInstalledScheduleSource)!=ScheduleSourceSha256)throw new InvalidDataException("Original installed schedule source changed.");
            using var outer=JsonDocument.Parse(originalSnapshotJson);var doc=outer.RootElement;
            using var vm=JsonDocument.Parse(doc.GetProperty("vmStatics").GetString()!);var top=vm.RootElement;var nodes=top.GetProperty("nodes");
            JsonElement Node(JsonElement r)=>nodes[r.GetProperty("ref").GetInt32()];
            JsonElement Field(JsonElement dict,string name)
            {
                var found=Node(dict).GetProperty("items").EnumerateArray().Where(p=>p[0].ValueKind==JsonValueKind.String&&p[0].GetString()==name).ToArray();
                if(found.Length!=1)throw new InvalidDataException("Missing/duplicate original schedule boundary "+name);return found[0][1];
            }
            int Count(JsonElement r)=>Node(r).GetProperty("items").GetArrayLength();
            var root=top.GetProperty("root");var host=Field(root,"host");
            int threads=Count(Field(root,"threads")),messages=Count(Field(root,"queue"));
            if(threads!=0||messages!=0)throw new InvalidDataException("Original scheduled work requires its semantic adapter; it cannot become an empty timetable.");
            var drivers=doc.GetProperty("trains").EnumerateArray().Where(t=>t.TryGetProperty("driver",out var d)&&d.ValueKind==JsonValueKind.Object)
                .Select(t=>t.GetProperty("driver")).Concat(doc.GetProperty("unassignedDrivers").EnumerateArray()).ToArray();
            foreach(var driver in drivers)
                if(driver.GetProperty("running").GetBoolean()||driver.GetProperty("commands").GetArrayLength()!=0||driver.GetProperty("index").GetInt32()!=0||
                    driver.TryGetProperty("waitUntil",out var wait)&&wait.ValueKind!=JsonValueKind.Null)
                    throw new InvalidDataException("A source driver schedule is active; no empty schedule substitution is permitted.");
            var classes=nodes.EnumerateArray().Where(n=>n.GetProperty("type").GetString()=="GSObject").Select(n=>n.GetProperty("fields").GetProperty("class_name").GetString()).ToArray();
            int rules=classes.Count(c=>c is "ScheduleRule" or "DriverScheduleRule" or "AITrainScope");
            if(rules!=0)throw new InvalidDataException("Original timetable/driver schedule instance must be migrated, not restarted.");
            int assetDefinitions=classes.Count(c=>c=="DriveScheduleCommand");
            var state=JsonSerializer.SerializeToElement(new{sourceSha256=ScheduleSourceSha256,tables=Array.Empty<object>(),commands=Array.Empty<object>(),pages=Array.Empty<object>()});
            return new(state,new(doc.GetProperty("native").GetProperty("trains").GetArrayLength(),drivers.Length,Count(Field(host,"driver_objs")),threads,messages,rules,assetDefinitions),
                "Recovered actual stopped/unscheduled boundary: no original schedule instances, driver work, threads, queued messages or native Browser pages. Source command asset definition remains metadata, not execution. Current installed manifest is exact; no host Capture or source activation.");
        }
    }
}
