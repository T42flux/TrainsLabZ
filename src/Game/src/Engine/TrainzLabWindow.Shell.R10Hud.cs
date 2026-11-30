using System.Text.RegularExpressions;
using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Engine;

/// <summary>R10-HUD-1 / PAUSE-HUD-2 shell acceptance: the measured driver telemetry block,
/// HUD visibility driven by an active train/session (never the camera mode), the exact pause
/// presentation and the LIMIT/SPEED colour rules, with 1600x900 capture evidence.
///
/// These steps are queued from the ordinary <c>driver-ui</c> scenario after its Outback
/// session is live. They use the same real consumers normal play uses: the Camera views
/// action (<see cref="SelectDriverCamera"/>), <see cref="PauseShell"/>/<see cref="ResumeShell"/>
/// and the driver HUD layout/draw pass. Nothing here sets a test-only HUD flag; the one
/// fixture is the overspeed state, seeded through the authoritative physics speed the HUD
/// reads, exactly as a loaded save would restore it.</summary>
public sealed partial class TrainzLabWindow
{
    private static readonly Regex R10HudLimitFormat = new(
        @"^\d+ (kph|mph)$", RegexOptions.CultureInvariant);
    private static readonly Regex R10HudNextLimitFormat = new(
        @"^\d+(kph|mph)$", RegexOptions.CultureInvariant);
    private static readonly Regex R10HudDistanceFormat = new(
        @"^\d+(\.\d+)?(km|mi\.)$", RegexOptions.CultureInvariant);
    private static readonly Regex R10HudGradientFormat = new(
        @"^-?\d+\.\d{2}%$", RegexOptions.CultureInvariant);

    private static readonly string[] R10HudTopBarIds =
    {
        "hud-menu", "driver-pause", "hud-camera", "hud-quickdrive", "hud-tools",
        "hud-help",
    };

    private static readonly string[] R10HudDriverOnlyIds =
    {
        "hud-dcc", "hud-stop", "hud-decouple", "hud-pantographs", "hud-reverse",
        "hud-bell", "hud-ditchlights", "hud-lights", "hud-horn", "hud-train",
        "hud-orders", "hud-orders-right", "hud-queue",
    };

    private static bool R10HudHasAnyDriverControl(IReadOnlyList<UiControl> controls) =>
        controls.Any(control => R10HudDriverOnlyIds.Contains(control.Id));

    private static bool R10HudNear(float a, float b, float tolerance = .05f) =>
        MathF.Abs(a - b) <= tolerance;

    private static bool R10HudSame(Vector4 a, Vector4 b) =>
        R10HudNear(a.X, b.X, .002f) && R10HudNear(a.Y, b.Y, .002f) &&
        R10HudNear(a.Z, b.Z, .002f) && R10HudNear(a.W, b.W, .002f);

    // ---------------------------------------------------------------------------
    // HUD-FIX-2: the shell acceptance no longer trusts a colour/size constant. Every
    // visual claim below is measured on the PNG the scenario itself just wrote
    // (--shell-capture-dir), with the same definitions the CMP-HUD PIL comparison used
    // (plate band median with luminance < 140, tight ink bbox and ink density, bevel
    // cross-section). The capture is the rendered frame, so these checks fail on the
    // build that drew flat plates, a 2 px ridge, merged letters, a dark paused disc or
    // orange yellow - the build-63 state - and pass only for the measured values.
    // ---------------------------------------------------------------------------

    private sealed record R10CaptureFrame(int Width, int Height, byte[] Rgb)
    {
        public (int R, int G, int B) At(int x, int y)
        {
            x = Math.Clamp(x, 0, Width - 1);
            y = Math.Clamp(y, 0, Height - 1);
            int i = (y * Width + x) * 3;
            return (Rgb[i], Rgb[i + 1], Rgb[i + 2]);
        }
    }

    private readonly Dictionary<string, R10CaptureFrame?> _r10CaptureFrames = new();

