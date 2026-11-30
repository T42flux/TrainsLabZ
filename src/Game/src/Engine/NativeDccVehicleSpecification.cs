namespace TrainzLab.Engine;

/// <summary>TrainCarSpec's config-loaded +0x2cc byte. The complete original
/// loader at 0x5c98d8 reads integer "engine" with default -1 and stores zero
/// only for exactly one (0x5ca61c..0x5ca628). The wrapper getter at 0x51e59c
/// returns the whole byte; consumers decide whether it is nonzero. This does
/// not model the specification's resource/pointer lifecycle.</summary>
public static class NativeDccVehicleSpecification
{
    public static byte DisabledFromEngineTag(int engineTag) => engineTag == 1 ? (byte)0 : (byte)1;
    public static uint Query(byte disabledByte) => disabledByte;
}
