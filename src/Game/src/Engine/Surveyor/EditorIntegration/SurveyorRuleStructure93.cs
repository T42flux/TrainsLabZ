using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed record SurveyorRuleNode93(string SourceKey,int RuntimeIndex,int TemplateIndex,int? Parent,int[] Children,bool UserAdded=false,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? GlobalRule98=null);
public sealed record SurveyorRuleGraph93(string RuntimeSessionId,string CatalogueSha256,JsonElement OriginalEntry,SurveyorRuleNode93[] Nodes,string RuntimeRouteId="",int[]? RootOrder=null);
public sealed record SurveyorUserSessionProjection93(byte[] SourceBytes,JsonElement CompiledEntry);

/// <summary>Source-backed tree edits over admitted original compiled descriptors.
/// Existing rule indices remain saved continuation identities. New rules append;
/// suffix-leaf retirement avoids silently renumbering every later saved rule.</summary>
public static class SurveyorRuleStructure93
{
    public static SurveyorRuleGraph93 Admit(byte[] catalogueBytes,byte[] sourceBytes,string runtimeSessionId,SurveyorAuthoringDocument93 authoring)
    {
        if(catalogueBytes.Length>32*1024*1024||sourceBytes.Length>8*1024*1024)throw new InvalidDataException("Bounded rule metadata input exceeded.");
        using var catalogue=JsonDocument.Parse(catalogueBytes);using var source=JsonDocument.Parse(sourceBytes);
        if(catalogue.RootElement.GetProperty("schema").GetString()!="avd-m5-compiled-sessions/1"||!catalogue.RootElement.GetProperty("coverage").GetProperty("ok").GetBoolean())throw new InvalidDataException("Original compiled rule catalogue is not admitted.");
        var entries=catalogue.RootElement.GetProperty("sessions").EnumerateArray().Where(e=>e.GetProperty("sessionId").GetString()==runtimeSessionId).ToArray();
        if(entries.Length!=1)throw new InvalidDataException("Selected runtime session metadata is absent or ambiguous.");var entry=entries[0];
        if(entry.GetProperty("sourceSha256").GetString()!=authoring.SourceSha256||entry.GetProperty("dataSha256").GetString()!=SurveyorAuthoring93.Hash(sourceBytes)||source.RootElement.GetProperty("sourceSha256").GetString()!=authoring.SourceSha256)
            throw new InvalidDataException("Compiled rule metadata differs from the actual selected profile source.");
        var sourceRules=source.RootElement.GetProperty("semantics").GetProperty("rules").EnumerateArray().ToArray();
        var descriptors=entry.GetProperty("rules").EnumerateArray().ToArray();
        if(descriptors.Length!=entry.GetProperty("ruleCount").GetInt32()||descriptors.Length!=sourceRules.Length||descriptors.Length!=authoring.Rules.Length)throw new InvalidDataException("Rule population does not match original source.");
        var programs=catalogue.RootElement.GetProperty("programs").EnumerateArray().ToDictionary(p=>p.GetProperty("programKey").GetString()!,StringComparer.Ordinal);
        var rejected=catalogue.RootElement.TryGetProperty("blockedPrograms",out var blockedPrograms)
            ?blockedPrograms.EnumerateArray().ToDictionary(program=>program.GetProperty("programKey").GetString()!,StringComparer.Ordinal)
            :new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        var nodes=new List<SurveyorRuleNode93>();
        for(int i=0;i<descriptors.Length;i++)
        {
            var rule=descriptors[i];var original=sourceRules[i];var authored=authoring.Rules[i];
            if(rule.GetProperty("ruleIndex").GetInt32()!=i||rule.GetProperty("recordId").GetInt32()!=original.GetProperty("recordId").GetInt32()||authored.SourceRecordId!=original.GetProperty("recordId").GetInt32()||authored.SourceKey!="rules/"+i||authored.SourceOffset!=original.GetProperty("offset").GetInt32())throw new InvalidDataException("Source ordinal, actual record and compiled continuation binding disagree.");
            string scriptClass=rule.GetProperty("scriptClass").GetString()!;
            string? librarySha256=rule.GetProperty("librarySha256").GetString();
            bool hasOriginalLibrary=original.TryGetProperty("compiledLibrary",out var library)&&library.ValueKind==JsonValueKind.Object;
            if(hasOriginalLibrary&&library.GetProperty("sha256").GetString()!=librarySha256)
                throw new InvalidDataException("Original rule library identity differs.");
            if(rule.TryGetProperty("programKey",out var programKey)&&programKey.ValueKind==JsonValueKind.String)
            {
                if(!programs.TryGetValue(programKey.GetString()!,out var program)||
                    program.GetProperty("contentSha256").GetString()!=rule.GetProperty("programSha256").GetString()||
                    program.GetProperty("librarySha256").GetString()!=librarySha256||
                    program.GetProperty("scriptClass").GetString()!=scriptClass)
                    throw new InvalidDataException("Rule has no exact admitted original program/class/library binding.");
                if(program.TryGetProperty("unsupportedCodes",out var unsupported)&&unsupported.GetArrayLength()!=0)
                    throw new NotSupportedException("This original program still has unsupported operations; preserve it instead of advertising an editable new rule class.");
            }
            else if(!hasOriginalLibrary||!CompiledSessionRuntime83.HasDirectNativeRule98(scriptClass,librarySha256)||
                !original.TryGetProperty("scriptClass",out var originalClass)||originalClass.GetString()!=scriptClass||
                !original.TryGetProperty("resolvedScriptAsset",out var originalAsset)||originalAsset.GetString()!=rule.GetProperty("resolvedScriptAsset").GetString()||
                !rule.TryGetProperty("blockedProgramKey",out var rejectedKey)||rejectedKey.GetString() is not { } key||
                !rejected.TryGetValue(key,out var rejectedProgram)||rejectedProgram.GetProperty("scriptClass").GetString()!=scriptClass||
                rejectedProgram.GetProperty("librarySha256").GetString()!=librarySha256||
                rule.GetProperty("refusal").GetString()!="M5-UNSUPPORTED-CONSTRUCT"||
                !rejectedProgram.GetProperty("unsupportedCodes").EnumerateArray().Any(code=>code.GetString()==rule.GetProperty("refusalDetail").GetString()))
            {
                throw new InvalidDataException($"Rule {i} ({scriptClass}) has no exact admitted original program/class/library binding.");
            }
            if(original.TryGetProperty("parent",out var sourceParent)&&JsonSerializer.Serialize(sourceParent)!=JsonSerializer.Serialize(rule.GetProperty("parent"))||original.TryGetProperty("children",out var sourceChildren)&&JsonSerializer.Serialize(sourceChildren)!=JsonSerializer.Serialize(rule.GetProperty("children")))throw new InvalidDataException("Compiled rule hierarchy differs from the actual original source tree.");
            int? parent=rule.GetProperty("parent").ValueKind==JsonValueKind.Null?null:rule.GetProperty("parent").GetInt32();
            nodes.Add(new(authored.SourceKey,i,i,parent,rule.GetProperty("children").EnumerateArray().Select(c=>c.GetInt32()).ToArray()));
        }
        var graph=new SurveyorRuleGraph93(runtimeSessionId,SurveyorAuthoring93.Hash(catalogueBytes),entry.Clone(),nodes.ToArray(),entry.GetProperty("route").GetString()!);Validate(graph,authoring.Rules);return graph;
    }
    public static void Validate(SurveyorRuleGraph93 graph,SurveyorRule93[] rules)
    {
        if(string.IsNullOrWhiteSpace(graph.RuntimeSessionId)||string.IsNullOrWhiteSpace(graph.RuntimeRouteId)||graph.OriginalEntry.GetProperty("route").GetString()!=graph.RuntimeRouteId||graph.CatalogueSha256.Length!=64||graph.Nodes.Length!=rules.Length||graph.OriginalEntry.GetProperty("sessionId").GetString()!=graph.RuntimeSessionId)throw new InvalidDataException("Invalid admitted rule graph.");
        var canonicalRoots=graph.Nodes.Where(node=>node.Parent is null).Select(node=>node.RuntimeIndex).ToHashSet();
        var roots=Roots98(graph);
        if(roots.Length!=canonicalRoots.Count||!canonicalRoots.SetEquals(roots))
            throw new InvalidDataException("The rule root order must contain each root exactly once.");
        var templates=graph.OriginalEntry.GetProperty("rules");
        for(int i=0;i<graph.Nodes.Length;i++)
        {
            var node=graph.Nodes[i];
            bool validTemplate=node.GlobalRule98 is { } global
                ? node.UserAdded&&node.TemplateIndex==-1&&SurveyorGlobalRuleTemplates98.Contains(global)
                : node.TemplateIndex>=0&&node.TemplateIndex<templates.GetArrayLength();
            if(node.RuntimeIndex!=i||node.SourceKey!=rules[i].SourceKey||!validTemplate||node.Children.Distinct().Count()!=node.Children.Length)
                throw new InvalidDataException("Rule graph identity/template mismatch.");
            if(!node.UserAdded&&(node.TemplateIndex!=i||node.SourceKey!="rules/"+i))throw new InvalidDataException("Original continuation identity changed.");
            if(node.UserAdded&&(!node.SourceKey.StartsWith("user-rules/",StringComparison.Ordinal)||rules[i].SourceOffset!=-1||rules[i].SourceRecordId.HasValue))throw new InvalidDataException("User rule must not claim an original native record/offset.");
            if(!node.UserAdded&&templates[i].TryGetProperty("recordId",out var sourceRecord)&&sourceRecord.ValueKind==JsonValueKind.Number&&rules[i].SourceRecordId!=sourceRecord.GetInt32())throw new InvalidDataException("Actual original record identity differs from the continuation binding.");
            if(node.Parent is{}parent&&(parent<0||parent>=rules.Length||parent==i||!graph.Nodes[parent].Children.Contains(i)))throw new InvalidDataException("Rule parent is missing or inconsistent.");
            foreach(int child in node.Children)if(child<0||child>=rules.Length||graph.Nodes[child].Parent!=i)throw new InvalidDataException("Rule child is missing or multiply owned.");
            var seen=new HashSet<int>{i};var next=node.Parent;while(next is{}ancestor){if(ancestor<0||ancestor>=rules.Length||!seen.Add(ancestor))throw new InvalidDataException("Rule hierarchy cycle/missing ancestor.");next=graph.Nodes[ancestor].Parent;}
        }
    }
    public static int[] Roots98(SurveyorRuleGraph93 graph) => graph.RootOrder ??
        graph.Nodes.Where(node=>node.Parent is null).Select(node=>node.RuntimeIndex).ToArray();