    /// <summary>Load a capture the scenario wrote in an earlier step; null names why it is
    /// missing so the check reports a measured-input gap instead of assuming a pass.</summary>
    private R10CaptureFrame? R10Capture(string capture)
    {
        if (_r10CaptureFrames.TryGetValue(capture, out R10CaptureFrame? cached))
            return cached;
        R10CaptureFrame? frame = null;
        string? dir = _options.ShellCaptureDir;
        if (dir is not null)
        {
            string path = Path.Combine(dir, capture + ".png");
            try
            {
                if (File.Exists(path))
                {
                    using FileStream stream = File.OpenRead(path);
                    ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlue);
                    frame = new R10CaptureFrame(image.Width, image.Height, image.Data);
                }
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(
                    $"shell-capture: {capture} unreadable ({error.Message})");
            }
        }
        _r10CaptureFrames[capture] = frame;
        return frame;
    }

    private static int R10Lum((int R, int G, int B) c) =>
        (299 * c.R + 587 * c.G + 114 * c.B) / 1000;
    private static (int R, int G, int B) R10Bytes(Vector4 c) => (
        (int)MathF.Round(c.X * 255f), (int)MathF.Round(c.Y * 255f),
        (int)MathF.Round(c.Z * 255f));
    private static int R10Delta((int R, int G, int B) a, (int R, int G, int B) b) =>
        Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
    private static string R10Show((int R, int G, int B) c) => $"{c.R},{c.G},{c.B}";
    private static int R10Median(List<int> values)
    {
        if (values.Count == 0) return 0;
        values.Sort();
        return values[values.Count / 2];
    }

    /// <summary>The reference plate band: the median of the blue-grey plate pixels
    /// (luminance &lt; 140 excludes every ink and the bevel highlight) inside a band of the
    /// panel height, inset past the bevel - the same definition CMP-HUD used for the
    /// reference's 51,86,102 / 41,73,88 / 36,65,80 fill measurements.</summary>
    private static (int R, int G, int B, int N)? R10PlateBand(R10CaptureFrame frame,
        (float X, float Y, float W, float H) box, float t0, float t1, float inset)
    {
        int x0 = (int)MathF.Ceiling(box.X + inset);
        int x1 = (int)MathF.Floor(box.X + box.W - inset);
        int y0 = (int)MathF.Ceiling(box.Y + box.H * t0);
        int y1 = (int)MathF.Floor(box.Y + box.H * t1);
        var rs = new List<int>();
        var gs = new List<int>();
        var bs = new List<int>();
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                (int R, int G, int B) c = frame.At(x, y);
                if (R10Lum(c) >= 140) continue;
                if (c.B < c.R + 15) continue;
                rs.Add(c.R);
                gs.Add(c.G);
                bs.Add(c.B);
            }
        if (rs.Count < 200) return null;
        return (R10Median(rs), R10Median(gs), R10Median(bs), rs.Count);
    }

    /// <summary>One edge cross-section of a plate: where the fill starts (how wide the bevel
    /// is), how many distinct bands the bevel holds, its brightest and darkest band, and the
    /// raw colour sequence. build-63 draws one 2 px #C4CFD6 line: one band, no dark groove,
    /// fill at offset ~1.</summary>
    private sealed record R10EdgeProfile(
        int FillOffset, int Bands, int BrightestLum, int DarkestLum, string Sequence);

    private static R10EdgeProfile? R10Edge(R10CaptureFrame frame,
        (float X, float Y, float W, float H) box, bool horizontal, int length,
        Vector4 expectedFill)
    {
        // Horizontal: a row through the vertical middle (left edge). Vertical: a column
        // through the horizontal middle (top edge).
        int startX, startY;
        if (horizontal)
        {
            startY = (int)MathF.Round(box.Y + box.H * .5f);
            startX = (int)MathF.Floor(box.X);
        }
        else
        {
            startX = (int)MathF.Round(box.X + box.W * .5f);
            startY = (int)MathF.Floor(box.Y);
        }
        (int R, int G, int B) fill = R10Bytes(expectedFill);
        var sequence = new List<(int R, int G, int B)>();
        int fillOffset = -1;
        for (int i = 0; i < length; i++)
        {
            (int R, int G, int B) c = horizontal
                ? frame.At(startX + i, startY)
                : frame.At(startX, startY + i);
            sequence.Add(c);
            if (fillOffset < 0 && R10Delta(c, fill) <= 12)
                fillOffset = i;
        }
        if (fillOffset <= 0) return null;
        var bands = new HashSet<(int, int, int)>();
        int brightest = 0, darkest = 255;
        for (int i = 0; i < fillOffset && i < sequence.Count; i++)
        {
            (int R, int G, int B) c = sequence[i];
            bands.Add((c.R / 16, c.G / 16, c.B / 16));
            int lum = R10Lum(c);
            brightest = Math.Max(brightest, lum);
            darkest = Math.Min(darkest, lum);
        }
        return new R10EdgeProfile(fillOffset, bands.Count, brightest, darkest,
            string.Join(" ", sequence.Take(10).Select(R10Show)));
    }

    /// <summary>Tight ink bbox, ink density and inter-letter gap count of one text run: the
    /// same shape measurements CMP-HUD used ('SPEED:' density 0.640 vs 0.606, 0 px gaps).</summary>
    private sealed record R10InkStats(
        int X0, int Y0, int X1, int Y1, int Ink, double Density, int Gaps);

    private static R10InkStats? R10Ink(R10CaptureFrame frame, int x0, int y0, int x1, int y1,
        Func<(int R, int G, int B), bool> isInk)
    {
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1, ink = 0;
        var cols = new bool[Math.Max(1, x1 - x0 + 1)];
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (!isInk(frame.At(x, y))) continue;
                ink++;
                cols[x - x0] = true;
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
        if (ink < 40 || maxX < minX || maxY < minY) return null;
        int width = maxX - minX + 1, height = maxY - minY + 1;
        int gaps = 0;
        bool inGap = false;
        for (int x = minX; x <= maxX; x++)
        {
            bool filled = cols[x - x0];
            if (!filled && x > minX)
                inGap = true;
            else if (filled && inGap)
            {
                gaps++;
                inGap = false;
            }
        }
        return new R10InkStats(minX, minY, maxX, maxY, ink, (double)ink / (width * height), gaps);
    }

    /// <summary>Median colour of the pixels matching a predicate inside a rectangle, plus
    /// the match count; used for the yellow value, the warm pause word and the disc inks.</summary>
    private static ((int R, int G, int B) Colour, int N)? R10Colour(R10CaptureFrame frame,
        int x0, int y0, int x1, int y1, Func<(int R, int G, int B), bool> match)
    {
        var rs = new List<int>();
        var gs = new List<int>();
        var bs = new List<int>();
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                (int R, int G, int B) c = frame.At(x, y);
                if (!match(c)) continue;
                rs.Add(c.R);
                gs.Add(c.G);
                bs.Add(c.B);
            }
        if (rs.Count == 0) return null;
        return ((R10Median(rs), R10Median(gs), R10Median(bs)), rs.Count);
    }

    /// <summary>Count the pixels of a rectangle whose luminance reaches a threshold; used for
    /// the "the top bar / camera buttons are actually drawn" half of the no-train frame.</summary>
    private static int R10BrightPixels(R10CaptureFrame frame, (float X, float Y, float W, float H)
        rect, int luminance)
    {
        int count = 0;
        int x0 = Math.Max(0, (int)MathF.Floor(rect.X)), x1 = (int)MathF.Ceiling(rect.X + rect.W);
        int y0 = Math.Max(0, (int)MathF.Floor(rect.Y)), y1 = (int)MathF.Ceiling(rect.Y + rect.H);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (R10Lum(frame.At(x, y)) >= luminance) count++;
        return count;
    }

    /// <summary>Count the blue-grey plate pixels of a rectangle: the HUD presence metric
    /// CMP-HUD used for the free-roam rule (reference 11:04 = 4 px below the top bar,
    /// 17:27 = 184,870 px; build-63 with a train = 57,923 px).</summary>
    private static int R10PlatePixels(R10CaptureFrame frame, int x0, int y0, int x1, int y1)
    {
        int count = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                (int R, int G, int B) c = frame.At(x, y);
                if (R10Lum(c) >= 140) continue;
                if (c.B < c.R + 15) continue;
                count++;
            }
        return count;
    }

    private void QueueR10HudAcceptance(
        Action<string, Action?, Func<bool>?, int> step,
        Action<string> capture,
        Action<string, Func<bool>, Func<string>?> check)
    {
        int waitStart = -1;
        void Step(string label, Action? run = null, Func<bool>? done = null, int max = 900)
            => step(label, run, done, max);
        void WaitFrames(int frames, string what)
            => Step($"wait {frames}f {what}", () => waitStart = _shellFrame,
                () => waitStart >= 0 && _shellFrame - waitStart >= frames);

        WaitFrames(3, "driver HUD settled");
        // AVD-7b: the authored route producers (LIMIT/next-limit speedboards and
        // the VM signal aspects ahead) can still be loading during the first
        // frames after the route appears; the telemetry checks below then raced
        // the route load and failed intermittently. Wait for the producers to
        // publish before evaluating them (bounded so a genuine gap fails fast).
        Step("PAUSE-HUD-2 wait for authored route producers", null, () =>
        {
            DriverTelemetrySnapshot telemetry = ReadDriverTelemetry();
            return telemetry.LimitKmh is > 0f &&
                telemetry.NextLimitKmh is > 0f &&
                telemetry.NextSignalState is not null;
        }, 900);
        check("PAUSE-HUD-2 capture size is 1600x900",
            () => ClientSize.X == 1600 && ClientSize.Y == 900,
            () => $"{ClientSize.X}x{ClientSize.Y}");

        check("PAUSE-HUD-2 driver mode draws the full original driver HUD",
            () => DriverHudVisible &&
                _shellControls.Any(control => control.Id == "hud-dcc") &&
                _shellControls.Any(control => control.Id == "hud-train") &&
                _shellControls.Any(control => control.Id == "hud-orders"),
            () => "visible=" + DriverHudVisible + " controls=" +
                string.Join(",", _shellControls.Select(control => control.Id)));

        check("PAUSE-HUD-2 HUD visibility follows the active train, not the camera mode",
            () => DriverHudVisibleFor(ShellStateKind.Driver, hasActiveTrain: true) &&
                DriverHudVisibleFor(ShellStateKind.Paused, hasActiveTrain: true) &&
                !DriverHudVisibleFor(ShellStateKind.Driver, hasActiveTrain: false) &&
                !DriverHudVisibleFor(ShellStateKind.Paused, hasActiveTrain: false) &&
                !DriverHudVisibleFor(ShellStateKind.MainMenu, hasActiveTrain: true),
            () => "driver/train=" + DriverHudVisibleFor(ShellStateKind.Driver, true) +
                " paused/train=" + DriverHudVisibleFor(ShellStateKind.Paused, true) +
                " driver/none=" + DriverHudVisibleFor(ShellStateKind.Driver, false) +
                " paused/none=" + DriverHudVisibleFor(ShellStateKind.Paused, false));

        check("PAUSE-HUD-2 LIMIT is a real authored restriction, not the placeholder",
            () =>
            {
                DriverTelemetrySnapshot telemetry = ReadDriverTelemetry();
                return telemetry.LimitKmh is > 0f &&
                    telemetry.Limit != "--" &&
                    R10HudLimitFormat.IsMatch(telemetry.Limit);
            },
            () =>
            {
                DriverTelemetrySnapshot telemetry = ReadDriverTelemetry();
                return $"limit='{telemetry.Limit}' kmh={telemetry.LimitKmh} " +
                    $"boards={telemetry.SpeedboardCount} gaps={telemetry.ProducerGap}";
            });

        check("PAUSE-HUD-2 next-limit row uses an authored value in the original format",
            () =>
            {
                DriverTelemetrySnapshot telemetry = ReadDriverTelemetry();
                return telemetry.NextLimitKmh is > 0f &&
                    telemetry.NextLimit != "--" &&
                    R10HudNextLimitFormat.IsMatch(telemetry.NextLimit) &&
                    R10HudDistanceFormat.IsMatch(telemetry.NextLimitDistance);
            },
            () =>
            {
                DriverTelemetrySnapshot telemetry = ReadDriverTelemetry();
                return $"next='{telemetry.NextLimit}' distance='{telemetry.NextLimitDistance}' " +
                    $"kmh={telemetry.NextLimitKmh} m={telemetry.NextLimitMetres ?? 0f:F1} " +
                    $"gaps={telemetry.ProducerGap}";
            });

        check("PAUSE-HUD-2 next-signal row uses the original aspect word and distance",
            () =>
            {
                DriverTelemetrySnapshot telemetry = ReadDriverTelemetry();
                return telemetry.NextSignal is "Red" or "Yellow" or "Green" &&
                    telemetry.NextSignalState is int state &&
                    DriverSignalWord(state) == telemetry.NextSignal &&
                    telemetry.NextSignalMetres is > 0f &&
                    R10HudDistanceFormat.IsMatch(telemetry.NextSignalDistance) &&
                    telemetry.NextSignalDistance != "--";
            },
            () =>
            {
                DriverTelemetrySnapshot telemetry = ReadDriverTelemetry();
                return $"signal='{telemetry.NextSignal}' state={telemetry.NextSignalState} " +
                    $"decided={telemetry.NextSignalDecided} " +
                    $"distance='{telemetry.NextSignalDistance}' m={telemetry.NextSignalMetres ?? 0f:F1} " +
                    $"gaps={telemetry.ProducerGap}";
            });

        check("PAUSE-HUD-2 gradient row uses the applied physics owner and original format",
            () =>
            {
                Train? train = ActiveShellTrain();
                DriverTelemetrySnapshot telemetry = ReadDriverTelemetry();
                return train is not null &&
                    telemetry.GradientPercent is float percent &&
                    MathF.Abs(percent - train.Physics.LastGradientPermille / 10f) < 1e-4f &&
                    R10HudGradientFormat.IsMatch(telemetry.Gradient);
            },
            () =>
            {
                Train? train = ActiveShellTrain();
                DriverTelemetrySnapshot telemetry = ReadDriverTelemetry();
                return $"gradient='{telemetry.Gradient}' percent={telemetry.GradientPercent} " +
                    $"permille={(train is null ? "none" : train.Physics.LastGradientPermille.ToString("F2"))}";
            });

        check("PAUSE-HUD-2 telemetry block was drawn from the live owners",
            () => DriverTelemetryDrawn is { } drawn &&
                drawn.Limit == ReadDriverTelemetry().Limit &&
                drawn.Speed.Length > 0 && drawn.Time.Length > 0,
            () =>
            {
                DriverTelemetrySnapshot? drawn = DriverTelemetryDrawn;
                return drawn is null ? "not drawn"
                    : $"speed='{drawn.Speed}' limit='{drawn.Limit}' time='{drawn.Time}' " +
                      $"next='{drawn.NextLimit}' signal='{drawn.NextSignal}' gradient='{drawn.Gradient}'";
            });

        check("PAUSE-HUD-2 HUD has no always-on brake-pressure box",
            () => DriverTelemetryDrawn is { } drawn &&
                !new[] { drawn.Speed, drawn.Limit, drawn.Time, drawn.NextLimit,
                        drawn.NextLimitDistance, drawn.NextSignal, drawn.NextSignalDistance,
                        drawn.Gradient }
                    .Any(value => value.Contains("brake", StringComparison.OrdinalIgnoreCase) ||
                        value.Contains("pressure", StringComparison.OrdinalIgnoreCase) ||
                        value.Contains("cylinder", StringComparison.OrdinalIgnoreCase)),
            () => DriverTelemetryDrawn is { } drawn
                ? $"speed='{drawn.Speed}' limit='{drawn.Limit}' gradient='{drawn.Gradient}'"
                : "not drawn");

        // ---- measured geometry / colours (INDEX 2026-10-20, 3020x1440 game viewport)
        check("PAUSE-HUD-2 box 1 is the measured 440x133 at x2580-3019 / y90-222",
            () =>
            {
                var box = DriverSpeedPanelBounds(3020f,1440f);
                return R10HudNear(box.X,2580f) && R10HudNear(box.Y,90f) &&
                    R10HudNear(box.W,440f) && R10HudNear(box.H,133f);
            },
            () =>
            {
                var box = DriverSpeedPanelBounds(1600f, 900f);
                return $"x={box.X:F3} y={box.Y:F3} w={box.W:F3} h={box.H:F3} " +
                    $"expected x={1600f * 2580f / 3020f:F3} y={900f * 90f / 1440f:F3} " +
                    $"w={1600f * 440f / 3020f:F3} h={900f * 133f / 1440f:F3}";
            });

        check("PAUSE-HUD-2 box 2 is bottom-anchored at y502 and grows to y228",
            () =>
            {
                var box = DriverNextPanelBounds(3020f,1440f,hasNextLimit:true);
                var shortBox = DriverNextPanelBounds(3020f,1440f,hasNextLimit:false);
                return R10HudNear(box.Y,228f) && R10HudNear(box.Y+box.H,503f) &&
                    R10HudNear(shortBox.Y,331f) && R10HudNear(shortBox.Y+shortBox.H,503f);
            },
            () =>
            {
                var box = DriverNextPanelBounds(1600f, 900f, hasNextLimit: true);
                var shortBox = DriverNextPanelBounds(1600f, 900f, hasNextLimit: false);
                return $"full={box.Y:F3}..{box.Y + box.H:F3} short={shortBox.Y:F3}..{shortBox.Y + shortBox.H:F3}";
            });

        check("HUD source colours tint the native glyphs once; measured plate gradient is retained",
            () => R10HudSame(DriverHudGreenForAcceptance,new Vector4(0,1,0,1)) &&
                R10HudSame(DriverHudWhiteForAcceptance,Vector4.One) &&
                R10HudSame(DriverHudRedForAcceptance,new Vector4(1,0,0,1)) &&
                R10HudSame(DriverPanelGradientStopAt(0), new Vector4(51 / 255f, 86 / 255f, 102 / 255f, 1f)) &&
                R10HudSame(DriverPanelGradientStopAt(1), new Vector4(42 / 255f, 74 / 255f, 88 / 255f, 1f)) &&
                R10HudSame(DriverPanelGradientStopAt(2), new Vector4(36 / 255f, 65 / 255f, 80 / 255f, 1f)) &&
                R10HudSame(DriverPanelGradientStopAt(3), new Vector4(38 / 255f, 68 / 255f, 82 / 255f, 1f)) &&
                R10HudNear(DriverPanelGradientStopT(1), .45f, .0001f) &&
                R10HudNear(DriverPanelGradientStopT(2), .80f, .0001f) &&
                R10HudNear(DriverHudCapNativeForAcceptance, 26f, .001f) &&
                R10HudNear(DriverHudCapAtHeight(900f), 16.25f, .01f),
            () => $"green={DriverHudGreenForAcceptance} white={DriverHudWhiteForAcceptance} " +
                $"red={DriverHudRedForAcceptance} stops=" +
                string.Join(" | ", Enumerable.Range(0, DriverPanelGradientStopCount)
                    .Select(i => $"{DriverPanelGradientStopT(i):F2}:{DriverPanelGradientStopAt(i)}")) +
                $" cap={DriverHudCapAtHeight(900f):F3}");

        check("PAUSE-HUD-2 overspeed reddens SPEED only and never LIMIT",
            () => DriverOverspeed(82f, 80f) && !DriverOverspeed(58f, 80f) &&
                !DriverOverspeed(0f, 40f) &&
                R10HudSame(DriverSpeedRowInk(true), DriverHudRedForAcceptance) &&
                R10HudSame(DriverSpeedRowInk(false), DriverHudGreenForAcceptance) &&
                R10HudSame(DriverLimitRowInk, DriverHudGreenForAcceptance),
            () => $"82/80={DriverOverspeed(82f, 80f)} 58/80={DriverOverspeed(58f, 80f)} " +
                $"0/40={DriverOverspeed(0f, 40f)} " +
                $"speedRed={DriverSpeedRowInk(true)} limit={DriverLimitRowInk}");

        check("PAUSE-HUD-2 normal play does not draw the port-only notice banner",
            () => !DriverNoticeBannerAllowedForAcceptance,
            () => $"debug={(_debug is { Visible: true } ? "on" : "off")} " +
                $"allowed={DriverNoticeBannerAllowedForAcceptance}");

        check("PAUSE-HUD-2 running top bar shows the grey pause bars",
            () => UiSpriteFile(_shellControls.Single(control => control.Id == "driver-pause")) ==
                "hud_pause_off.png",
            () => $"sprite={UiSpriteFile(_shellControls.Single(control => control.Id == "driver-pause"))}");
        capture("pause-hud-2-driver-hud");

        // ---- HUD-FIX-2 measured pixel checks on the frame that was just written ----
        (float, float, float, float) Box1() => DriverSpeedPanelBounds(ClientSize.X, ClientSize.Y);
        (float, float, float, float) Box2() =>
            DriverNextPanelBounds(ClientSize.X, ClientSize.Y, hasNextLimit: true);

        check("HUD-FIX-2 plate gradient is baked into both boxes (3 y-samples per box)",
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                if (frame is null) return false;
                return R10HudGradientMatches(frame, Box1()) && R10HudGradientMatches(frame, Box2());
            },
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                return frame is null ? "capture unavailable (run with --shell-capture-dir)"
                    : "box1 " + R10HudGradientDetail(frame, Box1()) +
                      "; box2 " + R10HudGradientDetail(frame, Box2());
            });

        check("HUD-FIX-2 both boxes carry the four-band 8/12 px bevel with the dark groove",
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                if (frame is null) return false;
                return R10HudBevelMatches(frame, Box1()) && R10HudBevelMatches(frame, Box2());
            },
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                return frame is null ? "capture unavailable (run with --shell-capture-dir)"
                    : "box1 " + R10HudBevelDetail(frame, Box1()) +
                      "; box2 " + R10HudBevelDetail(frame, Box2());
            });

        check("HUD-FIX-2 HUD face renders the measured cap, ink density and letter gaps",
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                if (frame is null) return false;
                R10InkStats? speed = R10HudLabelInk(frame, "SPEED:");
                if (speed is null) return false;
                // Reference: cap 17 px core at 900, ink density 0.606, 2-4 px inter-letter
                // gaps. build-63: density 0.640 and 'SPEED' merged into one 57 px run.
                return speed.Y1 - speed.Y0 + 1 is >= 16 and <= 19 &&
                    speed.Density is >= .54 and <= .63 &&
                    speed.Gaps >= 2 &&
                    R10HudNear(DriverHudFontXScaleForAcceptance, .781f, .001f);
            },
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                if (frame is null) return "capture unavailable (run with --shell-capture-dir)";
                R10InkStats? speed = R10HudLabelInk(frame, "SPEED:");
                return (speed is null ? "no SPEED: ink found"
                        : $"cap={speed.Y1 - speed.Y0 + 1} ink={speed.Ink} " +
                          $"bbox={speed.X0}-{speed.X1} density={speed.Density:F3} " +
                          $"gaps={speed.Gaps}") +
                    $" xScale={DriverHudFontXScaleForAcceptance:F3} " +
                    $"pixel={DriverHudFontPixelForAcceptance(900f):F3}";
            });

        check("HUD-FIX-2 running pause bars are the measured 7x12 px #B4B2B5 pair",
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                if (frame is null) return false;
                (int W, int H, int N)? bars = R10HudDiscInkRect(frame,
                    R10HudButtonRect("driver-pause"), (180, 178, 181), 26);
                return bars is { } rect && Math.Abs(rect.W - 7) <= 2 &&
                    Math.Abs(rect.H - 12) <= 2 && rect.N >= 40;
            },
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                if (frame is null) return "capture unavailable (run with --shell-capture-dir)";
                (int W, int H, int N)? bars = R10HudDiscInkRect(frame,
                    R10HudButtonRect("driver-pause"), (180, 178, 181), 26);
                return bars is { } rect ? $"bars={rect.W}x{rect.H} n={rect.N}"
                    : "no running pause bars found";
            });

        check("HUD-FIX-2 running pause button samples the measured face and ring inks",
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                if (frame is null) return false;
                return R10HudDiscInk(frame, R10HudButtonRect("driver-pause"), ring: false,
                        RunningDiscFaceInk) &&
                    R10HudDiscInk(frame, R10HudButtonRect("driver-pause"), ring: true,
                        RunningDiscRingInk);
            },
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                return frame is null ? "capture unavailable (run with --shell-capture-dir)"
                    : R10HudButtonDetail(frame, R10HudButtonRect("driver-pause"),
                        RunningDiscFaceInk, RunningDiscRingInk);
            });

        check("HUD-FIX-2 yellow signal/limit value is the measured #DEE63F",
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                if (frame is null) return false;
                (float X, float Y, float W, float H) box = Box2();
                ((int R, int G, int B) Colour, int N)? yellow = R10Colour(frame,
                    (int)box.X, (int)box.Y, (int)(box.X + box.W), (int)(box.Y + box.H),
                    c => c.R > 150 && c.G > 170 && c.B < 140 && c.G > c.B + 60);
                return yellow is { } value && value.N >= 40 &&
                    R10Delta(value.Colour, (222, 230, 63)) <= 12;
            },
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-driver-hud");
                if (frame is null) return "capture unavailable (run with --shell-capture-dir)";
                (float X, float Y, float W, float H) box = Box2();
                ((int R, int G, int B) Colour, int N)? yellow = R10Colour(frame,
                    (int)box.X, (int)box.Y, (int)(box.X + box.W), (int)(box.Y + box.H),
                    c => c.R > 150 && c.G > 170 && c.B < 140 && c.G > c.B + 60);
                return yellow is { } value
                    ? $"yellow median={R10Show(value.Colour)} n={value.N} " +
                      $"delta={R10Delta(value.Colour, (222, 230, 63))} vs 222,230,63; " +
                      $"signal='{ReadDriverTelemetry().NextSignal}'"
                    : $"no yellow value drawn (signal='{ReadDriverTelemetry().NextSignal}')";
            });

        // ---- free roam follows the active train/session, not the camera mode
        Step("PAUSE-HUD-2 open a driver dropdown before free roam", () => _driverMenuOpen = true);
        WaitFrames(1, "dropdown laid out");
        Step("PAUSE-HUD-2 enter free roam", () => SelectDriverCamera("Free roaming view"));
        WaitFrames(3, "free-roam HUD layout");
        check("PAUSE-HUD-2 free roam clears the stale driver dropdown",
            () => FreeCameraRoaming &&
                _shellControls.Any(control => control.Id == "hud-dcc"),
            () => $"roaming={FreeCameraRoaming} controls=" +
                string.Join(",", _shellControls.Select(control => control.Id)));
        check("PAUSE-HUD-2 free roam with an active train keeps the full driver HUD",
            () => DriverHudVisible && R10HudHasAnyDriverControl(_shellControls) &&
                _shellControls.Any(control => control.Id == "hud-dcc") &&
                _shellControls.Any(control => control.Id == "hud-train") &&
                _shellControls.Any(control => control.Id == "hud-orders") &&
                DriverTelemetryDrawn is not null,
            () => "visible=" + DriverHudVisible + " drawn=" + (DriverTelemetryDrawn is not null) +
                " controls=" + string.Join(",", _shellControls.Select(control => control.Id)));
        check("PAUSE-HUD-2 free roam keeps the top bar and both original camera buttons",
            () => R10HudTopBarIds.All(id => _shellControls.Any(control => control.Id == id)) &&
                _shellControls.Any(control => control.Id == "hud-free-move") &&
                _shellControls.Any(control => control.Id == "hud-free-look"),
            () => "controls=" + string.Join(",", _shellControls.Select(control => control.Id)));
        capture("pause-hud-2-free-roam");

        Step("PAUSE-HUD-2 switch to locked-look", EnterFreeCameraLockedLook);
        WaitFrames(2, "locked-look HUD layout");
        check("PAUSE-HUD-2 locked-look keeps the same active-train HUD",
            () => FreeCameraLockedLook && DriverHudVisible &&
                _shellControls.Any(control => control.Id == "hud-dcc") &&
                _shellControls.Any(control => control.Id == "hud-free-look"),
            () => $"locked={FreeCameraLockedLook} visible={DriverHudVisible} controls=" +
                string.Join(",", _shellControls.Select(control => control.Id)));
        capture("pause-hud-2-free-roam-locked");

        // ---- HUD-FIX-2 NO-TRAIN free-roam frame. The original 11:04 viewer frame
        // (Cameras/Free-Roaming-and-Compass/Screenshot_2026-10-20-11-04-46-564) shows only the
        // top bar and both camera buttons over the world - no telemetry, portrait or DCC
        // panel - while the 17:27 frame with an active train shows the full HUD. The rule
        // (HUD follows the active train) already passes; the missing half was visual proof,
        // because every earlier scenario kept a train. This fixture detaches the consist the
        // same way a loaded session with no live train would read (ActiveShellTrain() null)
        // and restores it afterwards; no HUD flag or draw override is involved.
        var detachedTrains = new List<Train>();
        Step("HUD-FIX-2 detach the active train for the original no-train viewer frame", () =>
        {
            detachedTrains.Clear();
            if (_sim is null) return;
            detachedTrains.AddRange(_sim.Trains);
            _sim.Trains.Clear();
            _driverTelemetryCache = null;
        });
        WaitFrames(4, "no-train viewer layout");
        check("HUD-FIX-2 no-train free roam keeps only the top bar and both camera buttons",
            () => _sim is { Trains.Count: 0 } && ActiveShellTrain() is null &&
                !DriverHudVisible && !R10HudHasAnyDriverControl(_shellControls) &&
                R10HudTopBarIds.All(id => _shellControls.Any(control => control.Id == id)) &&
                _shellControls.Any(control => control.Id == "hud-free-move") &&
                _shellControls.Any(control => control.Id == "hud-free-look"),
            () => "trains=" + (_sim?.Trains.Count ?? -1) + " visible=" + DriverHudVisible +
                " controls=" + string.Join(",", _shellControls.Select(control => control.Id)));
        capture("free-roam-no-train");

        check("HUD-FIX-2 no-train frame carries no telemetry plate below the top bar (pixel sample)",
            () =>
            {
                R10CaptureFrame? frame = R10Capture("free-roam-no-train");
                if (frame is null) return false;
                int below = R10HudPlateBelowTopBar(frame);
                // Reference 11:04: 4 teal px below the top bar. build-63's free roam with a
                // train: 57,923 px (measured by CMP-HUD on the same capture size).
                return below <= 200;
            },
            () =>
            {
                R10CaptureFrame? frame = R10Capture("free-roam-no-train");
                if (frame is null) return "capture unavailable (run with --shell-capture-dir)";
                return $"plate px below the top bar={R10HudPlateBelowTopBar(frame)} " +
                    "(reference 11:04 = 4; build-63 with a train = 57923)";
            });

        check("HUD-FIX-2 no-train frame still draws the top bar and both camera buttons",
            () =>
            {
                R10CaptureFrame? frame = R10Capture("free-roam-no-train");
                if (frame is null) return false;
                (float X, float Y, float W, float H) bar =
                    (0f, 0f, ClientSize.X, 36.25f * DriverDpForAcceptance);
                return R10BrightPixels(frame, bar, 90) >= 2000 &&
                    R10HudButtonVisible(frame, "hud-free-move") &&
                    R10HudButtonVisible(frame, "hud-free-look");
            },
            () =>
            {
                R10CaptureFrame? frame = R10Capture("free-roam-no-train");
                if (frame is null) return "capture unavailable (run with --shell-capture-dir)";
                (float X, float Y, float W, float H) bar =
                    (0f, 0f, ClientSize.X, 36.25f * DriverDpForAcceptance);
                return $"top-bar bright px={R10BrightPixels(frame, bar, 90)} " +
                    $"move={R10HudButtonVisible(frame, "hud-free-move")} " +
                    $"look={R10HudButtonVisible(frame, "hud-free-look")}";
            });

        Step("HUD-FIX-2 restore the detached consist", () =>
        {
            if (_sim is null) return;
            _sim.Trains.Clear();
            _sim.Trains.AddRange(detachedTrains);
            _driverTelemetryCache = null;
        });
        WaitFrames(4, "restored train layout");
        check("HUD-FIX-2 restoring the train restores the full measured HUD",
            () => ActiveShellTrain() is not null && DriverHudVisible &&
                _shellControls.Any(control => control.Id == "hud-dcc") &&
                ReadDriverTelemetry().Limit is not "--",
            () => "trains=" + (_sim?.Trains.Count ?? -1) + " visible=" + DriverHudVisible +
                $" limit='{ReadDriverTelemetry().Limit}'");
        capture("pause-hud-2-free-roam-restored");

        // ---- exact pause presentation
        Step("PAUSE-HUD-2 pause in free roam", () => PauseShell("pause-hud-2-acceptance"));
        WaitFrames(3, "paused HUD layout");
        check("PAUSE-HUD-2 pause draws no veil and keeps the active-train HUD",
            () => _shellState == ShellStateKind.Paused && DriverHudVisible &&
                PausedVeilAlpha == 0f &&
                _shellControls.Any(control => control.Id == "hud-dcc") &&
                _shellControls.Any(control => control.Id == "hud-train"),
            () => $"state={_shellState} visible={DriverHudVisible} veil={PausedVeilAlpha} " +
                $"controls={string.Join(",", _shellControls.Select(control => control.Id))}");
        // Supersedes the old JPEG-derived centre/debug-font/warm-ink fit.
        // Exact native44c36c/28b650 calls and before source are retained in
        // artifacts/ui-completion78-20261025/raster-precision.
        check("PAUSE-HUD-2 paused word uses source font21 native coordinates and white ink",
            () =>
            {
                var rect=SourcePausedRect78(1258,600,47);
                return rect==new PausedNativeRect78(603,277,48,16)&&
                    _pausedSourceAdvance78==47&&_pausedSourcePaints78>0&&
                    _pausedSourceRect78==SourcePausedRect78(_pausedSourceRaster78.X,_pausedSourceRaster78.Y,47)&&
                    R10HudSame(PausedInk,Vector4.One);
            },
            () => System.Text.Json.JsonSerializer.Serialize(PausedSourceState78()));
        check("PAUSE-HUD-2 paused top bar swaps the pause bars for the white play triangle",
            () => UiSpriteFile(_shellControls.Single(control => control.Id == "driver-pause")) ==
                "hud_pause_on.png" &&
                R10HudSame(PausedPlayInk,
                    new Vector4(247 / 255f, 248 / 255f, 237 / 255f, 1f)) &&
                R10HudSame(PausedBarsInk,
                    new Vector4(180 / 255f, 178 / 255f, 181 / 255f, 1f)),
            () => $"sprite={UiSpriteFile(_shellControls.Single(control => control.Id == "driver-pause"))} " +
                $"play={PausedPlayInk} bars={PausedBarsInk}");
        capture("pause-hud-2-paused");

        check("HUD-FIX-2 paused button samples the brightened face and the measured gold ring",
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-paused");
                if (frame is null) return false;
                return R10HudDiscInk(frame, R10HudButtonRect("driver-pause"), ring: false,
                        PausedDiscFaceInk) &&
                    R10HudDiscInk(frame, R10HudButtonRect("driver-pause"), ring: true,
                        PausedDiscRingInk);
            },
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-paused");
                return frame is null ? "capture unavailable (run with --shell-capture-dir)"
                    : R10HudButtonDetail(frame, R10HudButtonRect("driver-pause"),
                        PausedDiscFaceInk, PausedDiscRingInk);
            });

        check("HUD-FIX-2 source-white Paused glyphs are visible at their native rectangle",
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-paused");
                if (frame is null) return false;
                ((int R, int G, int B) Colour, int N)? ink = R10HudPauseWordInk(frame);
                // World colour survives under antialiased edges. This finite
                // visibility check is separate from isolated source-pixel and
                // original/current capture comparisons in paused-source78.
                return ink is { } value&&value.N>=120&&
                    Math.Max(value.Colour.R,Math.Max(value.Colour.G,value.Colour.B))-
                    Math.Min(value.Colour.R,Math.Min(value.Colour.G,value.Colour.B))<=18;
            },
            () =>
            {
                R10CaptureFrame? frame = R10Capture("pause-hud-2-paused");
                if (frame is null) return "capture unavailable (run with --shell-capture-dir)";
                ((int R, int G, int B) Colour, int N)? ink = R10HudPauseWordInk(frame);
                if (ink is not { } value) return "no source-white pause word ink found";
                return $"ink median={R10Show(value.Colour)} n={value.N} " +
                    $"source RGBA=1,1,1,1; blended world RGB is diagnostic " +
                    R10HudPauseWordDensity(frame);
            });

        Step("PAUSE-HUD-2 resume into free roam", () => ResumeShell("pause-hud-2-acceptance"));
        WaitFrames(3, "resumed HUD layout");
        check("PAUSE-HUD-2 resume returns to the active-train HUD without stale panels",
            () => _shellState == ShellStateKind.Driver && FreeCameraActive &&
                DriverHudVisible && !_driverMenuOpen && !_driverCameraOpen &&
                _shellControls.Any(control => control.Id == "hud-dcc"),
            () => $"state={_shellState} active={FreeCameraActive} visible={DriverHudVisible} " +
                "controls=" + string.Join(",", _shellControls.Select(control => control.Id)));
        check("PAUSE-HUD-2 running top bar restores the grey pause bars",
            () => UiSpriteFile(_shellControls.Single(control => control.Id == "driver-pause")) ==
                "hud_pause_off.png",
            () => $"sprite={UiSpriteFile(_shellControls.Single(control => control.Id == "driver-pause"))}");

        // Leaving free roam keeps the same HUD; only the camera changes.
        Step("PAUSE-HUD-2 leave free roam for the driver camera",
            () => SelectDriverCamera("Lineside view"));
        WaitFrames(3, "restored driver HUD layout");
        check("PAUSE-HUD-2 driver HUD and telemetry remain after leaving free roam",
            () => !FreeCameraActive && DriverHudVisible &&
                _shellControls.Any(control => control.Id == "hud-dcc") &&
                _shellControls.Any(control => control.Id == "hud-train") &&
                ReadDriverTelemetry().LimitKmh is > 0f &&
                ReadDriverTelemetry().Limit != "--",
            () => $"active={FreeCameraActive} controls=" +
                string.Join(",", _shellControls.Select(control => control.Id)) +
                $" limit='{ReadDriverTelemetry().Limit}'");
        capture("pause-hud-2-driver-restored-hud");

        // ---- overspeed evidence: the original 82 > 80 frame reddens SPEED, LIMIT stays green.
        // The fixture seeds the authoritative physics speed while the session is paused, so the
        // frozen frame shows exactly the HUD state a moving 90 km/h train would; no HUD flag or
        // draw override is involved.
        float seededSpeed = 0f;
        Step("PAUSE-HUD-2 pause for the overspeed frame",
            () => PauseShell("pause-hud-2-overspeed"));
        WaitFrames(2, "paused overspeed layout");
        Step("PAUSE-HUD-2 seed an overspeed physics state for the HUD", () =>
        {
            seededSpeed = ActiveShellTrain()!.Physics.Speed;
            ActiveShellTrain()!.Physics.Speed = 25f; // 90 km/h > the authored 80 km/h limit
            _driverTelemetryCache = null;
        });
        WaitFrames(3, "overspeed telemetry refresh");
        Step("wait for the original red half of the overspeed flash",null,
            ()=>DriverSpeedRowRedDrawn,900);
        check("PAUSE-HUD-2 overspeed reddens the drawn SPEED row and keeps LIMIT green",
            () => ActiveShellTrain() is { } live &&
                DriverOverspeed(live.SpeedKmh, ReadDriverTelemetry().LimitKmh) &&
                DriverSpeedRowRedDrawn &&
                R10HudSame(DriverLimitRowInk, DriverHudGreenForAcceptance),
            () => $"speed={ActiveShellTrain()?.SpeedKmh:F1} " +
                $"limit={ReadDriverTelemetry().LimitKmh} " +
                $"overspeed={DriverOverspeed(ActiveShellTrain()!.SpeedKmh, ReadDriverTelemetry().LimitKmh)} " +
                $"drawnRed={DriverSpeedRowRedDrawn}");
        capture("pause-hud-2-overspeed");
        Step("PAUSE-HUD-2 restore the seeded speed", () =>
        {
            ActiveShellTrain()!.Physics.Speed = seededSpeed;
            _driverTelemetryCache = null;
        });
        Step("PAUSE-HUD-2 resume after the overspeed frame",
            () => ResumeShell("pause-hud-2-overspeed"));
        WaitFrames(35, "speed restored telemetry refresh");

        // The same block in the player's imperial setting uses the original mph/mi. units.
        Step("PAUSE-HUD-2 switch the player units to imperial", () => _shellSettings.MetricUnits = false);
        WaitFrames(35, "imperial telemetry refresh");
        check("PAUSE-HUD-2 imperial telemetry uses the original mph and mi. units",
            () =>
            {
                DriverTelemetrySnapshot telemetry = ReadDriverTelemetry();
                return telemetry.Limit.EndsWith(" mph", StringComparison.Ordinal) &&
                    telemetry.NextLimit.EndsWith("mph", StringComparison.Ordinal) &&
                    telemetry.NextLimitDistance.EndsWith("mi.", StringComparison.Ordinal) &&
                    telemetry.NextSignalDistance.EndsWith("mi.", StringComparison.Ordinal);
            },
            () =>
            {
                DriverTelemetrySnapshot telemetry = ReadDriverTelemetry();
                return $"limit='{telemetry.Limit}' next='{telemetry.NextLimit}' " +
                    $"distances='{telemetry.NextLimitDistance}'/'{telemetry.NextSignalDistance}'";
            });
        Step("PAUSE-HUD-2 restore metric units", () => _shellSettings.MetricUnits = true);
        WaitFrames(35, "metric telemetry refresh");

        // The notice banner stays available behind the debug overlay only.
        Step("PAUSE-HUD-2 open the debug overlay", () =>
        {
            _driverNotice = "PAUSE-HUD-2 notice gate";
            if (_debug is not null) _debug.Visible = true;
        });
        WaitFrames(1, "debug notice gate");
        check("PAUSE-HUD-2 notice banner is available behind the debug flag",
            () => DriverNoticeBannerAllowedForAcceptance && _debug is { Visible: true },
            () => $"debug={(_debug is { Visible: true } ? "on" : "off")} " +
                $"allowed={DriverNoticeBannerAllowedForAcceptance}");
        Step("PAUSE-HUD-2 close the debug overlay", () =>
        {
            if (_debug is not null) _debug.Visible = false;
            _driverNotice = "";
        });
        check("PAUSE-HUD-2 notice banner is off again in normal play",
            () => !DriverNoticeBannerAllowedForAcceptance, null);
    }

    // ------------------------------------------------------------ HUD-FIX-2 helpers

    /// <summary>The three measured y-bands CMP-HUD used for the plate gradient, as
    /// fractions of the panel height.</summary>
    private static readonly (float T0, float T1)[] R10PlateBands =
    {
        (.10f, .28f), (.40f, .60f), (.72f, .90f),
    };

    private bool R10HudGradientMatches(R10CaptureFrame frame,
        (float X, float Y, float W, float H) box)
    {
        float inset = DriverPanelBevel(ClientSize.X / MathF.Max(.1f, _ui!.Scale),
            ClientSize.Y / MathF.Max(.1f, _ui.Scale), box.W, box.H).Side + 2f;
        double topR = 0, bottomR = 0;
        for (int band = 0; band < R10PlateBands.Length; band++)
        {
            (float t0, float t1) = R10PlateBands[band];
            if (R10PlateBand(frame, box, t0, t1, inset) is not { } measured) return false;
            (int R, int G, int B) expected = R10Bytes(DriverPanelFillAt((t0 + t1) * .5f));
            if (R10Delta((measured.R, measured.G, measured.B), expected) > 10) return false;
            if (band == 0) topR = measured.R;
            if (band == R10PlateBands.Length - 1) bottomR = measured.R;
        }
        // The plate loses luminance top-to-bottom; a flat fill cannot satisfy this.
        return topR - bottomR >= 8;
    }

    private string R10HudGradientDetail(R10CaptureFrame frame,
        (float X, float Y, float W, float H) box)
    {
        float inset = DriverPanelBevel(ClientSize.X / MathF.Max(.1f, _ui!.Scale),
            ClientSize.Y / MathF.Max(.1f, _ui.Scale), box.W, box.H).Side + 2f;
        var parts = new List<string>();
        foreach ((float t0, float t1) in R10PlateBands)
        {
            (int R, int G, int B) expected = R10Bytes(DriverPanelFillAt((t0 + t1) * .5f));
            parts.Add(R10PlateBand(frame, box, t0, t1, inset) is { } measured
                ? $"{measured.R},{measured.G},{measured.B}[{measured.N}]/exp {R10Show(expected)}"
                : $"none/exp {R10Show(expected)}");
        }
        return string.Join(" ", parts);
    }

    private bool R10HudBevelMatches(R10CaptureFrame frame,
        (float X, float Y, float W, float H) box)
    {
        var bevel = DriverPanelBevel(ClientSize.X / MathF.Max(.1f, _ui!.Scale),
            ClientSize.Y / MathF.Max(.1f, _ui.Scale), box.W, box.H);
        R10EdgeProfile? side = R10Edge(frame, box, horizontal: true,
            (int)MathF.Ceiling(bevel.Side) + 9, DriverPanelFillAt(.5f));
        if (side is null) return false;
        // Measured: 8 px of 3020 -> 4.24 px at 1600, i.e. four 1-px bands before the fill.
        int sideFill = (int)MathF.Ceiling(bevel.Side) + 1;
        if (Math.Abs(side.FillOffset - sideFill) > 2) return false;
        if (side.Bands < 3) return false;
        if (side.BrightestLum < 185) return false;   // #C8D0D3 highlight (206)
        if (side.DarkestLum > 120) return false;     // #526C79 dark groove (104)
        R10EdgeProfile? top = R10Edge(frame, box, horizontal: false,
            (int)MathF.Ceiling(bevel.Top) + 9, DriverPanelFillAt(bevel.Top / box.H));
        if (top is null) return false;
        if (top.FillOffset <= side.FillOffset) return false;  // top bevel is wider than the side
        return top.DarkestLum <= 120;
    }

    private string R10HudBevelDetail(R10CaptureFrame frame,
        (float X, float Y, float W, float H) box)
    {
        var bevel = DriverPanelBevel(ClientSize.X / MathF.Max(.1f, _ui!.Scale),
            ClientSize.Y / MathF.Max(.1f, _ui.Scale), box.W, box.H);
        R10EdgeProfile? side = R10Edge(frame, box, horizontal: true,
            (int)MathF.Ceiling(bevel.Side) + 9, DriverPanelFillAt(.5f));
        R10EdgeProfile? top = R10Edge(frame, box, horizontal: false,
            (int)MathF.Ceiling(bevel.Top) + 9, DriverPanelFillAt(bevel.Top / box.H));
        string Show(R10EdgeProfile? p) => p is null ? "no fill found"
            : $"fill@{p.FillOffset} (bevel {bevel.Side:F2}/{bevel.Top:F2}) " +
              $"bands={p.Bands} bright={p.BrightestLum} dark={p.DarkestLum} [{p.Sequence}]";
        return "side " + Show(side) + " top " + Show(top);
    }

    /// <summary>The 'SPEED:' run measured exactly where the draw pass puts it, with the green
    /// telemetry ink mask (g &gt; 120, g &gt; r/b + 60) - the same label CMP-HUD measured at
    /// density 0.640 with no inter-letter gaps on build-63.</summary>
    private R10InkStats? R10HudLabelInk(R10CaptureFrame frame, string label)
    {
        int w = ClientSize.X, h = ClientSize.Y;
        float pixel = DriverHudFontPixelForAcceptance(h);
        float labelX = w * (2621f / DriverReferenceW);
        float valueX = w * (2823f / DriverReferenceW);
        float rowY = h * (97f / DriverReferenceH) - 2f * pixel;
        _ = label;
        int x0 = (int)MathF.Floor(labelX - 3f);
        int x1 = (int)MathF.Ceiling(valueX - 4f);
        // Only this row's ink: the next row starts 24 px lower, so a taller window would
        // merge LIMIT: into the sample (measured cap/density are per row).
        int y0 = (int)MathF.Floor(rowY + 1f);
        int y1 = (int)MathF.Ceiling(rowY + 21f);
        return R10Ink(frame, x0, y0, x1, y1, c =>
            c.G > 120 && c.G > c.R + 60 && c.G > c.B + 60);
    }

    private (float X, float Y, float W, float H) R10HudButtonRect(string id)
    {
        UiControl? control = _shellControls.FirstOrDefault(c => c.Id == id);
        return control is null ? (0f, 0f, 0f, 0f)
            : (control.X, control.Y, control.W, control.H);
    }

    /// <summary>Sample one of the two painted disc inks (face at 0.40 R, gold ring at
    /// 0.64 R) on the button's horizontal centre line; both points are clear of the glyph
    /// and of the anti-aliased edge.</summary>
    private static bool R10HudDiscInk(R10CaptureFrame frame,
        (float X, float Y, float W, float H) rect, bool ring, Vector4 expected)
    {
        if (rect.W <= 0f) return false;
        float cx = rect.X + rect.W * .5f, cy = rect.Y + rect.H * .5f;
        float radius = rect.W * .5f;
        float fraction = ring ? .64f : .40f;
        (int R, int G, int B) sample = frame.At((int)MathF.Round(cx - radius * fraction),
            (int)MathF.Round(cy));
        return R10Delta(sample, R10Bytes(expected)) <= 8;
    }

    private static string R10HudButtonDetail(R10CaptureFrame frame,
        (float X, float Y, float W, float H) rect, Vector4 face, Vector4 ring)
    {
        if (rect.W <= 0f) return "driver-pause control not laid out";
        float cx = rect.X + rect.W * .5f, cy = rect.Y + rect.H * .5f;
        float radius = rect.W * .5f;
        (int R, int G, int B) faceSample =
            frame.At((int)MathF.Round(cx - radius * .40f), (int)MathF.Round(cy));
        (int R, int G, int B) ringSample =
            frame.At((int)MathF.Round(cx - radius * .64f), (int)MathF.Round(cy));
        return $"face={R10Show(faceSample)} (exp {R10Show(R10Bytes(face))}) " +
            $"ring={R10Show(ringSample)} (exp {R10Show(R10Bytes(ring))})";
    }

    /// <summary>Tight rect of the pixels within <paramref name="tolerance"/> of a colour
    /// inside a region: the running pause-bar pair (#B4B2B5, measured 8x9 on build-63 and
    /// 13x23 native = 7x12 here).</summary>
    private static (int W, int H, int N)? R10HudDiscInkRect(R10CaptureFrame frame,
        (float X, float Y, float W, float H) rect, (int R, int G, int B) colour, int tolerance)
    {
        if (rect.W <= 0f) return null;
        int x0 = (int)MathF.Floor(rect.X), x1 = (int)MathF.Ceiling(rect.X + rect.W);
        int y0 = (int)MathF.Floor(rect.Y), y1 = (int)MathF.Ceiling(rect.Y + rect.H);
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1, count = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (R10Delta(frame.At(x, y), colour) > tolerance) continue;
                count++;
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
        return count < 40 ? null : (maxX - minX + 1, maxY - minY + 1, count);
    }

    /// <summary>Bright neutral coverage within the source native glyph rectangle.
    /// World pixels may contribute; this is visibility, not a source-pixel oracle.</summary>
    private ((int R, int G, int B) Colour, int N)? R10HudPauseWordInk(
        R10CaptureFrame frame)
    {
        var (x0,y0,x1,y1)=PausedSourcePhysicalBounds78(frame.Width,frame.Height);
        return R10Colour(frame, x0, y0, x1, y1,
            c => R10Lum(c)>=190&&Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B))<=18);
    }

    /// <summary>Diagnostic coverage only; the old warm-mask density used a different font.</summary>
    private string R10HudPauseWordDensity(R10CaptureFrame frame)
    {
        var (x0,y0,x1,y1)=PausedSourcePhysicalBounds78(frame.Width,frame.Height);
        R10InkStats? stats = R10Ink(frame, x0, y0, x1, y1,
            c => R10Lum(c)>=190&&Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B))<=18);
        return stats is null ? "density=none"
            : $"diagnostic density={stats.Density:F3} " +
              $"glyph-bbox={stats.X1 - stats.X0 + 1}x{stats.Y1 - stats.Y0 + 1} " +
              $"gaps={stats.Gaps}";
    }

    /// <summary>Blue-grey plate pixels below the top bar in the right 40% of the frame: the
    /// HUD presence metric for the free-roam rule (reference 11:04 = 4 px,
    /// 17:27/build-63 with a train = 57,923 px at 1600x900).</summary>
    private static int R10HudPlateBelowTopBar(R10CaptureFrame frame)
    {
        int y0 = (int)MathF.Ceiling(36.25f * DriverDpForAcceptance) + 1;
        int x0 = (int)MathF.Floor(frame.Width * .60f);
        return R10PlatePixels(frame, x0, y0, frame.Width - 1, frame.Height - 1);
    }

    private bool R10HudButtonVisible(R10CaptureFrame frame, string id)
    {
        UiControl? control = _shellControls.FirstOrDefault(c => c.Id == id);
        if (control is null) return false;
        return R10BrightPixels(frame, (control.X, control.Y, control.W, control.H), 90) >= 150;
    }
}
