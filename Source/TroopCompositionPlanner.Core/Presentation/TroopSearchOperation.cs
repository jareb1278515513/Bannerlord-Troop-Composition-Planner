using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Core.Presentation
{
    public sealed class TroopSearchEntry
    {
        public string Id { get; }
        public string Name { get; }
        public TroopSearchEntry(string id, string name)
        { if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException(nameof(id)); Id = id; Name = string.IsNullOrWhiteSpace(name) ? id : name; }
    }
    // One query has one finite scan. No partial results are presented as a complete search.
    public sealed class TroopSearchOperation : IDisposable
    {
        private IReadOnlyList<TroopSearchEntry> catalog;
        private readonly string query;
        private List<TroopSearchEntry> matches = new List<TroopSearchEntry>();
        private int position;
        private bool disposed;
        public bool IsCompleted { get; private set; }
        public ReadOnlyCollection<TroopSearchEntry> Results { get; private set; }
        public int ScannedCount => position;
        public TroopSearchOperation(IReadOnlyList<TroopSearchEntry> catalog, string query)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            if (query == null || query.Length > 128) throw new ArgumentException(nameof(query));
            this.query = query.Trim();
        }
        public void Advance(PlannerWorkBudget budget)
        {
            if (budget == null) throw new ArgumentNullException(nameof(budget));
            if (disposed || IsCompleted) return;
            while (position < catalog.Count && budget.TrySpend())
            {
                var entry = catalog[position++];
                if (entry != null && (entry.Id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)) matches.Add(entry);
            }
            if (position < catalog.Count) return;
            IsCompleted = true; Results = matches.AsReadOnly(); matches = null; catalog = null;
        }
        public void Dispose() { disposed = true; catalog = null; matches = null; Results = null; }
    }
}
