namespace TrainzLab.Engine
{
    using System;

    public sealed class LegacyR4Dispatch84
    {
        private readonly Func<LegacyVmV2Transaction83.Prepared83> prepare;
        private readonly Action<string> report;
        private bool attempted,published;
        public LegacyR4Dispatch84(Func<LegacyVmV2Transaction83.Prepared83> actualPrepare,Action<string> actualReport)
        {prepare=actualPrepare??throw new ArgumentNullException(nameof(actualPrepare));report=actualReport??throw new ArgumentNullException(nameof(actualReport));}
        public bool TryCommit(out string error)
        {
            error="";
            if(attempted){error="Actual legacy candidate was already attempted; reprepare all owners.";return false;}
            attempted=true;
            try
            {
                using var transaction=prepare();var result=transaction.Commit();published=result.Published;
                if(result.RetirementFailures.Count!=0)
                {
                    error="Legacy candidate published; old-owner retirement failures: "+string.Join("; ",result.RetirementFailures);
                    report(error);
                }
                return published;
            }
            catch(Exception failure)
            {
                error=failure.ToString();
                // A retirement/report/disposal failure after publication cannot
                // masquerade as an unpublished candidate and provoke a replay.
                return published;
            }
        }
    }
}
