using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TrainzLab.Engine;

internal static class Build98PreparedSceneCacheInputProbe
{
    private const string Map = "miniature-import-yard";
    private const string ChangedMember = "maps/miniature-import-yard/manifest.json";
    private const string Profile = "971234:200002:0";

    public static int Main(string[] args)
    {
        string stock = args[0], original = args[1], stateRoot = args[2], output = args[3];
        Directory.CreateDirectory(stateRoot);
        string changedArchive = Path.Combine(output, "changed-member.zip");
        File.Copy(original, changedArchive);
        using (var archive = ZipFile.Open(changedArchive, ZipArchiveMode.Update))
        using (var member = archive.GetEntry(ChangedMember)!.Open()) member.WriteByte((byte)'!');
        string originalHash = Hash(original);
        string changedHash = Hash(changedArchive);
        using var good = ZipFile.OpenRead(original);
        using var changed = ZipFile.OpenRead(changedArchive);
        using var manifest = new MemoryStream();
        using (var entry = good.GetEntry("scene.json")!.Open()) entry.CopyTo(manifest);
        byte[] receipt = manifest.ToArray();
        string digest = Digest(receipt);
        Require(Digest(ReadEntry(changed, "scene.json")) == digest &&
            good.Entries.Select(entry => entry.FullName).Order().SequenceEqual(changed.Entries.Select(entry => entry.FullName).Order()) &&
            Digest(ReadEntry(changed, ChangedMember)) != Digest(ReadEntry(good, ChangedMember)), "The negative fixture changed the receipt or member set.");
        string[] members = good.Entries.Where(entry => entry.FullName != "scene.json").Select(entry => entry.FullName).ToArray();
        var checks = new List<object>();
        int errors = 0;

        Check("Exact document duplicates each validate and keep one selected route", () =>
        {
            string state = State("document-dupe");
            Require(PreparedRuntimeScenes98.TryQueueArchive(state, original, default), "Initial document selection refused.");
            string view = Present(state);
            var before = Snapshot(Cache(state));
            Require(PreparedRuntimeScenes98.TryQueueArchive(state, original, default) && Present(state) == view, "Exact document duplicate changed the view.");
            Require(before.SequenceEqual(Snapshot(Cache(state))), "A document duplicate changed the sealed cache.");
            return new { members = before.Length };
        });

        Check("Cached document refuses a changed replacement after ordinary removal", () =>
        {
            string state = State("document-replacement");
            Require(PreparedRuntimeScenes98.TryQueueArchive(state, original, default), "Initial document selection refused.");
            Remove(state);
            var before = Snapshot(Cache(state));
            Refuses<InvalidDataException>(() => PreparedRuntimeScenes98.TryQueueArchive(state, changedArchive, default), "differs from its receipt");
            Absent(state);
            Require(before.SequenceEqual(Snapshot(Cache(state))), "The refused ZIP changed the authenticated cache.");
            Require(PreparedRuntimeScenes98.TryQueueArchive(state, original, default), "Exact document reimport refused.");
            _ = Present(state);
            return new { changed = ChangedMember, digest };
        });

        Check("Exact folders use a once-opened short nonseekable provider on first selection and cached reimport", () =>
        {
            string state = State("folder-short");
            var initial = SelectFolder(state);
            string first = Present(state);
            Remove(state);
            var resumed = SelectFolder(state);
            Require(Present(state) == first && initial.Count == members.Length && resumed.Count == members.Length &&
                initial.Values.Concat(resumed.Values).All(stream => stream.ReadCalls >= 1 && stream.Disposed) &&
                resumed.Values.Any(stream => stream.ReadCalls > 2),
                "A folder provider was skipped, reopened, or left open.");
            return new { members = resumed.Count, shortReads = resumed.Values.Sum(stream => stream.ReadCalls) };
        });

        Check("Cached folder refuses changed same-length bytes and missing members without activating", () =>
        {
            string state = Primed("folder-replacement");
            var before = Snapshot(Cache(state));
            Refuses<InvalidDataException>(() => SelectFolder(state, (name, bytes) =>
            {
                if (name == ChangedMember) bytes[0] ^= 1;
                return new ShortStream(bytes);
            }), "differs from its receipt");
            Absent(state);
            Refuses<InvalidDataException>(() => SelectFolder(state, (name, bytes) =>
                name == ChangedMember ? null : new ShortStream(bytes)), "Missing prepared scene member");
            Absent(state);
            Require(before.SequenceEqual(Snapshot(Cache(state))), "A refused folder changed the authenticated cache.");
            return new { changed = ChangedMember };
        });

        Check("Cached folder bounds an overlong nonseekable provider by the authenticated member size", () =>
        {
            string state = Primed("folder-bound");
            ShortStream? stream = null;
            Refuses<InvalidDataException>(() => SelectFolder(state, (name, bytes) => name == ChangedMember
                ? stream = new ShortStream(bytes, continuous: true) : new ShortStream(bytes)), "exceeds its bound");
            int length = good.GetEntry(ChangedMember) is { } entry ? (int)entry.Length : throw new InvalidOperationException();
            Require(stream is not null && stream.BytesRead > length && stream.BytesRead <= length + ShortStream.Chunk && stream.Disposed,
                "The provider read exceeded the cached size plus one short read.");
            Absent(state);
            return new { cachedLength = length, bytesRead = stream!.BytesRead };
        });

        Check("Cancellation during cached verification leaves the withdrawn route hidden", () =>
        {
            string state = Primed("folder-cancel");
            using var stop = new CancellationTokenSource();
            Refuses<OperationCanceledException>(() => SelectFolder(state, (name, bytes) => new ShortStream(bytes,
                onRead: name == ChangedMember ? stop.Cancel : null), stop.Token), "canceled");
            Absent(state);
            return new { canceled = stop.IsCancellationRequested };
        });

        Check("A bad document selection cannot clear an already queued withdrawal", () =>
        {
            string state = State("pending-withdrawal");
            Require(PreparedRuntimeScenes98.TryQueueArchive(state, original, default), "Initial selection refused.");
            RequestRemoval(state);
            Refuses<InvalidDataException>(() => PreparedRuntimeScenes98.TryQueueArchive(state, changedArchive, default), "differs from its receipt");
            Absent(state);
            return new { withdrawn = true };
        });

        Check("Two concurrent exact providers each validate input and select the same cached scene", () =>
        {
            string state = State("concurrent-publication");
            using var race = new Barrier(2);
            Task<int> Queue() => Task.Run(() =>
            {
                using var archive = ZipFile.OpenRead(original);
                int opened = 0;
                using var header = new ShortStream(receipt);
                Require(PreparedRuntimeScenes98.TryQueueFolder(state, header, name =>
                {
                    if (++opened == 1 && !race.SignalAndWait(TimeSpan.FromSeconds(10)))
                        throw new TimeoutException("The second provider never began validation.");
                    return new ShortStream(ReadEntry(archive, name));
                }, default), "A concurrent folder selection refused.");
                return opened;
            });
            var first = Queue();
            var second = Queue();
            Task.WaitAll(first, second);
            Require(first.Result == members.Length && second.Result == members.Length, "A verified concurrent source had to reopen a member.");
            _ = Present(state);
            return new { first = first.Result, second = second.Result };
        });

        Check("Fresh game window input is the exact cached document reselected through the shared provider", () =>
        {
            string state = Path.Combine(State("visible-reimport"), "authored-state");
            Require(PreparedRuntimeScenes98.TryQueueArchive(state, original, default), "Initial document selection refused.");
            Remove(state);
            var before = Snapshot(Cache(state));
            Refuses<InvalidDataException>(() => PreparedRuntimeScenes98.TryQueueArchive(state, changedArchive, default), "differs from its receipt");
            Absent(state);
            Require(PreparedRuntimeScenes98.TryQueueArchive(state, original, default), "Exact cached reimport refused.");
            Require(before.SequenceEqual(Snapshot(Cache(state))), "The visible game input did not reuse the exact authenticated cache.");
            _ = Present(state);
            return new { state, package = Cache(state), digest };
        });

        Require(originalHash == Hash(original) && changedHash == Hash(changedArchive), "A source archive changed during validation.");
        var result = new { passed = errors == 0, errors, checks, digest, originalHash, changedHash,
            dll = Hash(typeof(PreparedRuntimeScenes98).Assembly.Location), original, changedArchive };
        File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        return errors == 0 ? 0 : 1;

        void Check(string name, Func<object> action)
        {
            try { checks.Add(new { name, ok = true, detail = action() }); }
            catch (Exception error)
            {
                errors++;
                checks.Add(new { name, ok = false, detail = error.ToString() });
            }
        }

        string State(string name) => Path.Combine(stateRoot, name);
        string Cache(string state) => Path.Combine(state, "UserData/editing/kuid-inbox/prepared-scenes/.queued", digest);

        string Primed(string name)
        {
            string state = State(name);
            Require(PreparedRuntimeScenes98.TryQueueArchive(state, original, default), "Document priming selection refused.");
            Remove(state);
            return state;
        }

        string Present(string state)
        {
            string view = PreparedRuntimeScenes98.Resolve(stock, state);
            var model = new ShellMenuModel(view);
            Require(view != stock && model.Routes.Count(route => route.Id == Map) == 1 &&
                model.Sessions(Map).Count(session => session.SourceIdentity == Profile && session.State == "playable") == 1,
                "The intended authored route/profile did not appear exactly once.");
            return view;
        }

        void Absent(string state) => Require(PreparedRuntimeScenes98.Resolve(stock, state) == stock, "A refused selection restored a withdrawn route.");

        void RequestRemoval(string state)
        {
            var remove = typeof(PreparedRuntimeScenes98).GetMethod("QueueLibraryRemoval98", BindingFlags.NonPublic | BindingFlags.Static)!;
            string status = (string)remove.Invoke(null, [Present(state), state, Map, digest])!;
            Require(status.StartsWith("Route removal queued.", StringComparison.Ordinal), status);
        }

        void Remove(string state)
        {
            RequestRemoval(state);
            Absent(state);
        }

        Dictionary<string, ShortStream> SelectFolder(string state, Func<string, byte[], ShortStream?>? transform = null,
            CancellationToken cancellation = default)
        {
            var opened = new Dictionary<string, ShortStream>(StringComparer.Ordinal);
            using var header = new ShortStream(receipt);
            Require(PreparedRuntimeScenes98.TryQueueFolder(state, header, name =>
            {
                byte[] contents = ReadEntry(good, name);
                ShortStream? stream = transform is null ? new ShortStream(contents) : transform(name, contents);
                if (stream is not null) opened.Add(name, stream);
                return stream;
            }, cancellation), "Folder provider refused.");
            return opened;
        }
    }

