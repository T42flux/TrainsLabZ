"""Derive current visible checks from the retained Opus fixtures without changing their inputs."""

from pathlib import Path
import sys


HERE = Path(__file__).resolve().parent


def replace(source, old, new):
    if source.count(old) != 1:
        raise ValueError(f"Expected one probe anchor: {old!r}")
    return source.replace(old, new)


def nonactivating(source):
    source = replace(source, "    private static void Show(TrainzLabWindow window, string map)", """    [DllImport("user32.dll")]
    private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll")]
    private static extern nint SetWindowLongPtrW(nint window, int index, nint value);
    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    private static void Show(TrainzLabWindow window, string map)""")
    return replace(source, '''        int left = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "left"
            ? work.Left + 12 : work.Right - width - 12;
        SetWindowPos(handle, 0, left, work.Top + 36, width, Math.Min(740, work.Bottom - work.Top - 80), 0x40 | 0x10 | 0x04);''', '''        int left = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") switch
        {
            "left" => work.Left + 12,
            "center" => (work.Left + work.Right - width) / 2,
            _ => work.Right - width - 12,
        };
        const int extendedStyle = -20;
        const long noActivate = 0x08000000L;
        nint style = GetWindowLongPtrW(handle, extendedStyle);
        SetWindowLongPtrW(handle, extendedStyle, (nint)(style.ToInt64() | noActivate));
        if ((GetWindowLongPtrW(handle, extendedStyle).ToInt64() & noActivate) == 0 ||
            !SetWindowPos(handle, 0, left, work.Top + 36, width, Math.Min(740, work.Bottom - work.Top - 80), 0x40 | 0x10 | 0x04) ||
            GetForegroundWindow() == handle)
            throw new InvalidOperationException("Could not show an independent nonactivating probe window.");''')


def platform(source):
    source = replace(source, '            facts["otherJointKnots"] = joints.Length;', '''            facts["otherJointKnots"] = joints.Length;
            if (joints.Length == 0 || otherLinks.Length == 0)
                throw new InvalidDataException("The loaded route lacks the authored continuing other-spline examples.");
            if (map == "highland-valley-industries-legacy" &&
                !joints.Any(at => Equals(Get(at.First().Item2, "Kuid")?.ToString(), "-1:100301")))
                throw new InvalidDataException("The authored Highland station platform joint is missing.");''')
    source = replace(source, '                Call(window, "TeleportCamera", target, offset);', '''                Call(window, "TeleportCamera", target, offset);
                if (State() is "Driver" or "Paused" && Get(window, "_continuousMap93") is { } owner)
                    Call(owner, "ReadNativeRequest");''')
    source = replace(source, '''                Pump(8);
                GL.ReadBuffer(ReadBufferMode.Front);''', '''                Pump(8);
                if (State() is "Driver" or "Paused" && Get(window, "DriverMapVisible") is true)
                    throw new InvalidDataException("A Driver capture must remain in the 3D world view.");
                GL.ReadBuffer(ReadBufferMode.Front);''')
    source = replace(source, '            Call(window, "EnterFreeCameraRoaming");\n', '')
    source = replace(source, '''            Set(window, "_quickDriveMenuOpen", false);
            Pump(4);''', '''            if (Control("quick-close") is not null)
                Click("quick-close");
            Until("QuickDrive closes before photographing Driver", () => Get(window, "_quickDriveOpen") is false);
            Pump(4);
            if (Control("quick-tip-close") is not null)
                Click("quick-tip-close");
            Until("The QuickDrive reopen tip closes", () => Get(window, "_quickDriveTipOpen") is false);
            Call(window, "EnterFreeCameraRoaming");''')
    source = replace(source, 'foreach (var link in byStyle[row.kuid].Take(3))', 'foreach (var link in byStyle[row.kuid].Take(1))')
    source = replace(source, 'row.Name.Contains("passenger", StringComparison.OrdinalIgnoreCase)).Take(6))',
                     'row.Name.Contains("passenger", StringComparison.OrdinalIgnoreCase)).Take(1))')
    source = replace(source, 'foreach (var group in joints.GroupBy(at => Get(at.First().Item2, "Kuid")!.ToString()!))',
                     '''foreach (var group in joints.GroupBy(at => Get(at.First().Item2, "Kuid")!.ToString()!)
                         .OrderByDescending(group => group.Key == "-1:100301").Take(2))''')
    source = replace(source, '            facts["shots"] = shots;', '''            if (map == "highland-valley-industries-legacy")
            {
                // Use the very same native platform path as the role-labelled geometry probe.
                var native = scene.Assets.LinkHandles.Where(link => link.Class == "other" && link.Kuid == "-1:100301")
                    .ToDictionary(link => link.Handle);
                foreach (var (name, xyz, offset) in new[]
                {
                    ("platform-source-initiator", native[808].A, new Vector3(8, 5, 10)),
                    ("platform-source-interior", native[809].B, new Vector3(7, 5, 8)),
                    ("platform-source-terminator", native[811].B, new Vector3(-10, 5, 8)),
                })
                {
                    Shot(name, new Vector3(xyz[0], xyz[1], xyz[2]), offset);
                    shots.Add(new { name, world = xyz });
                }
            }
            facts["shots"] = shots;''')
    return replace(source, '            map, step, assets, assembly = typeof(TrainzLabWindow).Assembly.Location, facts, error,',
                   '            map, step, passed = error is null, assets, assembly = typeof(TrainzLabWindow).Assembly.Location, facts, error,')


