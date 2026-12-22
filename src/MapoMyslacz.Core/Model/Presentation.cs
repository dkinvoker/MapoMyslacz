namespace MapoMyslacz.Core.Model;

/// <summary>
/// Przebieg prezentacji: kolejność odsłaniania kafelków i bieżący krok. Gałąź idzie w głąb (rodzic, potem dzieci
/// z ich gałęziami), a za nią to, do czego prowadzą z niej strzałki. Zwinięte gałęzie zostają zwinięte — ich
/// kafelków nie ma w prezentacji.
/// </summary>
public sealed class Presentation
{
    private readonly List<string> _ids;
    private readonly List<int> _depths;

    /// <summary>Kafelki w kolejności odsłaniania.</summary>
    public IReadOnlyList<string> Steps => _ids;

    /// <summary>Numer bieżącego kroku (od 0).</summary>
    public int Position { get; private set; }

    public string? Current => _ids.Count > 0 ? _ids[Position] : null;
    public bool AtEnd => Position >= _ids.Count - 1;

    /// <summary>Kafelki odsłonięte do tej pory (z bieżącym).</summary>
    public IEnumerable<string> Revealed => _ids.Take(Position + 1);

    /// <param name="startAt">Kafelek, od którego zacząć (wcześniejsze są już odsłonięte); brak — od początku.</param>
    public Presentation(MapIndex index, string? startAt = null)
    {
        (_ids, _depths) = Order(index);
        if (startAt is not null) Position = Math.Max(0, _ids.IndexOf(startAt));
    }

    public bool Next() => GoTo(Position + 1);
    public bool Previous() => GoTo(Position - 1);
    public bool First() => GoTo(0);
    public bool Last() => GoTo(_ids.Count - 1);

    /// <summary>Odsłania resztę bieżącej gałęzi i przechodzi do następnej (na ostatniej — do końca).</summary>
    public bool NextBranch()
    {
        int i = Position + 1;
        while (i < _ids.Count && _depths[i] > _depths[Position]) i++;
        return GoTo(Math.Min(i, _ids.Count - 1));
    }

    /// <summary>Wraca do poprzedniej gałęzi tego samego poziomu albo do rodzica.</summary>
    public bool PreviousBranch()
    {
        int i = Position - 1;
        while (i > 0 && _depths[i] > _depths[Position]) i--;
        return GoTo(i);
    }

    private bool GoTo(int position)
    {
        if (position < 0 || position >= _ids.Count || position == Position) return false;
        Position = position;
        return true;
    }

    private static (List<string> Ids, List<int> Depths) Order(MapIndex index)
    {
        var ids = new List<string>();
        var depths = new List<int>();
        var seen = new HashSet<string>();
        var targets = index.Map.Links.Where(l => l.From != l.To).ToLookup(l => l.From, l => l.To);
        var pointedAt = index.Map.Links.Where(l => l.From != l.To).Select(l => l.To).ToHashSet();
        var roots = index.Map.Nodes.Where(n => index.ParentOf(n) is null).ToList();

        // tytuł mapy, potem drzewa, luźne kafelki, do których nic nie prowadzi (początki wątków), i reszta (np. pętle strzałek)
        var top = roots.MinBy(n => n.Y);
        int Rank(Node n) =>
            index.ChildrenOf(n.Id).Count > 0 ? 1
            : n == top && n.Style?.Shape == NodeShape.None && !targets.Contains(n.Id) && !pointedAt.Contains(n.Id) ? 0
            : pointedAt.Contains(n.Id) ? 3 : 2;
        foreach (var root in roots.OrderBy(Rank)) Visit(root); // sortowanie stabilne — w grupie kolejność z pliku
        return (ids, depths);

        // stos zamiast rekurencji — bardzo długi łańcuch kafelków nie przepełni stosu wywołań
        void Visit(Node start)
        {
            var stack = new Stack<(Node Node, int Depth)>();
            stack.Push((start, 0));
            while (stack.Count > 0)
            {
                var (n, depth) = stack.Pop();
                if (!seen.Add(n.Id)) continue;
                ids.Add(n.Id);
                depths.Add(depth);
                var next = (n.Collapsed ? [] : ChildrenInOrder(index, n))
                    .Concat(targets[n.Id].Select(index.Get).OfType<Node>().Where(t => index.ParentOf(t) is null))
                    .ToList();
                for (int i = next.Count - 1; i >= 0; i--) stack.Push((next[i], depth + 1));
            }
        }
    }

    /// <summary>
    /// Dzieci tak, jak się je czyta na mapie: z góry na dół, a przy temacie głównym najpierw prawa strona, potem lewa.
    /// </summary>
    private static IEnumerable<Node> ChildrenInOrder(MapIndex index, Node n)
    {
        var kids = index.ChildrenOf(n.Id);
        return index.ParentOf(n) is null
            ? kids.OrderBy(c => c.X < n.X).ThenBy(c => c.Y).ThenBy(c => c.X)
            : kids.OrderBy(c => c.Y).ThenBy(c => c.X);
    }
}
