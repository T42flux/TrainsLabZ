namespace TrainzLab.Engine;

/// <summary>Optional diagnostic times; never an input to physics or scheduling.</summary>
public struct NativeFrameTimings83
{
    public double Validation,Prepare,Movement,AfterMovement,ManagerMain,ManagerPost,Retire,Publish;
    public double VehicleAnimation,CabVisuals,PublicationOwners,SignalOwners;
    public double Channels,Nearby,Events,Power,Limits,Controls,Spatial;
    /// <summary>Breakdown of Limits: the two directed limit-scan passes and the contact
    /// produce/publish stages. Limits minus these two is the member flag resets.</summary>
    public double LimitScan,LimitContacts,LimitFlags;
    public void Add(NativeFrameTimings83 t)
    {
        Validation+=t.Validation;Prepare+=t.Prepare;Movement+=t.Movement;
        AfterMovement+=t.AfterMovement;ManagerMain+=t.ManagerMain;ManagerPost+=t.ManagerPost;
        Retire+=t.Retire;Publish+=t.Publish;
        VehicleAnimation+=t.VehicleAnimation;CabVisuals+=t.CabVisuals;PublicationOwners+=t.PublicationOwners;SignalOwners+=t.SignalOwners;
        Channels+=t.Channels;Nearby+=t.Nearby;Events+=t.Events;Power+=t.Power;Limits+=t.Limits;Controls+=t.Controls;Spatial+=t.Spatial;
        LimitScan+=t.LimitScan;LimitContacts+=t.LimitContacts;LimitFlags+=t.LimitFlags;
    }
    public object PerFrame(int frames)=>new{validationMs=Validation/frames,prepareMs=Prepare/frames,
        movementMs=Movement/frames,afterMovementMs=AfterMovement/frames,managerMainMs=ManagerMain/frames,
        managerPostMs=ManagerPost/frames,retireMs=Retire/frames,publishMs=Publish/frames,
        vehicleAnimationMs=VehicleAnimation/frames,cabVisualsMs=CabVisuals/frames,publicationOwnersMs=PublicationOwners/frames,signalOwnersMs=SignalOwners/frames,
        channelsMs=Channels/frames,nearbyMs=Nearby/frames,eventsMs=Events/frames,powerMs=Power/frames,limitsMs=Limits/frames,controlsMs=Controls/frames,spatialMs=Spatial/frames,
        limitScanMs=LimitScan/frames,limitContactsMs=LimitContacts/frames,limitFlagsMs=LimitFlags/frames};
}
