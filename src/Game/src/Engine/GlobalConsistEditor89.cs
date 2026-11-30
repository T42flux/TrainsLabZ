namespace TrainzLab.Engine;

/// <summary>Original GSET401543:1182 /gcl owner, distinct from QuickDrive's list-selection Browser.
/// Uses the accepted user-definition backend; never impersonates original global Soup bytes.</summary>
public sealed class GlobalConsistEditor89
{
    public const string AssetKuid="401543:1182",PropertyPrefix="/gcl",MainList="MainList",SurveyorList="SurveyorList";
    public string ListName {get;private set;}=MainList;
    public string Page {get;private set;}="ConsistList";
    public string Name {get;private set;}="new consist";
    public int CurrentVehicle {get;private set;}=-1;
    public Guid DefinitionId {get;private set;}
    private readonly List<QuickDriveSavedVehicle> vehicles=[];
    public IReadOnlyList<QuickDriveSavedVehicle> Vehicles=>vehicles.AsReadOnly();
    public bool ReadOnly=>ListName==SurveyorList;
    public void SelectList(string name)
    {if(name is not(MainList or SurveyorList))throw new InvalidDataException("Unknown global consist list owner.");ListName=name;Page="ConsistList";}
    private void Editable(){if(ReadOnly)throw new InvalidOperationException("Surveyor list is read only.");}
    public void New(string name)
    {Editable();SetName(name);DefinitionId=Guid.NewGuid();vehicles.Clear();CurrentVehicle=-1;Page="ConsistEdit";}
    public void Open(NativeUserConsistDefinition89 definition)
    {Editable();definition.Validate();DefinitionId=definition.Id;Name=definition.Name;vehicles.Clear();vehicles.AddRange(definition.Vehicles);CurrentVehicle=vehicles.Count>0?0:-1;Page="ConsistEdit";}
    public void SetName(string name)
    {Editable();if(string.IsNullOrWhiteSpace(name)||name.Length>40||name.Contains('\0'))throw new InvalidDataException("Original global name property requires1..40characters.");Name=name;}
    public void SelectVehicle(int index)
    {if(index<0||index>=vehicles.Count)throw new InvalidDataException("Invalid current global consist vehicle.");CurrentVehicle=index;}
    public void Add(string kuid,bool facing=true)
    {Editable();if(vehicles.Count>=4096)throw new InvalidDataException("Global consist vehicle limit.");int at=CurrentVehicle<0?0:CurrentVehicle+1;vehicles.Insert(at,new(kuid,facing));CurrentVehicle=at;Page="ConsistEdit";}
    public void ReverseCurrent()
    {Editable();if(CurrentVehicle<0)return;var current=vehicles[CurrentVehicle];vehicles[CurrentVehicle]=current with{Facing=!current.Facing};}
    public void RemoveCurrent(bool confirmed)
    {Editable();if(!confirmed||CurrentVehicle<0)return;vehicles.RemoveAt(CurrentVehicle);CurrentVehicle=vehicles.Count==0?-1:Math.Min(CurrentVehicle,vehicles.Count-1);}
    public void MoveCurrent(int delta)
    {Editable();int next=CurrentVehicle+delta;if(CurrentVehicle<0||next<0||next>=vehicles.Count)return;(vehicles[CurrentVehicle],vehicles[next])=(vehicles[next],vehicles[CurrentVehicle]);CurrentVehicle=next;}
    public NativeUserConsistDefinition89 Commit(ReadOnlySpan<byte> modelCatalog)
    {Editable();if(DefinitionId==Guid.Empty)throw new InvalidOperationException("No current global consist.");return NativeUserConsistDefinition89.Create(DefinitionId,Name,vehicles,modelCatalog);}
}
