using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;

using Legacinator.Core;

namespace Legacinator;

internal sealed class ScanRow : Finding, INotifyPropertyChanged
{
    public ScanRow(string product, string title, FindingKind kind, string button, Func<Task> run,
        IEnumerable<string> values = null, string confirmation = null)
        : base(product, title, kind, values)
    {
        Button = button;
        Run = run;
        Confirmation = confirmation;
        Entries = Values.Select(v => new Entry(v, SelectionChanged)).ToArray();
    }

    public string Button { get; }
    public string Confirmation { get; }
    public Func<Task> Run { get; }
    public Func<string[], Task> Remove { get; set; }
    public bool IsList => Remove != null;
    public bool HasAction => Run != null;
    public bool HasDetails => Entries.Length > 0;
    public bool IsExpanded { get; set; }
    public string DetailsLabel => IsList ? "Review" : "Details";
    public string DisclosureName => $"{DetailsLabel} · {Product} · {Title}";
    public string ActionName => $"{Button} · {Product} · {Title}";
    public string CountLabel => Entries.Length == 1 ? "1 entry" : $"{Entries.Length} entries";
    public Entry[] Entries { get; }
    public string[] Selected => Entries.Where(e => e.Checked).Select(e => e.Value).ToArray();
    public bool HasSelection => Entries.Any(e => e.Checked);
    public string RemoveLabel => HasSelection ? $"Remove selected ({Selected.Length})" : "Remove selected";
    public string SelectLabel => Entries.All(e => e.Checked) ? "Deselect all" : "Select all";

    public event PropertyChangedEventHandler PropertyChanged;

    private bool _batch;

    public void SetSelection(bool value)
    {
        _batch = true;
        foreach (Entry entry in Entries) entry.Checked = value;
        _batch = false;
        SelectionChanged();
    }

    private void SelectionChanged()
    {
        if (_batch) return;
        foreach (string name in new[] { nameof(HasSelection), nameof(RemoveLabel), nameof(SelectLabel) })
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class Entry : INotifyPropertyChanged
    {
        private bool _checked;
        private readonly Action _changed;

        public Entry(string value, Action changed)
        {
            Value = value;
            _changed = changed;
        }

        public string Value { get; }
        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Checked)));
                _changed();
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }
}
