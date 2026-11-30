using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

public interface IGslDriverCommandAssetSource
{
    DriverCommandAssetAvailability? GslDriverCommandAssets { get; }
}

public readonly record struct GslDriverCommandAssetRequest(long Sequence, int ReplyId,
    int FeedId, long Revision, string Kuid, bool Expected, bool Used);

public sealed partial class GslHost
{
    private readonly ConcurrentQueue<GslDriverCommandAssetRequest> _driverCommandAssetRequests = new();
    private readonly ConcurrentDictionary<long,GslDriverCommandAssetRequest> _pendingDriverCommandAssets = new();
    private readonly ConcurrentDictionary<long,byte> _queuedDriverCommandAssets = new();
    private long _driverCommandAssetAcknowledged;
    private int _lastDriverCommandAssetReply;
    public int PendingDriverCommandAssetRequests => _pendingDriverCommandAssets.Count;
    public long DriverCommandAssetAcknowledged => _driverCommandAssetAcknowledged;
    public int DriverCommandAssetsAccepted { get; private set; }
    public int DriverCommandAssetsRefused { get; private set; }
    public string LastDriverCommandAssetResult { get; private set; } = "";

    /// <summary>Same authoritative payload for frame, immediate save and
    /// candidate restore. Module2 is the Driver simulation context; absent
    /// simulation state does not manufacture a module value.</summary>
    public static object? DriverCommandAssetPayload(DriverCommandAssetAvailability? state)
        => state is { Initialized:true } ? new {
            module=2, revision=state.Revision, installed=state.Installed.ToArray(), used=state.Used.ToArray()
        } : null;

    /// <summary>Append inside the existing frame object before its closing brace.
    /// The installed catalog, ordered world list and revision share one owner.</summary>
    private void AppendDriverCommandAssets(StringBuilder sb, IGslStateSource source)
    {
        sb.Append(",\"driver_command_ack\":").Append(_driverCommandAssetAcknowledged);
        if (source is IGslDriverCommandAssetSource { GslDriverCommandAssets: { Initialized:true } state })
            sb.Append(",\"driver_command_assets\":").Append(JsonSerializer.Serialize(DriverCommandAssetPayload(state)));
    }

    /// <summary>Invoke from the ordinary frame-reply parser. Retransmissions
    /// retain their exact invocation identity until accepted/named-refused.</summary>
    private void ParseDriverCommandAssetRequests(JsonElement commands, int replyId)
    {
        if (replyId < 0 || replyId < _lastDriverCommandAssetReply) return;
        _lastDriverCommandAssetReply = replyId;
        foreach (var row in commands.EnumerateArray().OrderBy(x => x.GetProperty("seq").GetInt64()))
        {
            long seq = row.GetProperty("seq").GetInt64();
            if (seq <= _driverCommandAssetAcknowledged) continue;
            var request = new GslDriverCommandAssetRequest(seq, replyId,
                row.GetProperty("feed_id").GetInt32(), row.GetProperty("revision").GetInt64(),
                row.GetProperty("kuid").GetString() ?? "", row.GetProperty("expected").GetBoolean(), row.GetProperty("used").GetBoolean());
            if (seq <= 0 || request.FeedId <= 0 || request.Revision <= 0 || request.Kuid.Length is 0 or >256)
                throw new InvalidDataException("Invalid VM world DriverCommand asset mutation.");
            if (_pendingDriverCommandAssets.TryGetValue(seq, out var previous) && (previous with { ReplyId=replyId }) != request)
                throw new InvalidDataException("VM world DriverCommand mutation changed its retained payload.");
            _pendingDriverCommandAssets[seq] = request;
            if (_queuedDriverCommandAssets.TryAdd(seq,0)) _driverCommandAssetRequests.Enqueue(request);
        }
    }

    public IEnumerable<GslDriverCommandAssetRequest> DrainDriverCommandAssetRequests()
    {
        while (_driverCommandAssetRequests.TryDequeue(out var request))
        {
            _queuedDriverCommandAssets.TryRemove(request.Sequence,out _);
            if (_pendingDriverCommandAssets.ContainsKey(request.Sequence)) yield return request;
        }
    }

    public void AcknowledgeDriverCommandAssetRequest(long sequence, bool accepted, string reason)
    {
        if (_pendingDriverCommandAssets.Keys.Any(x => x < sequence))
            throw new InvalidOperationException("Complete world DriverCommand requests in sequence order.");
        if (!_pendingDriverCommandAssets.TryRemove(sequence,out _))
            throw new InvalidOperationException("World DriverCommand mutation is not pending.");
        _driverCommandAssetAcknowledged = sequence;
        if (accepted) DriverCommandAssetsAccepted++; else DriverCommandAssetsRefused++;
        LastDriverCommandAssetResult = reason;
    }

    /// <summary>Call on the engine thread after Poll, before another feed/save.
    /// True means authoritative availability changed and the session is dirty.</summary>
    public bool ApplyDriverCommandAssetRequests(TrainSim world)
    {
        bool changed = false;
        foreach (var request in DrainDriverCommandAssetRequests())
        {
            bool accepted = VmDriverCommandAssetPolicy.TryApply(world.DriverCommandAssets, request, out bool mutation, out string reason);
            changed |= mutation;
            AcknowledgeDriverCommandAssetRequest(request.Sequence, accepted, reason);
        }
        return changed;
    }
}

public static class VmDriverCommandAssetPolicy
{
    public static bool TryApply(DriverCommandAssetAvailability state, GslDriverCommandAssetRequest request,
        out bool changed, out string reason)
    {
        changed = false;
        if (!state.Initialized || !state.IsInstalled(request.Kuid))
        { reason="VM DriverCommand mutation has no installed world asset owner."; return false; }
        bool current = state.IsUsed(request.Kuid);
        if (current == request.Used)
        { reason="World DriverCommand availability already has the requested value."; return true; }
        if (request.FeedId <= 0 || request.Revision != state.Revision || current != request.Expected)
        { reason="VM DriverCommand mutation predates the current world asset list."; return false; }
        changed = state.SetUsed(request.Kuid, request.Used);
        reason="World DriverCommand availability updated; driver orders retained.";
        return true;
    }
}
