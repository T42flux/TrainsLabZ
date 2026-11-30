namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool DriverToolsButtonVisible83=>_gslHost is not{SystemMenuManaged83:true}||_gslHost.SystemMenu83 is not null;
    private string SourceDriverToolsSprite83=>_gslHost?.SystemMenu83?.Icon switch
    {
        "447264:1120:0"=>"hud_source_kuid_447264_1120_icon.png",
        _=>"hud_source_kuid_447264_1104_icon.png"
    };
    // Existing desktop message history/unread/ack/blink remains its own reached
    // consumer. The source Library currently supplies the base registration;
    // forwarding arbitrary GS message events is not implied by this DTO.
}
