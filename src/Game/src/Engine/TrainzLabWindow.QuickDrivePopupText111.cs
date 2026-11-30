namespace TrainzLab.Engine;
public sealed partial class TrainzLabWindow
{
    // Exact English string-table bytes from CRC-checked Simulator Base1184.
    private static readonly IReadOnlyDictionary<string,string> QuickDriveHelpText111=new Dictionary<string,string>(StringComparer.Ordinal)
    {
        ["helppopup-on-close-main-browser-1"]="You have closed the quickdrive window.",
        ["helppopup-on-close-main-browser-2"]="The quickdrive window can be re-opened at any time. To do so first open the 'User Rules Menu' using its menu-bar icon.<br>This menu lists actions for 3rd party rules and may change between driver sessions.",
        ["helppopup-on-close-main-browser-3"]="Next, select the 'Quickdrive' option from the menu and the window will open.",
        ["helppopup-howto-placetrain-welcome"]="Welcome to Quickdrive.<br><br>Quickdrive is a Trainz session rule that allows you to alter the game world while you play. This includes actions such as changing the weather, time and even placing new trains.",
        ["helppopup-howto-placetrain-notrains"]="The route you have opened doesn't seem to have any trains on it, this quick guide will assist you in placing one.",
        ["helppopup-howto-placetrain-derailed"]="Your train has derailed.<br><br>This can be caused by crossing a junction from the wrong direction, rounding a corner too fast, running off the end of the track, or colliding with something.<br><br>You can use the Quickdrive rule to place a new train and continue driving.",
        ["helppopup-howto-placetrain-common-1"]="When you're ready click/tap the arrow in the bottom right corner. If you already know how to use Quickdrive select the 'Don't show this tip again' and close the window.",
        ["helppopup-howto-placetrain-open-qd"]="First, open the Quickdrive browser by choosing 'Quickdrive' from the user rules menu.",
        ["helppopup-howto-placetrain-directions"]="Select the 'New Train' tab from the left hand panel of the Quickdrive window to display the list of available trains. Select the desired train from the list and the Quickdrive main window will be replaced by the consist placement window.<br><br>Find a section of track in the 3D world and click/tap on it to place the train there.<br><br>The operation may fail if there isn't enough space to place the train. Don't worry, just try again in a different location.<br><br>Once you've placed the train you can use the consist placement window to reverse it's facing, delete it, or place another one. When you're done, simply close the consist placement window.",
    };
}
