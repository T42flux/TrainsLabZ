namespace TrainzLab.Engine;

/// <summary>World-level permission holder at world+0xbc0. Original WorldState constructors
/// 0x42ae68/0x42c0e8 allocate 0x200 bytes, call 0x143118(owner, world), then store the owner
/// at world+0xbc0. The complete original permission constructor writes world at +0, zero at
/// +4 and zero byte at +0xc; this holder's fresh values agree with those stores. Active is
/// the raw +4 word, and Unrestricted is the raw +0xc byte. This does not implement later
/// multiplayer role changes. Evidence: artifacts/normal-play83-20261025/permission-owner83.
/// </summary>
public sealed partial class NativeWorldPermission
{
    public uint Active { get; set; }         // +0x4
    public byte Unrestricted { get; set; }   // +0xc
    public uint References { get; set; }     // Historical continuation carrier; separate native offset/producer unverified.
}

/// <summary>The world+0xbb8 DriverView: its presence (world+0xbb8 != 0) enables the empty
/// manager Cleanup/Deleted notification path. On a manager deletion it posts "Train"/"Deleted"
/// (major Train, minor Deleted, destination 0 broadcast) through the world posted-message
/// router and clears its target/selection fields (+0x294/+0x2c0/+0x218 = -1, +0x298 = 0 when
/// that vehicle's manager differs), which the decode records but does not fully name.
/// </summary>
public sealed partial class NativeWorldDriverView
{
    public bool Present { get; set; }
    public int ViewBinds { get; private set; }
    internal Action CaptureTransaction()
    {
        var present=Present;var target=Target;var selection=Selection;
        var manager=ViewManager;var external=ExternalOwner;var binds=ViewBinds;
        return ()=>{RestoreView(present,target,selection,manager,external);ViewBinds=binds;};
    }
    /// <summary>The decoded rebind view bind (0x3d2bdc): store the destination identity in the
    /// +0x2c0 view-manager word and clear the +0x298 external owner.</summary>
    public void BindView(uint destinationIdentity)
    {
        ViewManager=unchecked((int)destinationIdentity);
        ExternalOwner=0;
        ViewBinds++;
    }
    public int Target { get; private set; } = -1;   // +0x218-ish
    public int Selection { get; private set; } = -1; // +0x294
    public int ViewManager { get; private set; } = -1; // +0x2c0
    public uint ExternalOwner { get; private set; }  // +0x298

    /// <summary>I4 continuation restore: write the decoded view stores from a validated save.
    /// The values are the same fields the live bind/forget receivers own; the restore path
    /// validates them before calling this and does not simulate a bind/forget event.</summary>
    internal void RestoreView(bool present, int target, int selection, int viewManager,
        uint externalOwner)
    {
        Present = present;
        Target = target;
        Selection = selection;
        ViewManager = viewManager;
        ExternalOwner = externalOwner;
    }

    private readonly List<uint> forgotten=[];
    /// <summary>Owner identities this view was asked to forget, in call order.</summary>
    public IReadOnlyList<uint> Forgotten => forgotten;
    /// <summary>0x3cd75c invocation count.</summary>
    public int Forgets { get; private set; }

    /// <summary>0x3cd75c DriverView::Forget(owner): clear the view's reference slots that
    /// name the deferred owner. The decoded branches are +0x294 (selection, which also clears
    /// the +0x2c0 view-manager and sets +0x218 to -1), +0x298 (external owner), +0x214 and
    /// the +0x2b0 sub-view's +0x4e40. The port's +0x214/+0x2b0 sub-view have no producer, so
    /// the single view-manager word stands in for both; the identity key is the same +0x10
    /// word the world-list unregister uses.</summary>
    public bool Forget(uint ownerIdentity)
    {
        int owner=unchecked((int)ownerIdentity);
        bool cleared=false;
        if(Selection==owner){ViewManager=0;Selection=0;Target=-1;cleared=true;}
        if(ExternalOwner==ownerIdentity){ExternalOwner=0;cleared=true;}
        if(Target==owner){Target=-1;cleared=true;}
        if(ViewManager==owner){ViewManager=0;cleared=true;}
        Forgets++;forgotten.Add(ownerIdentity);
        return cleared;
    }

    /// <summary>Post the decoded broadcast and clear the view fields for the retired manager.</summary>
    public bool PostDeleted(NativePostedMessages router, NativePostedMessages.Sender sender,
        uint managerIdentity)
    {
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(sender);
        router.Enabled = 1;
        using var token = NativePostedMessages.Create(sender, "Train", "Deleted", 0, 0);
        if (token is null) return false;
        bool posted = NativePostedMessages.Post(sender, token);
        Target = -1; Selection = -1; ViewManager = -1; ExternalOwner = 0;
        return posted;
    }
}

