using System;
using System.Collections.Generic;
using System.Linq;

namespace Legacinator.Core;

public enum FindingKind { Critical, Warning, Maintenance }

public class Finding
{
    public Finding(string product, string title, FindingKind kind, IEnumerable<string> values = null)
    {
        Product = product;
        Title = title;
        Kind = kind;
        Values = values?.ToArray() ?? Array.Empty<string>();
    }

    public string Product { get; }
    public string Title { get; }
    public FindingKind Kind { get; }
    public IReadOnlyList<string> Values { get; }

    public static IEnumerable<IGrouping<string, T>> Group<T>(IEnumerable<T> findings, bool maintenance)
        where T : Finding
    {
        return findings.Where(f => (f.Kind == FindingKind.Maintenance) == maintenance)
            .OrderBy(f => f.Kind).ThenBy(f => f.Product).GroupBy(f => f.Product);
    }

    // Reject a stale snapshot before changing a list that another application can edit.
    public bool CanRemove(IEnumerable<string> current, IReadOnlyCollection<string> selected)
    {
        if (selected.Count == 0) return false;

        // Order and case can change between reads. Each occurrence still counts.
        var comparer = StringComparer.OrdinalIgnoreCase;
        return Values.OrderBy(value => value, comparer)
                   .SequenceEqual(current.OrderBy(value => value, comparer), comparer)
               && !selected.Except(Values, comparer).Any();
    }
}
