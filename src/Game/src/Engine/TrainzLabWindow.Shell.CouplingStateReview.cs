namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildCouplingStateReviewScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new ShellStep{Name=name,Run=run,Done=done,MaxFrames=max});
        Step("load coupling lifecycle world",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for coupling lifecycle world",null,()=>_shellState==ShellStateKind.Driver,4800);
        Step("pause for coupling lifecycle save",()=>PauseShell("coupling-state-review"));
        foreach(bool armed in new[]{true,false})
        {
            bool target=armed;
            Step("save and restore contact arming "+target,()=>
            {
                RestoreAutoCoupleArming(target);
                if(!SaveShellSession())throw new InvalidOperationException(_shellMessage);
                var doc=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
                RecordShellCheck("save retains explicit contact arming "+target,
                    doc.Ui.AutoCoupleArmed==target,null);
                RestoreAutoCoupleArming(!target);LoadShellSession();
                RecordShellCheck("ordinary restore binds contact arming to the restored world "+target,
                    _shellMessage.StartsWith("Session restored")&&AutoCoupleArmed==target,null);
            });
        }
        Step("arming cannot transfer to another selected train",()=>
        {
            RestoreAutoCoupleArming(true);int previous=_consistIndex;
            int other=Enumerable.Range(0,_sim!.Trains.Count).First(i=>i!=previous&&!_sim.Trains[i].Consumed);
            SelectActiveTrain(other);
            RecordShellCheck("changing active train cannot inherit another train's contact arming",
                !AutoCoupleArmed,null);
        });
    }
}
