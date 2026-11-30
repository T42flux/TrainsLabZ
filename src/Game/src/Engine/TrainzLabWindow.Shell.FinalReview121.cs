using OpenTK.Audio.OpenAL;
using OpenTK.Mathematics;
using TrainzLab.Platform;
#if !TRAINZLAB_ANDROID
using TrainzLab.Platform.Desktop;
#endif

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // One actual visible process. Each constituent retains its original owners,
    // assertions and profile; no second world is kept alive between groups.
    private void BuildFinalReview121Scenario()
    {
        void Release(string label) => _shellSteps.Enqueue(new()
        {
            Name = "release " + label + " before next serial review",
            Run = () =>
            {
                _runaroundRestoreAdopted93 = null;
                _browserSaveOverride = null;
                _uiFixturePointer = null;
                _uiFixtureDown = null;
                ReturnToMenu();
            }
        });
        BuildPlatform121Scenario();
        BuildNativeSparks118Scenario();
        Release("source sparks");
        BuildUiReference74Scenario();
        Release("UI references");
        BuildQuickDrivePopups111Scenario();
        Release("QuickDrive popups");
        BuildBlackForestAcceptance111(CaptureUiReference74);
        Release("Black Forest");
        BuildSteamChuff113Scenario();
        Release("steam");
        BuildCabFixed118Scenario(false);
        Release("cab controls");
        BuildCouplerGlobal120Scenario(false);
    }

    private void BuildPlatform121Scenario()
    {
#if TRAINZLAB_ANDROID
        throw new NotSupportedException("final-review121/platform121 is a desktop-only diagnostic: its OpenGL desktop-context and OpenAlPcmOutput ownership checks cannot pass as Android acceptance. Use separately verified Android host/GLES/audio acceptance; no diagnostic success is substituted.");
#else
        void Step(string label, Action run) => _shellSteps.Enqueue(new()
        { Name = label, Run = run });
        void Wait(int count)
        {
            int frame = 0;
            _shellSteps.Enqueue(new() { Name = "wait for actual platform pointer consumer",
                Run = () => frame = _shellFrame, Done = () => _shellFrame - frame >= count });
        }
        void Check(string label, bool pass, string? detail = null) =>
            RecordShellCheck("platform121 " + label, pass, detail);
        Step("check actual desktop platform graphics and storage", () =>
        {
            Check("surface wraps current desktop context", PlatformSurface.IsCurrent &&
                PlatformSurface.DrawableSize == new PixelSize(ClientSize.X, ClientSize.Y) &&
                PlatformSurface.Capabilities.Api == GraphicsApi.OpenGl);
            Check("host lifetime is resumed", PlatformLifetime.State == PlatformLifecycleState.Resumed);
            Check("contracts use shared platform assembly", typeof(IPlatformClock).Assembly.GetName().Name == "TrainzLab.Platform");
            var storage = PlatformUserData;
            byte[] first = [1, 3, 5, 7], second = [2, 4, 6, 8, 10];
            const string name = "platform121/atomic.bin";
            storage.WriteAtomic(name, first);
            storage.WriteAtomic(name, second);
            using var stream = storage.OpenRead(name);
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            Check("real rooted atomic replacement reads latest bytes", storage.Exists(name) && copy.ToArray().SequenceEqual(second));
            bool refused = false;
            try { storage.WriteAtomic("../platform121-escape.bin", first); }
            catch (ArgumentException) { refused = true; }
            Check("root escape is rejected", refused);
        });
        Step("queue host touch tap through the actual platform router", () =>
        {
            _uiFixturePointer = null;
            _uiFixtureDown = null;
            _pointerRouter.FixtureMode = false;
            LayoutShellControls();
            var button = _shellControls.Single(c => c.Id == "browser-menu");
            float scale = _ui!.Scale;
            var pixel = new Vector2(button.X + button.W / 2, button.Y + button.H / 2) * scale;
            Check("menu is initially closed", !_browserPopup);
            PlatformPointerInput.Enqueue(new(PlatformPointerPhase.Down, pixel.X, pixel.Y, 121,
                PlatformPointerKind.Touch, PlatformPointerButton.Primary, 1, PlatformClock.Seconds));
            PlatformPointerInput.Enqueue(new(PlatformPointerPhase.Up, pixel.X, pixel.Y, 121,
                PlatformPointerKind.Touch, PlatformPointerButton.Primary, 0, PlatformClock.Seconds));
        });
        Wait(4);
        Step("check queued touch actually opened normal menu", () =>
        {
            Check("batched Down and Up reach real menu callback", _browserPopup);
            LayoutShellControls();
            ShellSyntheticClick("browser-menu");
            Check("normal menu callback closes it", !_browserPopup);
            PlatformPointerInput.Clear();
        });
        Step("check actual desktop PCM device and context ownership", () =>
        {
            var before = ALC.GetCurrentContext();
            using (var pcm = new OpenAlPcmOutput(new PcmFormat(22050, 1), 256, 2))
            {
                Check("constructing PCM restores caller context", ALC.GetCurrentContext() == before);
                int accepted = pcm.WriteFrames(new short[256]);
                Check("real PCM accepts complete frames", accepted == 256 && pcm.PendingFrames == 256);
                pcm.Start();
                pcm.Pause();
                pcm.Stop();
                Check("stop discards real device queue", pcm.PendingFrames == 0);
                Check("PCM operations preserve caller context", ALC.GetCurrentContext() == before);
            }
            Check("disposing PCM preserves caller context", ALC.GetCurrentContext() == before);
        });
#endif
    }
}