    internal static JsonElement DescribeTemplate98(SurveyorRuleGraph93 graph,SurveyorRuleNode93 node)
        => node.GlobalRule98 is { } identity ? SurveyorGlobalRuleTemplates98.Descriptor(identity)
            : graph.OriginalEntry.GetProperty("rules")[node.TemplateIndex];

    public static bool AcceptsChildren(SurveyorRuleGraph93 graph,int index)
    {
        if(graph.Nodes[index].GlobalRule98 is { } identity)
            return SurveyorGlobalRuleTemplates98.AcceptsChildren(identity);
        string? clazz=DescribeTemplate98(graph,graph.Nodes[index]).GetProperty("scriptClass").GetString();
        return graph.OriginalEntry.GetProperty("rules").EnumerateArray().Any(r=>r.GetProperty("scriptClass").GetString()==clazz&&r.GetProperty("children").GetArrayLength()>0);
    }
    public static SurveyorRuleGraph93 Reparent(SurveyorRuleGraph93 graph,int child,int? parent,int position)
    {
        if(child<0||child>=graph.Nodes.Length||parent is{}p&&(p<0||p>=graph.Nodes.Length||!AcceptsChildren(graph,p)))throw new InvalidOperationException("Choose an admitted rule/parent whose original class actually owns children.");
        var nodes=graph.Nodes.Select(n=>n with{Children=n.Children.ToArray()}).ToArray();
        if(nodes[child].Parent is{}old)nodes[old]=nodes[old] with{Children=nodes[old].Children.Where(c=>c!=child).ToArray()};
        var roots=Roots98(graph).Where(index=>index!=child).ToList();
        if(parent is{}target)
        {
            var children=nodes[target].Children.Where(c=>c!=child).ToList();if(position<0||position>children.Count)throw new ArgumentOutOfRangeException(nameof(position));children.Insert(position,child);nodes[target]=nodes[target] with{Children=children.ToArray()};
        }
        else
        {
            if(position<0||position>roots.Count)throw new ArgumentOutOfRangeException(nameof(position));
            roots.Insert(position,child);
        }
        nodes[child]=nodes[child] with{Parent=parent};
        return graph with{Nodes=nodes,RootOrder=roots.ToArray()};
    }
    public static JsonElement ProjectEntry(SurveyorAuthoringDocument93 document)
    {
        var graph=document.RuleGraph??throw new InvalidOperationException("No admitted rule metadata.");Validate(graph,document.Rules);
        var entry=JsonNode.Parse(graph.OriginalEntry.GetRawText())!;var templates=graph.OriginalEntry.GetProperty("rules");var descriptors=new JsonArray();
        entry["name"]=document.SessionProperties.Name;entry["description"]=document.SessionProperties.Description;
        foreach(var node in graph.Nodes)
        {
            var descriptor=JsonNode.Parse(DescribeTemplate98(graph,node).GetRawText())!;descriptor["ruleIndex"]=node.RuntimeIndex;descriptor["parent"]=node.Parent;
            descriptor["children"]=JsonSerializer.SerializeToNode(node.Children);descriptor["isRoot"]=node.Parent is null;descriptor["isChild"]=node.Parent.HasValue;
            var instance=JsonNode.Parse(document.Rules[node.RuntimeIndex].Instance.GetRawText())!.AsObject();
            foreach(string key in instance.Select(p=>p.Key).Where(k=>k.StartsWith("__",StringComparison.Ordinal)).ToArray())instance.Remove(key);
            descriptor["properties"]=instance;
            var authored=document.Rules[node.RuntimeIndex];
            if (authored.NavigationSessionStrings98 is { } navigationStrings)
                descriptor["navigationSessionStrings98"] = JsonSerializer.SerializeToNode(navigationStrings);
            if(authored.Kuid==ShowVariableRule98.Kuid && (authored.SessionDisplayLabel98 ??
                ShowVariableRule98.OriginalLabel(graph.RuntimeSessionId,authored.SourceRecordId)) is { } label)
                descriptor["sessionDisplayLabel98"]=label;
            if(node.UserAdded)
            {
                // This field is the existing scheduler's ordering slot, NOT a
                // native object/record ID. Declare new user slots after all
                // original slots rather than letting the loader's -1 default
                // accidentally move a newly appended rule before its parent.
                long last=templates.EnumerateArray().Select(t=>t.TryGetProperty("nativeManagerIndex",out var index)&&index.ValueKind==JsonValueKind.Number?index.GetInt64():-1).DefaultIfEmpty(-1).Max();
                long order=last+1+node.RuntimeIndex-templates.GetArrayLength();if(order>int.MaxValue)throw new InvalidDataException("No representable user manager-order slot.");
                descriptor["recordId"]=null;descriptor["nativeManagerIndex"]=(int)order;descriptor["portManagerOrderingSlot"]=(int)order;descriptor["portUserAuthored"]=true;
            }
            descriptors.Add(descriptor);
        }
        int compiled=descriptors.Count(descriptor=>descriptor?["programKey"] is not null)+
            graph.Nodes.Count(node=>node.GlobalRule98 is { } identity&&SurveyorGlobalRuleTemplates98.IsDirectTemplate(identity));
        entry["rules"]=descriptors;entry["ruleCount"]=graph.Nodes.Length;
        entry["compiledRules"]=compiled;entry["blockedRules"]=graph.Nodes.Length-compiled;
        entry["roots"]=JsonSerializer.SerializeToNode(Roots98(graph));
        foreach(string category in new[]{"objectiveRoots","terminalRules","containerRules","waitRules"})
        {
            var source=graph.OriginalEntry.GetProperty(category).EnumerateArray().Select(i=>i.GetInt32()).ToHashSet();
            entry[category]=JsonSerializer.SerializeToNode(graph.Nodes.Where(n=>
                (n.GlobalRule98 is { } global ? SurveyorGlobalRuleTemplates98.IsCategory(global,category) : source.Contains(n.TemplateIndex))&&
                (category!="objectiveRoots"||n.Parent is null)).Select(n=>n.RuntimeIndex).ToArray());
        }
        if(document.MessagePopupText98 is { } message)entry["messagePopupText98"]=message;
        entry["authoringOverlaySha256"]=SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(document,SurveyorAuthoring93.Json));
        // This is explicitly an overlay projection, not a forged original
        // compiled catalogue. Root composes/checks catalogue coverage and hashes.
        entry["originalCompiledEntrySha256"]=entry["contentSha256"]?.DeepClone();
        entry["originalDataPath"]=entry["dataPath"]?.DeepClone();entry["originalDataSha256"]=entry["dataSha256"]?.DeepClone();
        // Never leave edited descriptors pointing at a supposedly matching
        // immutable original data sidecar. The paired projection below supplies
        // a real new user-data path/hash; preview entries remain unadmitted.
        entry["dataPath"]="";entry["dataSha256"]="";entry["pendingUserDataAdmission"]=true;
        entry["portUserAuthored"]=true;entry.AsObject().Remove("contentSha256");
        entry["contentSha256"]=SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(entry));return JsonSerializer.SerializeToElement(entry);
    }
}

