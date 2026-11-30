#if TRAINZLAB_PLAYER
namespace TrainzLab.Runtime.Core;

public static class PlayerEntryPoint
{
    public static int Main(string[] args)
    {
        try
        {
            PlayerLaunchPolicy.Validate(args,Environment.GetEnvironmentVariable("TRAINZLAB_GAMEPLAY_BACKEND"));
            return global::TrainzLab.Program.Main(args);
        }
        catch(Exception error)
        {
            Console.Error.WriteLine(error.Message);return 2;
        }
    }
}
#endif
