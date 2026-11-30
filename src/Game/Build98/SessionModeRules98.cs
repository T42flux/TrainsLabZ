using System.Text.Json;

namespace TrainzLab.Engine;

internal static class SessionModeRules98
{
    internal const string ControlClass = "ControlTypeRule";
    internal const string RealismClass = "RealismRule";
    internal const string ControlAsset = "-16:2030:0";
    internal const string RealismAsset = "-3:10150:0";
    internal const string ControlField = "controltyperule.controlmethod";
    internal const string RealismField = "realismrule.type";

    internal static int NextControl(int stored) => unchecked(stored + 1) % 3;
    internal static int RealismSelection(int index) => index is >= 0 and <= 2 ? index : 0;

    internal static JsonElement Fresh(string field, int value) => JsonSerializer.SerializeToElement(
        new Dictionary<string, int[]> { ["scenariobehavior.stateflags"] = [1], [field] = [value] });
}

public sealed partial class TrainSim
{
    // Original 0x411810 calls 0x1419c0 with requester zero and allowUnrestricted.
    internal bool SetWorldDerailLevel98(int level)
    {
        if (_worldPermission.Active != 0 && _worldPermission.Unrestricted == 0)
            return false;
        WorldSettings.DerailLevel = level;
        return true;
    }
}

public sealed partial class GslHost
{
    private const string ControlQuery98 = """
        <html><body><h2>Choose train controls</h2>
        <p><a href="live://DCC">DCC mode</a> — Drive with the speed dial.</p>
        <p><a href="live://Cabin">Cab mode</a> — Use the locomotive's cab controls.</p>
        </body></html>
        """;

    private static string ControlModeCheckpoint98(string session, int rule) => "control-type:" + session + ":" + rule;

    private CompiledSessionEffectResult83 ApplySessionModeRule98(CompiledSessionEffectRequest83 request)
    {
        if (request.ClassName == HelperIconScaleRule98.Class)
        {
            var setter = NativeWorldService ?? throw new InvalidOperationException("No helper icon size owner.");
            setter("world-helper-scale",JsonSerializer.SerializeToElement(new { scale=HelperIconScaleRule98.Percent(request.Properties)/100f }));
        }
        else if (request.ClassName == SessionModeRules98.RealismClass)
            SetDerailLevel98(checked((int)CompiledSessionProperties83.Number(request.Properties, SessionModeRules98.RealismField)));
        else
        {
            int mode = checked((int)CompiledSessionProperties83.Number(request.Properties, SessionModeRules98.ControlField, 2));
            if (mode is not (0 or 1))
            {
                string checkpoint = ControlModeCheckpoint98(request.SessionId, request.RuleIndex);
                if (!directBrowsers83.Values.Any(row => row.View.Visible && row.Checkpoint == checkpoint))
                {
                    int width = Math.Min(400, _driverTickerDisplay83[0]);
                    int height = Math.Min(180, _driverTickerDisplay83[1]);
                    int x = (_driverTickerDisplay83[0] - width) / 2, y = (_driverTickerDisplay83[1] - height) / 2;
                    OpenDirectSessionBrowser83("-16:2030", "query.html", ControlQuery98, [x, y, x + width, y + height],
                        0, [0, 0], scrollEnabled: false, checkpoint: checkpoint, owner: SessionModeRules98.ControlClass);
                }
                return new(true, AwaitCheckpoint: checkpoint);
            }
            SetSessionControls98(dcc: mode == 1);
        }
        compiledSessionsBaseCalls83++;
        return new(true);
    }

    private void SetSessionControls98(bool dcc)
    {
        var setter = NativeWorldService ?? throw new InvalidOperationException("No current source world setter.");
        setter("world-dcc", JsonSerializer.SerializeToElement(new { enabled = dcc }));
        SetDerailLevel98(dcc ? 0 : 2);
    }

    private void SetDerailLevel98(int level)
        => (NativeWorldService ?? throw new InvalidOperationException("No current source world setter."))(
            "world-derail", JsonSerializer.SerializeToElement(new { level }));

    private void CompleteControlMode98(int browser, bool dcc, bool useDefault)
    {
        if (useDefault)
            WindowInProcess83("driver-notify83", ArgumentsInProcess83(new { text = "Defaulting to DCC mode for user train." }));
        SetSessionControls98(dcc);
        CloseDirectBrowser83(browser);
    }

    private void RetireControlMode98(string session, int rule)
    {
        string checkpoint = ControlModeCheckpoint98(session, rule);
        foreach (var row in directBrowsers83.Values.Where(row => row.View.Visible && row.Checkpoint == checkpoint).ToArray())
            ChangeDirectBrowser83(row.View.Id, view => view with { Visible = false });
    }

    private void ValidateControlModeBrowser98(SourceSessionBrowser83 view, string? checkpoint)
    {
        if (view.Asset != "-16:2030" || view.File != "query.html" || view.Html != ControlQuery98 ||
            view.ScrollEnabled || !view.CloseEnabled || view.Buttons.Any(button => button != 0) ||
            compiledSessions83?.Catalog.Sessions.Any(session => session.Rules.Any(rule =>
                rule.ScriptClass == SessionModeRules98.ControlClass &&
                checkpoint == ControlModeCheckpoint98(session.SessionId, rule.RuleIndex))) != true)
            throw new InvalidDataException("Saved control selection has no matching authored rule and page.");
    }
}
