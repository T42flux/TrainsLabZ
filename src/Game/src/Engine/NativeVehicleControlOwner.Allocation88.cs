namespace TrainzLab.Engine;

public sealed partial class NativeVehicleControlOwner
{
    private readonly Stack<UpdateCall> _updateCalls=[];
    private Func<NativeVehicleControlOwner>? _selfQuery;
    private Func<NativeVehicleControlOwner> SelfQuery()=>_selfQuery??=ReadSelf;
    private NativeVehicleControlOwner ReadSelf()=>this;

    // The dispatcher and both secondary publishers consume every delegate
    // synchronously. A call owns its argument slots until Run returns/throws.
    private sealed class UpdateCall
    {
        private readonly NativeVehicleControlOwner owner;
        private NativeEngineControlTick.Services services=null!;
        private Func<NativeVehicleSecondaryControl.Body?> body=null!;
        private Func<double> divisor=null!;
        private Action<uint,float> publication=null!;
        private Action<string,NativeVehicleControlOwner,NativeVehicleControlOwner?>? dispatch;
        private NativeSteamControlOwner? secondarySteam;
        private readonly Func<NativeVehicleControlOwner> controls;
        private readonly Action<NativeVehicleControlOwner,float> tick;
        private readonly Func<Func<NativeVehicleControlOwner>?> front,rear;
        private readonly Func<byte> frontConnected,rearConnected,flags;
        private readonly Action<NativeVehicleControlOwner,float,NativeVehicleControlOwner> peer;
        private readonly Action<NativeVehicleControlOwner,NativeVehicleControlOwner,float> secondary;
        private readonly Func<NativeVehicleControlOwner,NativeVehicleSecondaryControl.Body?> readBody;
        private readonly Func<NativeVehicleControlOwner,double> readDivisor;
        private readonly Action<NativeVehicleControlOwner,uint,float> receiveSecondary;
        private readonly Action<uint,float> publish;
        private readonly Action<byte> lowValve,highValve;

        public UpdateCall(NativeVehicleControlOwner owner)
        {
            this.owner=owner;controls=owner.SelfQuery();tick=Tick;
            front=Front;rear=Rear;frontConnected=FrontConnected;rearConnected=RearConnected;
            flags=Flags;peer=Peer;secondary=Secondary;readBody=ReadBody;
            readDivisor=ReadDivisor;receiveSecondary=ReceiveSecondary;
            publish=Publish;lowValve=LowValve;highValve=HighValve;
        }
        public void Bind(NativeEngineControlTick.Services services,
            Func<NativeVehicleSecondaryControl.Body?> body,Func<double> divisor,
            Action<uint,float> publication,
            Action<string,NativeVehicleControlOwner,NativeVehicleControlOwner?>? dispatch)
        {this.services=services;this.body=body;this.divisor=divisor;this.publication=publication;this.dispatch=dispatch;}
        public void Run(float dt)=>NativeVehicleControlDispatch.Update<NativeVehicleControlOwner,NativeVehicleControlOwner>(
            dt,controls,tick,front,frontConnected,rear,rearConnected,peer,flags,controls,secondary);
        public void Clear()
        {services=null!;body=null!;divisor=null!;publication=null!;dispatch=null;secondarySteam=null;}
        private void Tick(NativeVehicleControlOwner current,float dt)
        {
            dispatch?.Invoke("0x8970f0",current,null);current.Tick.Update(dt,services);
            if(current.Steam is {} steam){dispatch?.Invoke("0x882690-post-base",current,null);steam.UpdateAfterBase(dt,services);}
        }
        // The returned peer delegate is bound to that exact peer, not a mutable
        // slot: a hose-byte callback may change the live link before invocation.
        private Func<NativeVehicleControlOwner>? Front()=>owner.Front?.SelfQuery();
        private Func<NativeVehicleControlOwner>? Rear()=>owner.Rear?.SelfQuery();
        private byte FrontConnected()=>owner.FrontConnected;
        private byte RearConnected()=>owner.RearConnected;
        private byte Flags()=>owner.AnimationModel?.Activation.Flags??owner.Flags;
        private void Peer(NativeVehicleControlOwner current,float dt,NativeVehicleControlOwner other)
        {dispatch?.Invoke("0x8965a4",current,other);current.Exchange(other,dt);}
        private void Publish(uint mode,float value)
        {
            publication(mode,value);
            owner.AnimationModel?.PublishControls(owner.SharedControls?.Mode??1,
                BitConverter.UInt32BitsToSingle(mode),value);
        }
        private NativeVehicleSecondaryControl.Body? ReadBody(NativeVehicleControlOwner _)=>body();
        private double ReadDivisor(NativeVehicleControlOwner _)=>divisor();
        private void ReceiveSecondary(NativeVehicleControlOwner _,uint mode,float value)=>Publish(mode,value);
        private void LowValve(byte value)=>secondarySteam!.SafetySound?.Low(value);
        private void HighValve(byte value)=>secondarySteam!.SafetySound?.High(value);
        private void Secondary(NativeVehicleControlOwner current,NativeVehicleControlOwner header,float dt)
        {
            if(header.Steam is {} steam)
            {
                secondarySteam=steam;dispatch?.Invoke("0x883450",header,null);
                NativeSteamSecondaryControl.Publish(steam,body(),
                    owner.SecondaryPhysicalMass?.Invoke()??throw new InvalidOperationException("Steam secondary physical mass is absent."),
                    publish,lowValve,highValve);
                return;
            }
            dispatch?.Invoke("0x896188",header,null);
            NativeVehicleSecondaryControl.Publish(header,readBody,readDivisor,receiveSecondary);
        }
    }
}
