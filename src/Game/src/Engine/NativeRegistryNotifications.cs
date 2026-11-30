namespace TrainzLab.Engine;

/// <summary>0x4e09bc event traversal, 0xc4e290 successor and the actual
/// 0x4b8860 callback. List subscription/retirement and dirty-flag consumers
/// remain owners; setting this word is not itself a curve-generation event.</summary>
public sealed class NativeRegistryNotifications(
    IReadOnlyDictionary<string, NativeRegistryNotifications.Tree> trees,
    IReadOnlyDictionary<string, NativeRegistryNotifications.Node> nodes,
    IReadOnlyDictionary<string, NativeRegistryNotifications.Word> words)
{
    public readonly record struct Tree(string Sentinel, string First);
    public readonly record struct Node(string Parent, string? Left, string? Right, string? Receiver);
    public sealed class Word { public uint Flags { get; set; } }

    private string Successor(string id)
    {
        var node = nodes[id];
        if (node.Right is { } right)
        {
            id = right;
            while (nodes[id].Left is { } left) id = left;
            return id;
        }
        string parent = node.Parent;
        while (id == nodes[parent].Right) { id = parent; parent = nodes[parent].Parent; }
        return nodes[id].Right == parent ? id : parent;
    }
    public void Clear(string receiver) => words[receiver].Flags = 0; // 0x4b8870
    public IReadOnlyList<string> Notify(string treeId)
    {
        var tree = trees[treeId]; var visited = new List<string>();
        string id = tree.First;
        while (id != tree.Sentinel)
        {
            string receiver = nodes[id].Receiver!;
            words[receiver].Flags |= 1; visited.Add(receiver);
            // Native obtains the successor after the callback.
            id = Successor(id);
        }
        return visited;
    }
}