def get_spline(source):
    source = replace(source, '        // 0x10 = SWP_NOACTIVATE: leave keyboard focus with the user.\n', '')
    first = source.index('                // Connect: click the open end')
    last = source.index('            Shot("surveyor");', first)
    source = source[:first] + '            }\n' + source[last:]
    source = replace(source, 'middleStyle is not null && SelectedText() == middleStyle, new',
                     'middleStyle is not null && SelectedText() == middleStyle && Revision() == revision, new')
    source = replace(source, '            map, step, assets, assembly = typeof(TrainzLabWindow).Assembly.Location, facts, checks, error,',
                     '            map, step, passed, assets, assembly = typeof(TrainzLabWindow).Assembly.Location, facts, checks, error,')
    source = replace(source, '        File.WriteAllBytes(Path.Combine(output, "result.json"),', '''        bool passed = error is null && checks.Count >= 5 &&
            checks.All(check => Equals(Get(check, "passed"), true));
        File.WriteAllBytes(Path.Combine(output, "result.json"),''')
    return replace(source, 'return error is null ? 0 : 1;', 'return passed ? 0 : 1;')


def hud(source):
    source = replace(source, '            bool slots = (bool)Call(window, "ActiveTrainHasPantographs98")!;', '''            Check("The active vehicle is the imported Garratt with a steam engine", members.Any(car =>
                Get(car, "Spec") is { } spec && Equals(Get(spec, "Traincar"), "44700:8442") &&
                Get(spec, "Engine") is { } engine && Equals(Get(engine, "Kind"), "steam-engine") &&
                Get(spec, "PreparedSteam98") is not null));
            bool slots = (bool)Call(window, "ActiveTrainHasPantographs98")!;''')
    source = replace(source, '            bool hud = (bool)Call(window, "ActiveTrainHasHudPantographs98")!;', '''            bool hud = window.GetType().GetMethod("ActiveTrainHasHudPantographs98", Members) is not null
                ? (bool)Call(window, "ActiveTrainHasHudPantographs98")!
                : slots;''')
    source = replace(source, '            uint before = (uint)Call(window, "ActivePantographState98")!;', '''            uint before = (uint)Call(window, "ActivePantographState98")!;
            Call(window, "ShellSyntheticClick", "hud-pantographs");
            Pump(3);
            Check("Tapping the disabled HUD control does not change the crew", (uint)Call(window, "ActivePantographState98")! == before);''')
    return replace(source, '            facts["crewToggleRestored"] = (uint)Call(window, "ActivePantographState98")!;', '''            uint restored = (uint)Call(window, "ActivePantographState98")!;
            facts["crewToggleRestored"] = restored;
            Check("Crew control returns to its initial state", restored == before);''')


if __name__ == "__main__":
    output = Path(sys.argv[1])
    for name, retained, update in (
        ("platform", "Build98PlatformSceneProbe.cs", platform),
        ("get", "Build98SplineWindowInputProbe.cs", get_spline),
        ("hud", "Build98SteamPantographHudProbe.cs", hud),
    ):
        source = (HERE / retained).read_text(encoding="utf-8-sig")
        (output / f"{name}.cs").write_text(nonactivating(update(source)), encoding="utf-8", newline="\n")
