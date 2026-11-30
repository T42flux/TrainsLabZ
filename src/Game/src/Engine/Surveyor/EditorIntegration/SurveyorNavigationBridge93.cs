using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Adapter to the gameplay-owned contract; positions are editing aids,
/// never manufactured route-object identities or objective completion latches.</summary>
public static class SurveyorNavigationBridge93
{
    public static string ObjectiveKey(string runtimeSessionId,int actualRuleIndex)
    {
        if(string.IsNullOrWhiteSpace(runtimeSessionId)||actualRuleIndex<0)throw new ArgumentException("An admitted session and rule index are required.");
        return "session:"+runtimeSessionId+":rule:"+actualRuleIndex.ToString(CultureInfo.InvariantCulture);
    }
    public static SessionNavigationDocument93 Project(SurveyorAuthoringDocument93 document,
        IReadOnlySet<string>? actualCanonicalTargetKeys=null)
    {
        var graph=document.RuleGraph??throw new InvalidOperationException("Bind the selected session's admitted compiled rule metadata before authoring navigation.");
        SurveyorRuleStructure93.Validate(graph,document.Rules);
        var points=new List<SessionNavigationPoint93>();
        var allPoints=new List<SessionNavigationPoint93>();
        foreach(var marker in document.Markers)
        {
            var node=graph.Nodes.SingleOrDefault(n=>n.SourceKey==marker.RuleId)??throw new InvalidDataException("Marker rule has no admitted continuation binding.");
            string objective=ObjectiveKey(graph.RuntimeSessionId,node.RuntimeIndex);
            if(marker.ObjectiveId!=objective)throw new InvalidDataException("Marker objective does not match its selected rule continuation.");
            if(marker.CompletionAssociation!=objective)throw new InvalidDataException("Completion must use the same actual restored rule state, not a second authoring latch.");
            if(actualCanonicalTargetKeys is not null&&!actualCanonicalTargetKeys.Contains(marker.TargetEntityId))throw new InvalidDataException("Navigation target is absent from the current canonical object/vehicle ledger.");
            // Validate disabled definitions too. Disabling cannot hide a malformed
            // identity in a persisted session and later enable it without checking.
            var point=new SessionNavigationPoint93(marker.Id,objective,marker.TargetEntityId,Icon(marker.Icon));
            allPoints.Add(point);
            var single=new SessionNavigationDocument93(1,graph.RuntimeRouteId,graph.RuntimeSessionId,new[]{point});single.Validate(graph.RuntimeRouteId,graph.RuntimeSessionId);
            if(marker.Enabled)points.Add(point);
        }
        SessionNavigation93.Validate(allPoints);
        var result=new SessionNavigationDocument93(1,graph.RuntimeRouteId,graph.RuntimeSessionId,points.ToArray());result.Validate(graph.RuntimeRouteId,graph.RuntimeSessionId);return result;
    }
    // Explicit exhaustive mapping: no dependency on two independently declared
    // enum numeric layouts silently staying in step.
    private static SessionNavigationIcon93 Icon(SurveyorNavigationIcon93 value)=>value switch
    {
        SurveyorNavigationIcon93.Forward=>SessionNavigationIcon93.Forward,
        SurveyorNavigationIcon93.Left=>SessionNavigationIcon93.Left,
        SurveyorNavigationIcon93.Right=>SessionNavigationIcon93.Right,
        SurveyorNavigationIcon93.Stop=>SessionNavigationIcon93.Stop,
        SurveyorNavigationIcon93.Turnaround=>SessionNavigationIcon93.Turnaround,
        SurveyorNavigationIcon93.Load=>SessionNavigationIcon93.Load,
        SurveyorNavigationIcon93.Unload=>SessionNavigationIcon93.Unload,
        SurveyorNavigationIcon93.Couple=>SessionNavigationIcon93.Couple,
        SurveyorNavigationIcon93.Decouple=>SessionNavigationIcon93.Decouple,
        _=>throw new InvalidDataException("Unknown original navigation icon.")
    };
}
