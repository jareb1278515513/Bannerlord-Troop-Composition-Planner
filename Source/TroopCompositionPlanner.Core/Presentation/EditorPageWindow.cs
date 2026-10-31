using System;

namespace TroopCompositionPlanner.Core.Presentation
{
    // Bounds UI work independently of catalog/target size. No copies or scans on page changes.
    public sealed class EditorPageWindow
    {
        public const int PageSize = 6;
        public int Count { get; private set; }
        public int PageIndex { get; private set; }
        public int PageCount => Count == 0 ? 0 : (Count - 1) / PageSize + 1;
        public int Start => PageIndex * PageSize;
        public int VisibleCount => Math.Min(PageSize, Count - Start);
        public bool CanPrevious => PageIndex > 0;
        public bool CanNext => PageIndex + 1 < PageCount;
        public void SetCount(int count, bool reset = false)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            Count = count; PageIndex = reset ? 0 : Math.Min(PageIndex, Math.Max(0, PageCount - 1));
        }
        public bool Move(int direction)
        {
            int next = Math.Max(0, Math.Min(Math.Max(0, PageCount - 1), PageIndex + Math.Sign(direction)));
            if (next == PageIndex) return false; PageIndex = next; return true;
        }
    }
}
