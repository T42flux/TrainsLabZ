namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private NativeDriverMessageText? _worldMessageText;
    private void ProcessWorldDriverMessages()
    {
        if(_sim is null)return;
        var owner=_sim.DriverMessageEvents;
        if(owner.ReadyCount==0)return;
        _worldMessageText??=NativeDriverMessageText.Load(_options.AssetsDir);
        while(owner.TryTakeReady(out var entry))
        {
            string text=_worldMessageText.Format(entry!);
            owner.History.Append(text);NotifySourceDriverHistory83();
            PlayerMessage(text,recordHistory:false);
        }
    }
}
