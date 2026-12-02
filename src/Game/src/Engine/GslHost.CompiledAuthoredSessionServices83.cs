using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    public Func<CompiledSessionEffectRequest83, CompiledSessionEffectResult83>? CompiledSessionEffectSink83 { get; set; }
    public Func<CompiledSessionConditionRequest83, bool?>? CompiledSessionConditionSink83 { get; set; }
    public Func<float, float, float>? CompiledSessionRandomRange83 { get; set; }
    internal Func<int, int, int>? CompiledSessionRandomInteger98 { get; set; }
    public Func<string, string?>? CompiledSessionCheckpointSink83 { get; set; }

    private CompiledSessionEffectResult83 ApplyCompiledSessionEffect83(CompiledSessionEffectRequest83 request)
    {
        try
        {
            JsonElement properties = request.Properties;
            if (request.ClassName == MapViewTransitionRule98.Class) return ApplyMapViewTransition98(properties);
            if (request.Kind == CompiledSessionEffectKind83.Navigation) return ApplyNavigationRule98(request);
            if (request.Kind == CompiledSessionEffectKind83.Objectives) return ApplyObjectiveRule98(request);
            if (request.Kind == CompiledSessionEffectKind83.WorldMode)
                return ApplySessionModeRule98(request);
            if(request.ClassName==DeveloperRules98.InspectorClass)return OpenTrainInspector98();
            if(request.ClassName==MultiplayerRule98.Class)return ApplyMobileMultiplayerRule98();
            if(request.ClassName is LegacyHtmlRule98.Class or LegacyHtmlRule98.VideoClass)return BeginLegacyHtml98(request);
            if(request.ClassName=="tlhdRule")return BeginDirectTimedBrowser83(request);
            if(request.ClassName=="TutorialComplete")return ApplyDirectTutorialComplete83(request);
            if(request.ClassName=="ShowVariableRule")return ApplyCompiledShowVariable83(request);
            if (request.Kind == CompiledSessionEffectKind83.TimeRate)
            {
                double hour = CompiledSessionProperties83.Number(properties, "timeraterule.hour", 10);
                double minutes = CompiledSessionProperties83.Number(properties, "timeraterule.mins");
                int rate = checked((int)CompiledSessionProperties83.Number(properties, "timeraterule.rate"));
                var setter = NativeWorldService ?? throw new InvalidOperationException("No authoritative world setter is bound.");
                double fraction = (hour * 60 + minutes) / 1440 - .5;
                fraction -= Math.Floor(fraction);
                float value = request.SourceProgramSha25698 == HighlandAuthoredRules98.TimeSha
                    ? HighlandAuthoredRules98.TimeFraction(checked((int)hour), checked((int)minutes))
                    : (float)fraction;
                setter("world-time", JsonSerializer.SerializeToElement(new { value }));
                setter("world-time-rate", JsonSerializer.SerializeToElement(new { index = rate > 0 ? rate - 1 : rate }));
                compiledSessionsBaseCalls83++;
                return new(true);
            }
            if (request.Kind == CompiledSessionEffectKind83.Weather)
            {
                int kind = checked((int)CompiledSessionProperties83.Number(properties, "weatherrule.type"));
                int mode = checked((int)CompiledSessionProperties83.Number(properties, "weatherrule.changeability"));
                (NativeWorldService ?? throw new InvalidOperationException("No authoritative world setter is bound."))(
                    "world-weather", JsonSerializer.SerializeToElement(new { kind, mode }));
                compiledSessionsBaseCalls83++;
                return new(true);
            }
            if (request.ClassName == PowerStationRule98.Class) return BeginPowerStationRule98(request);
            if (request.ClassName == TimetableRule98.Class) return BeginTimetableRule98(request);
            if (request.ClassName == DriverCommandRules98.FilterClass) return ApplyDriverCommandFilter98(request);
            if(request.Kind is CompiledSessionEffectKind83.Drivers or CompiledSessionEffectKind83.Commands or CompiledSessionEffectKind83.ConsistData)
                return ApplyCompiledSessionDomain83(request);
            if(request.ClassName is "DisplayHTMLPages" or "SetHTMLPagesRule" or "MessagePopupRule")
                return ApplyDirectAuthoredBrowser83(request);
            if(request.Kind is CompiledSessionEffectKind83.Junctions or CompiledSessionEffectKind83.Signals or CompiledSessionEffectKind83.TrainControl or CompiledSessionEffectKind83.Physics or CompiledSessionEffectKind83.Cleanup)
                return ApplyCompiledSessionNativeEffect83(request);
            var result = CompiledSessionEffectSink83?.Invoke(request)
                ?? new(false, Error: "No typed effect owner for " + request.ClassName + "::" + request.MethodSignature);
            if (result.Applied) compiledSessionsBaseCalls83++;
            return result;
        }
        catch (Exception error) when (error is InvalidDataException or InvalidOperationException or ArgumentException or OverflowException)
        {
            return new(false, Error: error.Message);
        }
    }
}