public sealed partial class SurveyorAuthoring93
{
    private string? _admittedCatalogueSha93,_admittedOriginalEntrySha93;
    private IReadOnlySet<string>? _globalRulePrograms98;
    internal IEnumerable<string> GlobalRulePrograms98 => _globalRulePrograms98 is { } available
        ? available : Array.Empty<string>();
    private void ObserveRuleAdmission93(SurveyorRuleGraph93 graph)
    {_admittedCatalogueSha93=graph.CatalogueSha256;_admittedOriginalEntrySha93=Hash(JsonSerializer.SerializeToUtf8Bytes(graph.OriginalEntry));}
    private SurveyorRuleGraph93 RequireRuleAdmission93()
    {
        var graph=_document.RuleGraph??throw new InvalidOperationException("Bind original rule metadata first.");
        if(_admittedCatalogueSha93!=graph.CatalogueSha256||_admittedOriginalEntrySha93!=Hash(JsonSerializer.SerializeToUtf8Bytes(graph.OriginalEntry)))throw new InvalidOperationException("Saved metadata is not an admission token: revalidate it against the actual selected catalogue/source before structural editing or runtime projection.");
        return graph;
    }
    public void BindCompiledRuleMetadata93(byte[] catalogueBytes,byte[] originalSourceBytes,string runtimeSessionId)
    {
        Permit(SurveyorScope93.Session);using var source=JsonDocument.Parse(originalSourceBytes);
        var original=FromSource(_document.RouteId,_document.SessionId,_document.SourceSha256,_document.RouteProperties.Name,_document.SessionProperties.Name,source.RootElement);
        var admitted=SurveyorRuleStructure93.Admit(catalogueBytes,originalSourceBytes,runtimeSessionId,original);
        var available=SurveyorGlobalRuleTemplates98.Available(catalogueBytes);
        if(_document.RuleGraph is{}existing)
        {
            if(JsonSerializer.Serialize(existing.OriginalEntry)!=JsonSerializer.Serialize(admitted.OriginalEntry))throw new InvalidDataException("Saved authoring metadata differs from the actual admitted session/program/source entry.");
            SurveyorGlobalRuleTemplates98.RequireSaved(existing,available);
            ValidateSourceRules(_document,original);
            _globalRulePrograms98=available;
            // A change elsewhere in the catalogue must not dirty this user's
            // session or invalidate its saves. The exact original session entry
            // and all its actual program bindings have just been revalidated;
            // retain the saved catalogue hash as historical provenance.
            ObserveRuleAdmission93(existing);return;
        }
        var rebound=RebindLegacySourceRecordIds93(_document,original);ValidateSourceRules(rebound,original);Commit(rebound with{RuleGraph=admitted},"Bind original session rule metadata");ObserveRuleAdmission93(admitted);
        _globalRulePrograms98=available;
    }
    public void RebindLegacyNavigationMarkers93(byte[] catalogueBytes,byte[] originalSourceBytes,string runtimeSessionId,IReadOnlyDictionary<string,string> actualTargetKeysByMarkerId)
    {
        Permit(SurveyorScope93.Session);if(_canonicalTargets93 is null)throw new InvalidOperationException("Bind the actual canonical target ledger first.");
        using var source=JsonDocument.Parse(originalSourceBytes);var original=FromSource(_document.RouteId,_document.SessionId,_document.SourceSha256,_document.RouteProperties.Name,_document.SessionProperties.Name,source.RootElement);
        var graph=SurveyorRuleStructure93.Admit(catalogueBytes,originalSourceBytes,runtimeSessionId,original);var rebound=RebindLegacySourceRecordIds93(_document,original);
        if(rebound.RuleGraph is not null)throw new InvalidOperationException("This session already has admitted navigation identity bindings.");
        var markers=rebound.Markers.Select(marker=>
        {
            if(!actualTargetKeysByMarkerId.TryGetValue(marker.Id,out var target))throw new InvalidOperationException("Explicitly select a canonical target for every retained legacy marker.");
            var node=graph.Nodes.SingleOrDefault(n=>n.SourceKey==marker.RuleId)??throw new InvalidDataException("Legacy source rule association is absent.");
            string continuation=SurveyorNavigationBridge93.ObjectiveKey(runtimeSessionId,node.RuntimeIndex);
            return marker with{ObjectiveId=continuation,CompletionAssociation=continuation,TargetEntityId=target};
        }).ToArray();
        var next=rebound with{RuleGraph=graph,Markers=markers};ValidateSourceRules(next,original);_=SurveyorNavigationBridge93.Project(next,_canonicalTargets93);Commit(next,"Explicitly rebind legacy navigation identities");ObserveRuleAdmission93(graph);
        _globalRulePrograms98=SurveyorGlobalRuleTemplates98.Available(catalogueBytes);
    }
    internal SurveyorAuthoring93 OpenSessionDraft98()
    {
        Permit(SurveyorScope93.Session);
        var document = Snapshot();
        var graph = document.RuleGraph is null ? _emptyClassicLocalGraph98 : RequireRuleAdmission93();
        var draft = new SurveyorAuthoring93(document with { RuleGraph = graph }, false, true)
            { _globalRulePrograms98 = _globalRulePrograms98 };
        if (graph is not null) draft.ObserveRuleAdmission93(graph);
        return draft;
    }
    internal void ApplySessionDraft98(SurveyorAuthoring93 draft,long baseRevision)
    {
        Permit(SurveyorScope93.Session);
        if(Revision!=baseRevision)throw new InvalidOperationException("The session changed while its dialog was open.");
        var next = draft.Snapshot();
        if (_document.ClassicLocalSessionId98 is not null && next.Rules.Length == 0)
            next = next with { RuleGraph = null, MessagePopupText98 = null };
        if (HighlandRetainedSessionRules98.Applies(_document))
            ValidateSourceRules(next, _document);
        Commit(next,"Edit session");
    }
    public string AddRuleFromAdmittedTemplate93(string templateSourceKey,int? parentIndex=null,int childPosition=0)
        => AddRuleFromTemplate98(templateSourceKey,parentIndex,childPosition,null,default);

