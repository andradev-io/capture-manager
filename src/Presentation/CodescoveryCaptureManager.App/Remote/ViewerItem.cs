using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using CodescoveryCaptureManager.Domain.Remote;

namespace CodescoveryCaptureManager.App.Remote
{
    /// <summary>
    /// One list row, updated in place when the viewer's status changes: the row (and its UI Automation peer and buttons) stays
    /// the same object, so screen readers keep their place and keyboard focus is not thrown away by a rebuild.
    /// </summary>
    internal sealed class ViewerItem : INotifyPropertyChanged
    {
        private ViewerRow _row;

        public ViewerItem(ViewerRow row) => _row = row;

        public event PropertyChangedEventHandler PropertyChanged;

        public string Id => _row.Id;
        public string Name => _row.Name;
        public RemoteViewerStatus Status => _row.Status;
        public bool IsWaiting => _row.IsWaiting;
        public bool IsAllowed => _row.IsAllowed;
        public bool CanAllow => _row.CanAllow;
        public bool ShowFullReason => _row.ShowFullReason;
        public string StatusText => _row.StatusText;
        public string AskedText => _row.AskedText;
        public string AllowName => _row.AllowName;
        public string DenyName => _row.DenyName;
        public string RemoveName => _row.RemoveName;
        public string ReasonText => _row.ReasonText;

        public override string ToString() => _row.ToString();

        private void Update(ViewerRow row)
        {
            if (_row == row) return;
            _row = row;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        }

        /// <summary>Makes <paramref name="items"/> match <paramref name="rows"/> (already in stable order): update, add, remove; nothing is rebuilt.</summary>
        public static void Sync(ObservableCollection<ViewerItem> items, IReadOnlyList<ViewerRow> rows)
        {
            var ids = rows.Select(row => row.Id).ToHashSet();
            for (var i = items.Count - 1; i >= 0; i--)
                if (!ids.Contains(items[i].Id)) items.RemoveAt(i);

            for (var i = 0; i < rows.Count; i++)
            {
                var at = -1;
                for (var j = i; j < items.Count && at < 0; j++)
                    if (items[j].Id == rows[i].Id) at = j;

                if (at < 0) items.Insert(i, new ViewerItem(rows[i]));
                else
                {
                    if (at != i) items.Move(at, i);
                    items[i].Update(rows[i]);
                }
            }
        }
    }
}
