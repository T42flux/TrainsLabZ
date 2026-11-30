namespace TrainzLab.Platform.Android;

/// <summary>The reused production shell already presents its rendered frames.</summary>
public interface IAndroidFramePresentationOwner { bool PresentsFrames { get; } }
/// <summary>Release real engine GL/audio resources before the retained EGL context
/// is destroyed. Never run engine unload against a dead/replaced context.</summary>
public interface IAndroidFrameConsumerShutdown { void StopWhileContextCurrent(); }
