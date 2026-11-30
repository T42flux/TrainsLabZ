namespace TrainzLab.Engine;

/// <summary>Assembles one car's per-vehicle production-chain record from the owners the game
/// has already produced, refusing anything missing by name.
///
/// Each member maps to a decoded owner:
///  * Source, Channels, Controls, TickServices - constructed from the car's real owners by
///    <see cref="NativeVehicleControlOwnerFactory"/>;
///  * GuardFlag - the member's EngineControls +0x164 stop-request store (decoded guard query
///    0x56883c reads that byte);
///  * AudioSelectionFlag - the actor +0x8d0 audio-admission flag;
///  * StopRequestReceiver - the same +0x164 store's receiver;
///  * FirstMaskReceiver / SecondMaskReceiver - the optional +0xbc0/+0xbc4 owner slots
///    (decoded 0x51fc20; absent on all captured cars);
///  * MemberFlagReceiver - the +0xac0 store's receiver (decoded 0x51d7a0);
///  * SecondaryPublication - the decoded observable contract of 0x51ebe0 (refresh, then the
///    actor's children; the computed value is discarded);
///  * EffortAdmission/Force/SpecificationScale/PriorEffort/Throttle and SecondaryBody/
///    SecondaryDivisor are explicit physics-owner functions, never fabricated here.</summary>
public static class NativeVehicleChainAssembler
{
    public static NativeManagerProductionServices<T>.Vehicle Build<T>(
        T member,
        NativeManagerSourceServices<T>.Vehicle source,
        NativeVehicleChannelPublication channels,
        NativeVehicleControlOwner controls,
        NativeEngineControlTick.Services tickServices,
        NativeVehicleStopRequest stopRequest,
        NativeActorAudioAdmission audio,
        NativeVehicleSpecificationMaskOwners maskOwners,
        NativeVehicleMemberFlag memberFlag,
        NativeActorSecondaryRefresh secondaryRefresh,
        Func<double> effortAdmission,
        Func<double> force,
        Func<float> specificationScale,
        Func<float> priorEffort,
        Func<float> throttle,
        Func<NativeVehicleSecondaryControl.Body?> secondaryBody,
        Func<double> secondaryDivisor) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(member);
        _ = source ?? throw new ArgumentNullException(nameof(source));
        _ = channels ?? throw new ArgumentNullException(nameof(channels));
        _ = controls ?? throw new ArgumentNullException(nameof(controls));
        _ = tickServices ?? throw new ArgumentNullException(nameof(tickServices));
        _ = stopRequest ?? throw new ArgumentNullException(nameof(stopRequest),
            "No stop-request store: the guard flag and stop receiver both read it.");
        _ = audio ?? throw new ArgumentNullException(nameof(audio));
        _ = maskOwners ?? throw new ArgumentNullException(nameof(maskOwners));
        _ = memberFlag ?? throw new ArgumentNullException(nameof(memberFlag));
        _ = secondaryRefresh ?? throw new ArgumentNullException(nameof(secondaryRefresh));
        _ = effortAdmission ?? throw new ArgumentNullException(nameof(effortAdmission));
        _ = force ?? throw new ArgumentNullException(nameof(force));
        _ = specificationScale ?? throw new ArgumentNullException(nameof(specificationScale));
        _ = priorEffort ?? throw new ArgumentNullException(nameof(priorEffort));
        _ = throttle ?? throw new ArgumentNullException(nameof(throttle));
        _ = secondaryBody ?? throw new ArgumentNullException(nameof(secondaryBody));
        _ = secondaryDivisor ?? throw new ArgumentNullException(nameof(secondaryDivisor));
        if (!EqualityComparer<T>.Default.Equals(source.Member, member))
            throw new InvalidDataException(
                "Source owner belongs to another member; the chain record would alias it.");
        return new()
        {
            Source = source,
            Channels = channels,
            Controls = controls,
            TickServices = tickServices,
            GuardFlag = () => stopRequest.Read(),
            AudioSelectionFlag = () => audio.Read(),
            StopRequestReceiver = stopRequest.Receiver,
            EffortAdmission = effortAdmission,
            Force = force,
            SpecificationScale = specificationScale,
            PriorEffort = priorEffort,
            Throttle = throttle,
            FirstMaskReceiver = () => maskOwners.First,
            SecondMaskReceiver = () => maskOwners.Second,
            MemberFlagReceiver = memberFlag.Receiver,
            SecondaryBody = secondaryBody,
            SecondaryDivisor = secondaryDivisor,
            SecondaryPublication = (_, value) => secondaryRefresh.Publish(value),
        };
    }
}
