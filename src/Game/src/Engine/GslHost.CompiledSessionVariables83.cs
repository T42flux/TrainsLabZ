using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record SourceDisplayedVariable83(string DisplayName,string VariableName,string Value);

public sealed partial class GslHost
{
    private List<(string DisplayName,string VariableName)> directDisplayedVariables83=[];
    public IReadOnlyList<SourceDisplayedVariable83> DirectDisplayedVariables83=>directDisplayedVariables83.Select(row=>
    {
        object? value=null;
        if(CurrentSession is{}profile&&compiledSessions83 is{}runtime&&runtime.Sessions.TryGetValue(profile.Id,out var session))
            value=session.Statics.GetValueOrDefault("variable:"+row.VariableName);
        return new SourceDisplayedVariable83(row.DisplayName,row.VariableName,Convert.ToString(value,System.Globalization.CultureInfo.InvariantCulture)??"0");
    }).ToArray();
    public string DirectDisplayedVariableHtml83=>"<table width='100%'>"+string.Concat(DirectDisplayedVariables83.Select((row,index)=>
        "<tr><td align=right><font color=#00FF00><b>"+row.DisplayName+":</b></font></td>"+
        "<td><nowrap><font color=#00FF00><b><trainz-text id='var"+index+"' text='"+row.Value+"'></trainz-text></b></font></nowrap></td></tr>"))+"</table>";

    public void SetCompiledSessionString83(string sessionId,int ruleIndex,string key,string value)
    {
        if(compiledSessions83 is not{}runtime||!runtime.Sessions.TryGetValue(sessionId,out var session)||session.Entry.Rule(ruleIndex)is null)
            throw new InvalidDataException("Session string has no actual authored rule receiver.");
        session.Statics["session-string:"+ruleIndex+":"+key]=value;
    }
    public string GetCompiledSessionString83(string sessionId,int ruleIndex,string key)=>
        compiledSessions83 is{}runtime&&runtime.Sessions.TryGetValue(sessionId,out var session)&&
        session.Statics.TryGetValue("session-string:"+ruleIndex+":"+key,out var value)?value as string??"":"";

    private CompiledSessionEffectResult83 ApplyCompiledShowVariable83(CompiledSessionEffectRequest83 request)
    {
        string name=ShowVariableRule98.Name(request.Properties);
        if(ShowVariableRule98.Visible(request.Properties))
        {
            string localized=GetCompiledSessionString83(request.SessionId,request.RuleIndex,"display-name");
            if(localized.Length==0&&compiledSessions83?.Sessions.TryGetValue(request.SessionId,out var session)==true)
            {
                var rule=session.Entry.Rule(request.RuleIndex);
                localized=rule?.SessionDisplayLabel98??ShowVariableRule98.OriginalLabel(session.Entry.SessionId,rule?.RecordId)??"";
            }
            string label=ShowVariableRule98.Label(request.Properties,localized);
            // Source ScriptHUD.AddVariable appends; it does not deduplicate names.
            directDisplayedVariables83.Add((label,name));
        }
        else {int index=directDisplayedVariables83.FindIndex(row=>row.VariableName==name);if(index>=0)directDisplayedVariables83.RemoveAt(index);}
        compiledSessionsBaseCalls83++;return new(true);
    }
}
