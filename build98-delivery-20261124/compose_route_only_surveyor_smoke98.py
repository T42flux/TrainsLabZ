"""Add route-only editor source selection checks to the existing Windows smoke."""

import argparse
from pathlib import Path


ANCHOR = '        check("Game starts in Main Menu", State() == "MainMenu", null);'
CHECKS = '''
        var storedSessions = (List<ShellSession>)Get(window, "_shellSessions")!;
        var storedSelection = Get(window, "_browserSession");
        try
        {
            var routeOnly = new ShellSession
            {
                RouteId = "usa-city-and-country", Name = "Free Drive", Id = "route-only-fixture",
                State = "playable", Kind = "native-route-quickdrive", RouteQuickDrive115 = true
            };
            Set(window, "_shellSessions", new List<ShellSession> { routeOnly });
            Set(window, "_browserSession", routeOnly);
            var editorSource = Call(window, "SurveyorBrowserSession90", true) as ShellSession;
            check("Edit Route selects the installed and pinned fresh USA profile for a route-only row",
                editorSource is { AuthoredProfileId: "fresh-session-usa-city-and-country", RouteQuickDrive115: false } &&
                Call(window, "CanOpenSurveyor90", true) is true, editorSource?.SourceIdentity);
            check("Edit Session still resolves the selected session instead of silently switching to the fresh profile",
                ReferenceEquals(Call(window, "SurveyorBrowserSession90", false), routeOnly), null);
            var unavailable = new ShellSession
            {
                RouteId = "new-route", Name = "Free Drive", Id = "no-fresh-package-fixture",
                State = "playable", Kind = "native-route-quickdrive", RouteQuickDrive115 = true
            };
            Set(window, "_shellSessions", new List<ShellSession> { unavailable });
            check("A route with no fresh descriptor keeps its current source selection",
                ReferenceEquals(Call(window, "SurveyorBrowserSession90", true), unavailable), null);
        }
        finally
        {
            Set(window, "_shellSessions", storedSessions);
            Set(window, "_browserSession", storedSelection!);
        }'''


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    text = args.source.read_text(encoding="utf-8-sig")
    if text.count(ANCHOR) != 1:
        raise ValueError("The existing Surveyor smoke entry changed")
    text = text.replace(ANCHOR, ANCHOR + CHECKS)
    frames = (
        ('        check("Surveyor prepares a save for the new route"', 8, "surveyor"),
        ('            const string interior = "44700:55422";', 12, "northbay-driver"),
        ('            const string interior = "523:55901";', 12, "highland-driver"),
    )
    for anchor, spaces, capture in frames:
        if text.count(anchor) != 1:
            raise ValueError(f"The {capture} frame capture location changed")
        indent = " " * spaces
        hook = (f'{indent}if (Environment.GetEnvironmentVariable("B98_CAPTURE_ROUTE_FRAMES") == "1")\n'
                f'{indent}    Call(window, "SaveScreenshot", Path.Combine(output, "{capture}.png"));\n')
        text = text.replace(anchor, hook + anchor)
    with args.output.open("x", encoding="utf-8", newline="\n") as stream:
        stream.write(text)


if __name__ == "__main__":
    main()