    internal string AddRuleAfter98(string templateSourceKey,string? anchorSourceKey,JsonElement freshDefaults)
        => AddRuleFromTemplate98(templateSourceKey,null,0,anchorSourceKey,freshDefaults);

    private string AddRuleFromTemplate98(string templateSourceKey,int? parentIndex,int childPosition,string? anchorSourceKey,
        JsonElement freshDefaults)
    {
        Permit(SurveyorScope93.Session);var graph=RequireRuleAdmission93();
        var template=graph.Nodes.SingleOrDefault(n=>n.SourceKey==templateSourceKey&&!n.UserAdded)??throw new InvalidDataException("Select an original admitted source rule template.");
        if(template.Children.Length!=0)throw new NotSupportedException("Select a source leaf template; copying an opaque child subtree needs its typed reference editor.");
        var sourceRule=_document.Rules[template.RuntimeIndex];
        var declared=graph.OriginalEntry.GetProperty("rules")[template.TemplateIndex].GetProperty("properties");
        var instance=FreshRuleInstance98(sourceRule.Instance,declared,freshDefaults,sourceRule.Kuid);
        if(sourceRule.Kuid==ShowVariableRule98.Kuid)
            sourceRule=sourceRule with{Instance=RewriteShowVariable98(instance,"score",true),SessionDisplayLabel98=""};
        else sourceRule=sourceRule with{Instance=instance};
        return InsertRule98(graph,sourceRule,template.TemplateIndex,null,parentIndex,childPosition,anchorSourceKey);
    }

