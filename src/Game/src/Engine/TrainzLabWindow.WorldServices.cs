using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private object ApplyNativeWorldService(string method,JsonElement arguments)
    {
        var sim=_sim??throw new InvalidOperationException("No live world for the original source setter.");
        var settings=sim.WorldSettings;
        switch(method)
        {
            case "world-sound-play":
                return (_worldRawSounds??throw new InvalidOperationException("No current original raw sound owner."))
                    .Play(WorldRawSoundSystem.Parse(arguments));
            case "world-time":
                settings.SetTime(arguments.GetProperty("value").GetSingle());
                // Original environmental phase0 is noon (26a7bc). The compiled
                // TimeRateRule already shifts its authored wall hour by12.
                SetEnvironmentTimeOfDay((double)settings.TimeFraction*24+12,"original World.SetGameTime");
                return new{value=settings.TimeFraction};
            case "world-time-rate":
                int index=arguments.GetProperty("index").GetInt32();
                bool changed=settings.SetRate(index);
                if(changed)_environment.Rate=EnvironmentClock.NativeRate(index);
                return new{changed,index=settings.RateIndex};
            case "world-weather":
                settings.SetWeather(arguments.GetProperty("kind").GetInt32(),arguments.GetProperty("mode").GetInt32());
                return new{kind=settings.WeatherKind,mode=settings.WeatherMode};
            case "world-dcc":
                sim.NativeDriverMode=arguments.GetProperty("enabled").GetBoolean()?(byte)0:(byte)1;
                _quickDriveControlMode=sim.NativeDriverMode;
                return new{enabled=sim.NativeDriverMode==0};
            case "world-helper-scale":
                settings.SetHelperIconScale98(arguments.GetProperty("scale").GetSingle());
                return new { scale=settings.HelperIconScale98 };
            case "world-derail":
                _ = sim.SetWorldDerailLevel98(arguments.GetProperty("level").GetInt32());
                return new{level=settings.DerailLevel};
            default:throw new InvalidDataException("Unknown original world setter: "+method);
        }
    }
}
