#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void CreateBlankRoute96(string name, string session, string region, string scale, string units)
        => CreateBlankRoute97f1(name, session, region, scale, units); // build97-fix1: real blank route
}
#endif
