using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed class NativeActorPublicationState
{
    public Vector3 LocalPosition { get; set; }
    public Quaternion Orientation { get; set; }
    public required NativeActorFrameState Frame { get; init; }
}

/// <summary>Ordered position/frame/quaternion publication inside 0x540e30.
/// Attachment refresh is called after publication. Caller owns local sector
/// conversion, resource references and dirty scheduling.</summary>
public static class NativeActorPublication
{
    public static void Publish(NativeActorPublicationState actor, Vector3 position,
        Quaternion orientation, Action<NativeActorPublicationState> refreshAttachments)
        => Publish(actor,position,orientation,NativeActorHierarchyDirty.Propagate,refreshAttachments);

    // Value-state callback path for the synchronous renderer adapter. Keep the
    // exact translation/rotation/publication order; no native frame is skipped.
    public static TResult Publish<TState,TResult>(NativeActorPublicationState actor,
        Vector3 position, Quaternion orientation, TState state,
        Func<NativeActorPublicationState,TState,TResult> refreshAttachments)
    {
        NativeActorFrameTranslation.Publish(actor.Frame,actor.LocalPosition,position,NativeActorHierarchyDirty.Propagate);
        actor.LocalPosition=position;
        NativeActorFrameRotation.Publish(actor.Frame,actor.LocalPosition,actor.Orientation,orientation,NativeActorHierarchyDirty.Propagate);
        actor.Orientation=orientation;
        return refreshAttachments(actor,state);
    }

    public static void Publish(NativeActorPublicationState actor, Vector3 position,
        Quaternion orientation, Action<NativeActorFrameState,uint> notifyDirty,
        Action<NativeActorPublicationState> refreshAttachments)
    {
        NativeActorFrameTranslation.Publish(actor.Frame,actor.LocalPosition,position,notifyDirty);
        actor.LocalPosition=position;
        NativeActorFrameRotation.Publish(actor.Frame,actor.LocalPosition,actor.Orientation,orientation,notifyDirty);
        actor.Orientation=orientation;
        refreshAttachments(actor);
    }
}
