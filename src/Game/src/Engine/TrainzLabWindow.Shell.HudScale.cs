namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Separate from the historical 60 driver-ui checks: these bounds are measured
    // against the 3020x1440 original viewport, resized to 1600x763. At 900 lines
    // the existing fixed-pixel controls stay the same physical size; telemetry
    // deliberately uses viewport fractions. No original 1600x900 frame exists.
    private void QueueHudScaleAcceptance(
        Action<string, Action?, Func<bool>?, int> step,
        Action<string> capture,
        Action<string, Func<bool>, Func<string>?> check)
    {
        step("load measured HUD scale", () => BeginShellLoad(
            _shellMenu!.Sessions("outback-australia").First()), null, 900);
        step("wait measured HUD scale", null,
            () => _shellState == ShellStateKind.Driver, 4800);
        capture("hud-scale");
        float w = ClientSize.X, h = ClientSize.Y;
        check("HUD scale DCC width/height within 5px of measured 233x165",
            () => { var b = DriverDccBounds(w,h);
                return Math.Abs(183*b.S-233) <= 5 && Math.Abs(130*b.S-165) <= 5; },
            () => { var b = DriverDccBounds(w,h); return $"{183*b.S:F2}x{130*b.S:F2}"; });
        check("HUD scale driver portrait within 3px of measured 76x121",
            () => { var b = DriverAiPortraitBlock(w,h);
                return Math.Abs(b.W-76)<=3 && Math.Abs(b.H-121)<=3; },
            () => { var b = DriverAiPortraitBlock(w,h); return $"{b.W:F2}x{b.H:F2}"; });
        check("HUD scale AI strip height within 3px of measured 96",
            () => Math.Abs(DriverAiBounds(w,h).H-96)<=3,
            () => $"height={DriverAiBounds(w,h).H:F2}");
        check("HUD scale top bar within 2px of measured 45",
            () => Math.Abs(36.25f*DriverDp-45)<=2,
            () => $"height={36.25f*DriverDp:F2}");
        check("HUD scale telemetry uses measured reference fractions at both aspects",
            () => { var b=DriverSpeedPanelBounds(w,h);
                return Math.Abs(b.X/w-2580f/3020f)<.001f &&
                    Math.Abs(b.W/w-440f/3020f)<.001f &&
                    Math.Abs(b.Y/h-90f/1440f)<.001f &&
                    Math.Abs(b.H/h-133f/1440f)<.001f; },
            () => $"viewport={w}x{h} box={DriverSpeedPanelBounds(w,h)}");
        check("HUD scale rendered Main menu ink is measured 88x12",
            () => { var frame=R10Capture("hud-scale"); if(frame is null)return false;
                var ink=R10Ink(frame,25,12,150,34,c=>c.R>180&&c.G>180&&c.B>180);
                return ink is not null && Math.Abs(ink.X1-ink.X0+1-88)<=3 &&
                    Math.Abs(ink.Y1-ink.Y0+1-12)<=1 && Math.Abs(ink.X0-45)<=3; },
            () => { var frame=R10Capture("hud-scale");
                return frame is null?"capture unavailable":
                    $"ink={R10Ink(frame,25,12,150,34,c=>c.R>180&&c.G>180&&c.B>180)}"; });
        step("set live-style 150 percent monitor DPI", () => SetShellDpi(1.5f), null, 900);
        capture("hud-scale-dpi150");
        check("HUD scale native driver skin does not grow with monitor DPI",
            () => { var dial=_shellControls.FirstOrDefault(c=>c.Id=="hud-dcc");
                var portrait=_shellControls.FirstOrDefault(c=>c.Id=="hud-train");
                return _ui is not null && Math.Abs(_ui.Scale-_shellSettings.HudScale)<.001f &&
                    Math.Abs(_shellDpi-1.5f)<.001f && dial is not null && portrait is not null &&
                    Math.Abs(dial.W*_ui.Scale-114.4f)<5 &&
                    Math.Abs(portrait.W*_ui.Scale-76)<3; },
            () => $"monitorDpi={_shellDpi:F2} uiScale={_ui?.Scale:F2} preference={_shellSettings.HudScale:F2} " +
                $"dial={_shellControls.FirstOrDefault(c=>c.Id=="hud-dcc")?.W*_ui?.Scale:F2} " +
                $"portrait={_shellControls.FirstOrDefault(c=>c.Id=="hud-train")?.W*_ui?.Scale:F2}");
        check("HUD scale 150 percent DPI retains measured rendered menu cap and width",
            () => { var frame=R10Capture("hud-scale-dpi150"); if(frame is null)return false;
                var ink=R10Ink(frame,25,12,150,34,c=>c.R>180&&c.G>180&&c.B>180);
                return ink is not null && Math.Abs(ink.X1-ink.X0+1-88)<=3 &&
                    Math.Abs(ink.Y1-ink.Y0+1-12)<=1 && Math.Abs(ink.X0-45)<=3; },
            () => { var frame=R10Capture("hud-scale-dpi150"); return frame is null?"capture unavailable":
                $"ink={R10Ink(frame,25,12,150,34,c=>c.R>180&&c.G>180&&c.B>180)}"; });
        step("restore acceptance monitor DPI", () => SetShellDpi(1f), null, 900);
    }
}
