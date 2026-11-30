namespace TrainzLab.Engine
{
    using System.Text.Json;
    public sealed partial class GslHost
    {
        internal LegacyVmV2Transaction83.Section83? PrepareLegacyInactiveRules84(string original)
        {
            var actual=EnsureCompiledRules();if(actual is null)return null;
            var state=LegacyInactiveRules84.Prepare(original,actual.Programs);
            return new("trainzlab-rules/1",JsonSerializer.SerializeToElement(state,
                new JsonSerializerOptions(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase}),
                "actual old no-running-thread/message boundary; actual installed immutable program identities; NEW generic compiled storage/counters; original paused initialized session rules remain recovered elsewhere");
        }
    }
}
