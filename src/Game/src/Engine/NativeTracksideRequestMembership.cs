namespace TrainzLab.Engine;

/// <summary>Retained trackside request ownership at +0x458/+0x45c/+0x464.
/// Original refresh 0x36ef6c detaches the owner's embedded request node before
/// invoking loaded script. 0x3689e0 then attaches it to the script's selected
/// JunctionBase root; 0x368884 publishes the script-selected MapObject hint ID.
/// Loaded RTTI establishes the two types. VM availability, parameter decoding/
/// type casts, and junction allocation remain owning services.
/// These uint handles are explicit graph identities, never normal-save pointers.</summary>
public sealed class NativeTracksideRequestMembership
{
    public sealed class Node
    {
        public uint Next { get; set; }
        public uint Previous { get; set; }
    }
    public sealed class Owner
    {
        public uint Node { get; init; }
        public uint Root { get; set; }
        public int HintObjectId { get; set; } = -1;
        public byte RefreshFlag { get; set; }
    }
    public Dictionary<uint,Node> Nodes { get; }
    public Dictionary<uint,Owner> Owners { get; }
    public NativeTracksideRequestMembership(Dictionary<uint,Node> nodes,Dictionary<uint,Owner> owners)
    {Nodes=nodes;Owners=owners;}

    private void Detach(Owner owner)
    {
        var node=Nodes[owner.Node];
        // Preserve the original unlink order; previous and next may be the
        // same sentinel, including an already detached owner.
        Nodes[node.Previous].Next=node.Next;
        Nodes[node.Next].Previous=node.Previous;
        node.Next=owner.Node;
        owner.Root=0;
        node.Previous=owner.Node;
    }
    public void BeginRefresh(uint identity,bool scriptReady)
    {
        var owner=Owners[identity];
        owner.RefreshFlag=0; // before the availability gate, including early return
        if(!scriptReady)return;
        owner.HintObjectId=-1;
        Detach(owner);
    }
    public void SetHint(uint identity,bool scriptReady,bool parameterPresent,
        bool castValid,int value,Action? typeError=null)
    {
        if(!scriptReady)return;
        if(parameterPresent&&!castValid){typeError?.Invoke();return;}
        Owners[identity].HintObjectId=parameterPresent?value:-1;
    }
    public void SetJunction(uint identity,bool scriptReady,bool parameterPresent,
        bool castValid,uint root,Action? typeError=null)
    {
        if(!scriptReady)return;
        if(parameterPresent&&!castValid){typeError?.Invoke();return;}
        var owner=Owners[identity];
        Detach(owner);
        if(!parameterPresent)return;
        var node=Nodes[owner.Node];
        // Append immediately before JunctionBase's embedded sentinel (+0x1c).
        // Its logical allocation/lifetime is supplied by the junction owner.
        owner.Root=root;
        node.Next=root;
        node.Previous=Nodes[root].Previous;
        Nodes[root].Previous=owner.Node;
        Nodes[node.Previous].Next=owner.Node;
    }
}