/// <summary>The manager's embedded endpoint is a Train-identity receiver in the router's
/// receiver chain. The port has no script/event registry yet, so this owner models the chain
/// itself: empty by default (a real chain with no subscribers), with registration and
/// retirement semantics. Synchronous dispatch over it is therefore a real send with zero
/// invocations, matching the decoded route when no listener holds the endpoint.</summary>
public sealed class NativeMessageReceiverRegistry
{
    private readonly List<NativeManagerSynchronousSend.Receiver> receivers = [];
    private readonly NativeManagerSynchronousSend.Receiver end =
        new() { Identity = uint.MaxValue, Invoke = _ => { } };
    public IReadOnlyList<NativeManagerSynchronousSend.Receiver> Receivers => receivers;
    public NativeManagerSynchronousSend.Receiver End => end;

    public NativeManagerSynchronousSend.Receiver Add(uint identity,
        Action<NativePostedMessages.Token> invoke)
    {
        ArgumentNullException.ThrowIfNull(invoke);
        var existing = receivers.FirstOrDefault(r => r.Identity == identity);
        if (existing is not null) return existing;
        var receiver = new NativeManagerSynchronousSend.Receiver
            { Identity = identity, Invoke = invoke };
        receivers.Add(receiver);
        return receiver;
    }

    public NativeManagerSynchronousSend.Receiver? Find(uint identity)
        => receivers.FirstOrDefault(r => r.Identity == identity);

    public void Retire(NativeManagerSynchronousSend.Receiver receiver)
    {
        receiver.Flags |= 2;
        receivers.Remove(receiver);
    }

    public NativeManagerSynchronousSend.Services Services => new()
    {
        SniffEnabled = () => 0,
        Sniff = _ => { },
        RetirementMessage = () => (0, 0),
        First = () => receivers.Count == 0 ? end : receivers[0],
        End = () => end,
        Find = Find,
        Subscriptions = _ => null,
        Retire = Retire,
    };
}

/// <summary>The decoded inline empty-manager cleanup (native world tick 0x413b5c-0x413c54).
///
/// Branch table (forced-verified in the empty-manager study):
///  * non-empty managers reset +0x158 to 0 before main (done by the world Advance);
///  * age > 0x10: 0x565b8c IsTrainBusy query - result 0 destroys via vtable+4, non-zero
///    performs no store (the age saturates at 0x11);
///  * age <= 0x10: with an active controller ([world+0xbc0]+4 != 0 and [+0xc] == 0) age 0
///    performs no store and no notification, age != 0 increments;
///  * otherwise age != 0 increments;
///  * at age 0 with no DriverView (world+0xbb8 == 0) the age becomes 1 with NO message;
///  * at age 0 with a DriverView, the synchronous "Train"/"Cleanup" message is sent and the
///    DriverView posts the queued "Train"/"Deleted" broadcast, then the age becomes 1.
/// Missing producers are named before any age store.</summary>
public sealed class NativeEmptyManagerStep
{
    public required Func<NativeWorldPermission?> WorldController { get; init; }
    public required Func<bool> DriverViewPresent { get; init; }
    public required Func<bool> OwnersBound { get; init; }
    public required Action SendCleanup { get; init; }
    public required Action SendDeleted { get; init; }
    public required Func<bool> IsTrainBusy { get; init; }
    public required Action Destroy { get; init; }

    /// <summary>Run one empty frame for the manager's state. Returns the action taken.</summary>
    public string Run(NativeManagerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        uint age = state.EmptyAge;
        if (age > 0x10)
        {
            if (!IsTrainBusy()) Destroy();
            return "query";
        }
        var controller = WorldController()
            ?? throw new NotSupportedException(
                "No producer bound for the world controller (world+0xbc0) read by the inline "+
                "empty-manager path; the native load dereferences it without a null guard.");
        bool userOwned = controller.Active != 0 && controller.Unrestricted == 0;
        if (userOwned)
        {
            if (age != 0) state.EmptyAge = age + 1;
            return "controller";
        }
        if (age != 0)
        {
            state.EmptyAge = age + 1;
            return "aging";
        }
        if (!DriverViewPresent())
        {
            state.EmptyAge = 1;
            return "no-view";
        }
        if (!OwnersBound())
            throw new NotSupportedException(
                "No producer bound for the empty-manager Train/Cleanup synchronous send or the "+
                "DriverView Train/Deleted queued post; refusing to store the age first.");
        SendCleanup();
        SendDeleted();
        state.EmptyAge = 1;
        return "notify";
    }

    /// <summary>The captured empty age (manager+0x158) once it reaches the destroy branch.</summary>
    public const uint QueryAge = 0x11;
}
