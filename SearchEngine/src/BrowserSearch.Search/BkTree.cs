using BrowserSearch.Core;

namespace BrowserSearch.Search;

/// <summary>Burkhard-Keller tree over dictionary terms. Used for typo suggestions.</summary>
public sealed class BkTree
{
    private sealed class Node
    {
        public Node(string term, int docCount)
        {
            Term = term;
            DocCount = docCount;
        }

        public string Term { get; }
        public int DocCount { get; }
        public Dictionary<int, Node> Children { get; } = new();
    }

    private Node? _root;

    public BkTree()
    {
    }

    public BkTree(IEnumerable<TermEntry> entries)
    {
        foreach (var entry in entries)
            Add(entry.Term, entry.DocCount);
    }

    public int Count { get; private set; }

    public void Add(string term, int docCount = 0)
    {
        if (string.IsNullOrEmpty(term))
            return;

        Count++;
        if (_root is null)
        {
            _root = new Node(term, docCount);
            return;
        }

        var node = _root;
        while (true)
        {
            var distance = Distance(node.Term, term);
            if (distance == 0)
                return;

            if (node.Children.TryGetValue(distance, out var child))
            {
                node = child;
                continue;
            }

            node.Children[distance] = new Node(term, docCount);
            return;
        }
    }

    public IReadOnlyList<(string Term, int Distance, int DocCount)> Search(string term, int maxDistance)
    {
        var result = new List<(string, int, int)>();
        if (_root is null || maxDistance < 0 || string.IsNullOrEmpty(term))
            return result;

        var stack = new Stack<Node>();
        stack.Push(_root);

        while (stack.Count > 0)
        {
            var node = stack.Pop();
            var distance = Distance(node.Term, term);

            if (distance <= maxDistance)
                result.Add((node.Term, distance, node.DocCount));

            var from = distance - maxDistance;
            var to = distance + maxDistance;

            foreach (var (edge, child) in node.Children)
            {
                if (edge >= from && edge <= to)
                    stack.Push(child);
            }
        }

        return result;
    }

    /// <summary>Levenshtein distance in characters.</summary>
    public static int Distance(string left, string right)
    {
        if (string.Equals(left, right, StringComparison.Ordinal))
            return 0;
        if (left.Length == 0)
            return right.Length;
        if (right.Length == 0)
            return left.Length;

        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];

        for (var j = 0; j <= right.Length; j++)
            previous[j] = j;

        for (var i = 1; i <= left.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= right.Length; j++)
            {
                var cost = left[i - 1] == right[j - 1] ? 0 : 1;
                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }
}
