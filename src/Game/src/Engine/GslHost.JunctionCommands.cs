using System.Collections.Concurrent;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>An actual VM setter invocation, retained until the engine applies or names its
/// refusal. Expected is the VM's prior point state; FeedId identifies its authoritative feed.</summary>
public readonly record struct GslJunctionCommand(long Sequence,int ReplyId,int FeedId,int Node,
    string Method,int Expected,int Direction);

public sealed partial class GslHost
{
    private readonly ConcurrentQueue<GslJunctionCommand> _junctionCommands=new();
    private readonly ConcurrentDictionary<long,GslJunctionCommand> _pendingJunctionCommands=new();
    private readonly ConcurrentDictionary<long,byte> _queuedJunctionCommands=new();
    private readonly Dictionary<int,int> _lastPlayerJunctionRequest=new();
    private long _junctionCommandAcknowledged;
    private int _lastJunctionReplyId;
    public int PendingJunctionCommands=>_pendingJunctionCommands.Count;
    public long JunctionCommandsAcknowledged=>_junctionCommandAcknowledged;
    public int JunctionCommandsAccepted {get;private set;}
    public int JunctionCommandsRefused {get;private set;}
    public string LastJunctionCommandResult {get;private set;}="";

    /// <summary>Call after an accepted player point request. The local request watermark
    /// prevents an older asynchronous VM command from overwriting this newer intent.</summary>
    public void NotePlayerJunctionChange(int node)=>_lastPlayerJunctionRequest[node]=NextId();

    public bool IsJunctionCommandStale(GslJunctionCommand command)
        =>command.FeedId<=0 || _lastPlayerJunctionRequest.TryGetValue(command.Node,out int latest)&&command.FeedId<latest;

    private void ParseJunctionCommands(JsonElement commands,int replyId)
    {
        if(replyId<0 || replyId<_lastJunctionReplyId)return;
        _lastJunctionReplyId=replyId;
        foreach(var item in commands.EnumerateArray().OrderBy(c=>c.GetProperty("seq").GetInt64()))
        {
            long sequence=item.GetProperty("seq").GetInt64();
            if(sequence<=_junctionCommandAcknowledged)continue;
            var command=new GslJunctionCommand(sequence,replyId,item.GetProperty("feed_id").GetInt32(),
                item.GetProperty("node").GetInt32(),item.GetProperty("method").GetString()??"",
                item.GetProperty("expected").GetInt32(),item.GetProperty("direction").GetInt32());
            if(sequence<=0 || command.Node<0 || command.Expected is <0 or >1 || command.Direction is <0 or >1 ||
                command.Method is not ("SetDirection" or "ToggleJunction"))
                throw new InvalidDataException("Invalid explicit VM junction write event");
            if(_pendingJunctionCommands.TryGetValue(sequence,out var pending))
            {
                // A retained retransmission can have a newer reply id, but its originating
                // invocation and payload must stay identical.
                if((pending with {ReplyId=replyId})!=command)
                    throw new InvalidDataException("VM junction command sequence changed its payload");
            }
            else _pendingJunctionCommands[sequence]=command;
            if(_queuedJunctionCommands.TryAdd(sequence,0))_junctionCommands.Enqueue(command);
        }
    }

    public IEnumerable<GslJunctionCommand> DrainJunctionCommands()
    {
        while(_junctionCommands.TryDequeue(out var command))
        {
            _queuedJunctionCommands.TryRemove(command.Sequence,out _);
            if(_pendingJunctionCommands.ContainsKey(command.Sequence))yield return command;
        }
    }

    public void AcknowledgeJunctionCommand(long sequence,bool accepted,string reason)
    {
        if(_pendingJunctionCommands.Keys.Any(earlier=>earlier<sequence))
            throw new InvalidOperationException("VM junction commands must complete in sequence order");
        if(!_pendingJunctionCommands.TryRemove(sequence,out _))
            throw new InvalidOperationException("VM junction command is not pending");
        _junctionCommandAcknowledged=sequence;
        if(accepted)JunctionCommandsAccepted++;else JunctionCommandsRefused++;
        LastJunctionCommandResult=reason;
    }
}

public static class VmJunctionCommandPolicy
{
    /// <summary>The native owner validates point positions and occupancy. Stale commands
    /// can acknowledge an already selected position, but cannot change newer point state.</summary>
    public static bool TryApply(TrackNetwork network,TrainSim? sim,GslJunctionCommand command,
        bool stale,out string reason)
    {
        if(network.JunctionController is not { } owner)
        {reason="VM junction request refused: no native point owner.";return false;}
        if(!owner.TryGetPointControl(command.Node,out var point,out reason))return false;
        int current=owner.Branch(point.Knot);
        if(current!=command.Direction && (stale || current!=command.Expected))
        {reason="VM junction request refused: point changed after its authoritative feed.";return false;}
        return owner.TrySet(command.Node,command.Direction,sim,out reason);
    }
}
