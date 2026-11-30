namespace TrainzLab.Engine;

/// <summary>The script messages the signal-reference consumer posts, decoded from
/// native 0x56d468.
///
/// The consumer's tail (corpus 0x0057d468, the four send sites at 0x57dca0-0x57daf0)
/// posts one message per notification, and the pair/source/destination are
/// decoded rather than chosen:
///
/// | notification | source | destination | major | minor |
/// |---|---|---|---|---|
/// | ObjectPrimaryPassed | signal | manager | Train | Entered red signal |
/// | ManagerPrimaryPassed | manager | broadcast0 | Train | Entered red signal notify |
/// | ManagerSecondaryPassed | manager | broadcast0 | Train | Passed Signal |
/// | ObjectSecondaryPassed | signal | manager | Train | Entered signal |
///
/// The minors are read out of the function's own literal pool: the four pools
/// (0x56dfdc/0x56dfe0 for the object primary pair, 0x56dfec/0x56dff0 for the manager
/// primary pair, 0x56d858/0x56d85c for the manager secondary pair and the
/// 0x56d864/0x56d880 pair for the object secondary) each resolve to the strings
/// above. The source endpoint is the difference the original makes explicit: it passes
/// `object + 0x218` (the object's embedded message endpoint) for the two object
/// notifications and `manager + 0x40` (the manager's) for the two manager
/// notifications. Complete original ctor8f0150 frames prove that argument is
/// the sender; its separate destination argument is manager+50 or zero.
///
/// Delivery goes through the recovered <see cref="NativePostedMessages"/> owner: the
/// message is created with zero delay and posted through the sender's current router,
/// so a disabled router drops it exactly as the native Post does.</summary>
public sealed class NativeSignalNotificationProducer
{
    /// <summary>The major every one of the four messages uses.</summary>
    public const string Major = "Train";
    /// <summary>Object primary: the train entered a red signal.</summary>
    public const string ObjectPrimaryMinor = "Entered red signal";
    /// <summary>Manager primary: the manager is told the same event.</summary>
    public const string ManagerPrimaryMinor = "Entered red signal notify";
    /// <summary>Manager secondary: the train passed the signal.</summary>
    public const string ManagerSecondaryMinor = "Passed Signal";
    /// <summary>Object secondary: the object is told the train passed.</summary>
    public const string ObjectSecondaryMinor = "Entered signal";

    private readonly NativePostedMessages.Sender sender;
    private readonly Func<string, uint> identityOf;
    private readonly Func<uint> managerIdentity;

    /// <summary>0x56d468 posts to `object + 0x218` for the object notifications and
    /// to `manager + 0x40` for the manager notifications; the port addresses both as
    /// object identities, so the two lookups are supplied separately rather than
    /// inferred from the route id.</summary>
    public NativeSignalNotificationProducer(NativePostedMessages.Sender sender,
        Func<string, uint> identityOf, Func<uint> managerIdentity)
    {
        this.sender = sender ?? throw new ArgumentNullException(nameof(sender));
        this.identityOf = identityOf ?? throw new ArgumentNullException(nameof(identityOf));
        this.managerIdentity = managerIdentity ?? throw new ArgumentNullException(nameof(managerIdentity));
    }

    /// <summary>True when the manager endpoint is the original source.</summary>
    public static bool IsManagerNotification(NativeManagerSignals.Notification notification)
        => notification is NativeManagerSignals.Notification.ManagerPrimaryPassed
            or NativeManagerSignals.Notification.ManagerSecondaryPassed;

    /// <summary>The decoded major/minor pair for one notification.</summary>
    public static (string Major, string Minor) MessageFor(
        NativeManagerSignals.Notification notification) => notification switch
    {
        NativeManagerSignals.Notification.ObjectPrimaryPassed =>
            (Major, ObjectPrimaryMinor),
        NativeManagerSignals.Notification.ManagerPrimaryPassed =>
            (Major, ManagerPrimaryMinor),
        NativeManagerSignals.Notification.ManagerSecondaryPassed =>
            (Major, ManagerSecondaryMinor),
        NativeManagerSignals.Notification.ObjectSecondaryPassed =>
            (Major, ObjectSecondaryMinor),
        _ => throw new ArgumentOutOfRangeException(nameof(notification)),
    };

    /// <summary>Post the message for one notification. False when the router refuses
    /// it (disabled), matching the recovered Post.</summary>
    public bool Notify(string routeId, NativeManagerSignals.Notification notification)
        =>Notify(managerIdentity(),routeId,notification);

    /// <summary>The same decoded pair, with the manager endpoint destination supplied by the
    /// manager whose scan produced the notification (manager+0x40 is that manager's own
    /// endpoint, not a session-wide placeholder).</summary>
    public bool Notify(uint managerEndpoint, string routeId,
        NativeManagerSignals.Notification notification)
    {
        var (major, minor) = MessageFor(notification);
        bool fromManager=IsManagerNotification(notification);
        var endpoint=new NativePostedMessages.Sender
            {Identity=fromManager?managerEndpoint:identityOf(routeId),Router=sender.Router};
        uint destination=fromManager?0:managerEndpoint;
        using var token = NativePostedMessages.Create(endpoint, major, minor, destination, 0);
        return NativePostedMessages.Post(endpoint, token);
    }

    /// <summary>The delegate shape <c>ObjectServices.SignalNotification</c> requires.
    /// The notification outcome is available through <see cref="Notify"/>; this shape
    /// is the fire-and-forget one the service record stores.</summary>
    public Action<string, NativeManagerSignals.Notification> Handler
        => (routeId, notification) => Notify(routeId, notification);

    /// <summary>The per-manager handler shape: the manager endpoint is the scanning
    /// manager's own identity, so the pair's manager destination is real in normal play.</summary>
    public Func<uint, Action<string, NativeManagerSignals.Notification>> HandlerFor
        => manager => (routeId, notification) => Notify(manager, routeId, notification);
}