    internal string AddGlobalRuleAfter98(string identity,string? anchorSourceKey,(int Width,int Height)? display=null)
    {
        Permit(SurveyorScope93.Session);
        var graph=RequireRuleAdmission93();
        if(_globalRulePrograms98?.Contains(identity)!=true)
            throw new InvalidDataException("The selected original rule program is absent from the current catalogue.");
        return InsertRule98(graph,SurveyorGlobalRuleTemplates98.FreshRule(identity,display),-1,identity,null,0,anchorSourceKey);
    }

    private string InsertRule98(SurveyorRuleGraph93 graph,SurveyorRule93 sourceRule,int templateIndex,string? identity,
        int? parentIndex,int childPosition,string? anchorSourceKey)
    {
        int index=graph.Nodes.Length;string key="user-rules/"+Guid.NewGuid().ToString("N");
        var rules=_document.Rules.Append(sourceRule with{SourceKey=key,SourceOffset=-1,SourceRecordId=null}).ToArray();
        var nextGraph=graph with{
            Nodes=graph.Nodes.Append(new SurveyorRuleNode93(key,index,templateIndex,null,Array.Empty<int>(),true,identity)).ToArray(),
            RootOrder=SurveyorRuleStructure93.Roots98(graph).Append(index).ToArray()};

        if(anchorSourceKey is not null)
        {
            var anchor=graph.Nodes.Single(node=>node.SourceKey==anchorSourceKey);
            var siblings=anchor.Parent is int owner?graph.Nodes[owner].Children:SurveyorRuleStructure93.Roots98(graph);
            nextGraph=SurveyorRuleStructure93.Reparent(nextGraph,index,anchor.Parent,Array.IndexOf(siblings,anchor.RuntimeIndex)+1);
        }
        else if(parentIndex.HasValue)
            nextGraph=SurveyorRuleStructure93.Reparent(nextGraph,index,parentIndex,childPosition);
        Commit(_document with{Rules=rules,RuleGraph=nextGraph},"Add admitted source rule");return key;
    }
    private static JsonElement FreshRuleInstance98(JsonElement current,JsonElement declared,JsonElement defaults,string kuid)
    {
        if(defaults.ValueKind!=JsonValueKind.Object) return current;
        var fields=current.EnumerateObject().Where(field=>!field.Name.StartsWith("__",StringComparison.Ordinal)&&
            !(kuid=="-16:2025"&&field.Name is "drivers" or "driversetuprule.modified")).ToArray();
        int defaultFields=defaults.EnumerateObject().Count(field=>!field.Name.StartsWith("__",StringComparison.Ordinal));
        if(fields.Length!=defaultFields||fields.Any(field=>!defaults.TryGetProperty(field.Name,out _))) return current;

        var instance=JsonNode.Parse(current.GetRawText())!.AsObject();
        if(kuid=="-16:2025")
        {
            instance.Remove("drivers");
            instance.Remove("driversetuprule.modified");
        }
        foreach(var field in fields)
        {
            var value=defaults.GetProperty(field.Name);
            if(kuid=="-3:10057"&&field.Name=="commands"&&value.ValueKind==JsonValueKind.Object&&
                !value.EnumerateObject().Any())
            {
                // This fresh writer has an empty command soup. Keep the
                // template's original opaque format tags when it supplied any.
                var empty=new JsonObject();
                foreach(var tag in field.Value.EnumerateObject().Where(tag=>tag.Name.StartsWith("__",StringComparison.Ordinal)))
                    empty[tag.Name]=JsonNode.Parse(tag.Value.GetRawText());
                instance[field.Name]=empty;
            }
            else
            {
                ValidatePropertyShape(declared.GetProperty(field.Name),value);
                instance[field.Name]=JsonNode.Parse(value.GetRawText());
            }
        }
        return JsonSerializer.SerializeToElement(instance);
    }

