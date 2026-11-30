using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Phase of one pointer sample in the single input path.
/// Down/Move/Up are the normal stream; Cancel is the platform/source abort
/// (focus loss, system gesture takeover, second-pointer pre-emption).</summary>
internal enum PointerPhase
{
    Down,
    Move,
    Up,
    Cancel,
}

/// <summary>Where a pointer sample came from. Touch/Pen samples follow the
/// original mobile tap-and-hold rule; Mouse left button behaves like touch on
/// the desktop (Windows touch surfaces also arrive as the primary pointer) and
/// the right button is the immediate mouse drag button.</summary>
internal enum PointerSource
{
    Mouse,
    Touch,
    Pen,
}

/// <summary>Which physical button a mouse sample concerns. Primary is the tap /
/// left button; Secondary is the right button.</summary>
internal enum PointerButton
{
    Primary,
    Secondary,
}

/// <summary>One immutable pointer sample. <see cref="Pixel"/> is in window pixels
/// (the same domain as <c>MouseState.Position</c> and <c>ClientSize</c>); the UI
/// layer converts it with the current UI scale and the camera picker converts it
/// to NDC, so a future Android/touch host only has to supply pixels.</summary>
internal readonly record struct PointerEvent(
    PointerPhase Phase,
    Vector2 Pixel,
    int PointerId,
    PointerSource Source,
    PointerButton Button,
    float Pressure,
    double TimeSeconds);

/// <summary>One queued desktop-mouse sample (OpenTK/GLFW state lives in the window;
/// the adapter only sees this platform-neutral snapshot).</summary>
internal readonly record struct PointerSnapshot(
    Vector2 Pixel,
    bool PrimaryDown,
    bool PrimaryPressed,
    bool PrimaryReleased,
    bool SecondaryDown,
    bool SecondaryPressed,
    bool SecondaryReleased,
    bool Focused);
