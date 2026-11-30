namespace TrainzLab.Engine;

/// <summary>build97-fix9 (user, 17 Nov 2026: "in sessions, when the game over comes on and the fade comes on, once it is
/// fully dark, the game goes back to the main menu"). Original EndScenario rule (endscenario.gs, kuid -19:12198):
/// BrowserInterface.SetOverlayColor(0,0,0,1,fadeTime) then World.EndScenario(fadeTime), or with "restart" Sleep(5) and
/// the try-again prompt (OK restarts, Cancel = EndScenario(0)). The black fade advances in real (UI) time, also while
/// the game is paused, but the port timed the return to the menu and the prompt on the world clock, which stops while
/// the world is paused (a game-over is usually paused), so the screen went black and stayed black. Both timers now run
/// on the same real time as the fade (engine frame time capped at 0.2 s, like the overlay).</summary>
public sealed partial class TrainzLabWindow
{
    private double _presentationNow97f9;

    /// <summary>Real-time clock of the session presentation (EndScenario fade, menu return, restart prompt).</summary>
    private double PresentationNow97f9 => _presentationNow97f9;

    /// <summary>Advanced exactly like the black fade overlay (AdvanceSourceScenarioGraphics83: render-frame time capped at
    /// 0.2 s, in Driver or Paused), so the menu comes on the frame the screen is fully dark.</summary>
    private void AdvancePresentationClock97f9(double elapsed)
    {
        if (_shellState is not (ShellStateKind.Driver or ShellStateKind.Paused) || _scene is null) return;
        if (double.IsFinite(elapsed) && elapsed > 0) _presentationNow97f9 += Math.Min(0.2, elapsed);
    }
}