    private static void Refuses<T>(Action action, string text) where T : Exception
    {
        try { action(); }
        catch (T error) when (error.Message.Contains(text, StringComparison.OrdinalIgnoreCase)) { return; }
        throw new InvalidOperationException("Expected refusal: " + text);
    }

    private static string[] Snapshot(string root) => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal).Select(path => Path.GetRelativePath(root, path) + " " + Hash(path)).ToArray();

    private static byte[] ReadEntry(ZipArchive zip, string name)
    {
        using var data = zip.GetEntry(name)!.Open();
        using var output = new MemoryStream();
        data.CopyTo(output);
        return output.ToArray();
    }

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class ShortStream(byte[] bytes, bool continuous = false, Action? onRead = null) : Stream
    {
        public const int Chunk = 13;
        public int ReadCalls { get; private set; }
        public int BytesRead { get; private set; }
        public bool Disposed { get; private set; }
        public override bool CanRead => !Disposed;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (++ReadCalls == 2) onRead?.Invoke();
            int take = Math.Min(Math.Min(count, Chunk), Math.Max(0, bytes.Length - BytesRead));
            if (take != 0) bytes.AsSpan(BytesRead, take).CopyTo(buffer.AsSpan(offset));
            else if (continuous)
            {
                take = Math.Min(count, Chunk);
                buffer.AsSpan(offset, take).Clear();
            }
            BytesRead += take;
            return take;
        }

        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
    }
}