    public void ReparentRule93(string sourceKey,string? parentSourceKey,int childPosition=0)
    {
        Permit(SurveyorScope93.Session);var graph=RequireRuleAdmission93();
        int child=Array.FindIndex(graph.Nodes,n=>n.SourceKey==sourceKey);int? parent=parentSourceKey is null?null:Array.FindIndex(graph.Nodes,n=>n.SourceKey==parentSourceKey);
        var next=SurveyorRuleStructure93.Reparent(graph,child,parent,childPosition);Commit(_document with{RuleGraph=next},"Reparent source rule");
    }
    public void DeleteUserRule93(string sourceKey)
    {
        Permit(SurveyorScope93.Session);var graph=RequireRuleAdmission93();var node=graph.Nodes.SingleOrDefault(n=>n.SourceKey==sourceKey)??throw new KeyNotFoundException("Unknown rule.");
        if(!node.UserAdded||node.RuntimeIndex!=graph.Nodes.Length-1||node.Children.Length!=0)throw new NotSupportedException("Only the last user-added leaf can retire without renumbering original/saved continuation identities; reparent/remove its descendants first.");
        string continuation=SurveyorNavigationBridge93.ObjectiveKey(graph.RuntimeSessionId,node.RuntimeIndex);
        if(_document.Markers.Any(m=>m.RuleId==sourceKey||m.ObjectiveId==continuation))throw new InvalidOperationException("A navigation marker still references this rule.");
        bool References(JsonElement value)
        {
            if(value.ValueKind==JsonValueKind.String)return value.GetString() is{}text&&(text==sourceKey||text==continuation);
            if(value.ValueKind==JsonValueKind.Number)return value.TryGetInt32(out int index)&&index==node.RuntimeIndex;
            if(value.ValueKind==JsonValueKind.Object)return value.EnumerateObject().Where(p=>!p.Name.StartsWith("__",StringComparison.Ordinal)).Any(p=>References(p.Value));
            return value.ValueKind==JsonValueKind.Array&&value.EnumerateArray().Any(References);
        }
        if(_document.Rules.Where(r=>r.SourceKey!=sourceKey).Any(r=>References(r.Instance)))throw new InvalidOperationException("An existing rule property may reference this continuation/index; preserve opaque references.");
        var nodes=graph.Nodes.Take(graph.Nodes.Length-1).Select(n=>n with{Children=n.Children.Where(i=>i!=node.RuntimeIndex).ToArray()}).ToArray();
        Commit(_document with{Rules=_document.Rules.Take(_document.Rules.Length-1).ToArray(),RuleGraph=graph with{Nodes=nodes,RootOrder=SurveyorRuleStructure93.Roots98(graph)
            .Where(index=>index!=node.RuntimeIndex).ToArray()}},"Delete unreferenced user rule");
    }
    public JsonElement ProjectCompiledSessionEntry93(){Thread();_=RequireRuleAdmission93();return SurveyorRuleStructure93.ProjectEntry(_document);}
    public SurveyorUserSessionProjection93 ProjectUserSession93(JsonElement originalSource,string relativeUserDataPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeUserDataPath);
        Thread();if(!relativeUserDataPath.StartsWith("user-sessions/",StringComparison.Ordinal)||relativeUserDataPath.Contains('\\')||relativeUserDataPath.Contains(':')||relativeUserDataPath.Split('/').Any(p=>p is "" or "." or ".."))throw new ArgumentException("Choose a new relative user-sessions/ data path, never an original source member.");
        byte[] source=JsonSerializer.SerializeToUtf8Bytes(ProjectSessionSource(originalSource),Json);
        var entry=JsonNode.Parse(ProjectCompiledSessionEntry93().GetRawText())!;entry["dataPath"]=relativeUserDataPath;entry["dataSha256"]=Hash(source);entry["pendingUserDataAdmission"]=false;
        entry.AsObject().Remove("contentSha256");entry["contentSha256"]=Hash(JsonSerializer.SerializeToUtf8Bytes(entry));
        return new(source,JsonSerializer.SerializeToElement(entry));
    }
}
