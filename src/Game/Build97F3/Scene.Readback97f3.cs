namespace TrainzLab.Engine;

/// <summary>build97-fix3: counter for parked cars whose unchanged actor was not republished (Scene.PublishNativeActor).</summary>
public sealed partial class Scene
{
    public long NativeActorRepublishSkips97f3 { get; private set; }
    private void CountRepublishSkip97f3() => NativeActorRepublishSkips97f3++;
}
