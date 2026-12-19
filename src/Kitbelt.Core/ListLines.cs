using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Kitbelt.Core;

/// <summary>One line of a list: the heading of a section, or a row.</summary>
public sealed class ListLine(string key) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Key { get; } = key;

    /// <summary>Null when the line is a row.</summary>
    public ListSection? Section { get; private set; }

    /// <summary>Null when the line is a heading.</summary>
    public ListRow? Row { get; private set; }

    /// <summary>What a screen reader says for the whole line.</summary>
    public override string ToString() =>
        Section is { } section
            ? section.Name
            : string.Join(", ", new[] { Row?.Name, Row?.Mark, Row?.Value }.Where(text => text is not null));

    internal void Show(ListSection? section, ListRow? row)
    {
        var isSame = Texts(Section, Row) == Texts(section, row);
        (Section, Row) = (section, row);

        if (!isSame)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        }
    }

    /// <summary>Everything the page shows. Most lines look the same as the last time.</summary>
    private static (string?, string?, string?, string?, string?, string?, string?) Texts(
        ListSection? section, ListRow? row) =>
        (section?.Name, section?.Note, row?.Name, row?.Mark, row?.Detail, row?.Value, row?.Main?.Name);
}

/// <summary>
/// The lines on screen. When the list is read again, lines that are still there only change their
/// text, so the place in the list, the focus and an open menu stay.
/// </summary>
public sealed class ListLines : ObservableCollection<ListLine>
{
    public void Show(IReadOnlyList<ListSection> sections)
    {
        var wanted = sections
            .SelectMany(section => section.Rows
                .Select(row => (Key: "row " + row.Id, Section: (ListSection?)null, Row: (ListRow?)row))
                .Prepend((Key: "section " + section.Id, Section: section, Row: null)))
            .ToArray();
        var keys = wanted.Select(line => line.Key).ToHashSet();

        for (var i = Count - 1; i >= 0; i--)
        {
            if (!keys.Contains(this[i].Key))
            {
                RemoveAt(i);
            }
        }

        for (var i = 0; i < wanted.Length; i++)
        {
            var (key, section, row) = wanted[i];
            var at = IndexOf(key, from: i);

            if (at < 0)
            {
                var line = new ListLine(key);
                line.Show(section, row);
                Insert(i, line);
                continue;
            }

            if (at != i)
            {
                Move(at, i);
            }

            this[i].Show(section, row);
        }
    }

    private int IndexOf(string key, int from)
    {
        for (var i = from; i < Count; i++)
        {
            if (this[i].Key == key)
            {
                return i;
            }
        }

        return -1;
    }
}
