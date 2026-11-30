namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void SoundHudHorn83()
    {
        if(_sim is not{}world)return;
        if(_gslHost is{IsInProcess83:true}host)
        {
            var car=ActiveUiMembers().FirstOrDefault();
            if(car is null)return;
            uint identity=world.NativeManagerIdentityOf(car);
            host.SoundHornInProcess83(identity);
            if(world.SourcePostedRouter?.Post(identity,identity,"Train","NotifyHorn")!=true)
                throw new InvalidOperationException("Original HUD horn notification has no live Train receiver.");
            _sessionDirty=true;
        }
        else if(ActiveShellTrain()is{}train)HornBlast(train,1);
    }
}
