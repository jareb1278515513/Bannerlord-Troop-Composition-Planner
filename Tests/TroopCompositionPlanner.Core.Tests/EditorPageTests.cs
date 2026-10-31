using System;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static void RegisterEditorPageTests()
        {
            Test("UI01 dropdown pages expose six direct choices and a partial last page", () => {
                var p = new EditorPageWindow(); p.SetCount(14); Equal(6, p.VisibleCount); Equal(3, p.PageCount);
                True(p.Move(1)); Equal(6, p.Start); True(p.Move(1)); Equal(12, p.Start); Equal(2, p.VisibleCount); True(!p.Move(1));
            });
            Test("UI02 empty search never creates placeholder choices or negative pages", () => {
                var p = new EditorPageWindow(); p.SetCount(0); Equal(0, p.PageCount); Equal(0, p.VisibleCount); True(!p.CanNext && !p.CanPrevious); True(!p.Move(-1));
            });
            Test("UI03 removing targets clamps the current page and query changes reset it", () => {
                var p = new EditorPageWindow(); p.SetCount(13); p.Move(1); p.Move(1); p.SetCount(6); Equal(0, p.PageIndex); Equal(6, p.VisibleCount);
                p.SetCount(100); p.Move(1); p.SetCount(100, true); Equal(0, p.Start);
            });
            Test("UI04 large catalogs do not expand visible rows or overflow page math", () => {
                var p = new EditorPageWindow(); p.SetCount(int.MaxValue); Equal(357913942, p.PageCount); Equal(6, p.VisibleCount);
                for (int i = 0; i < 10000; i++) p.Move(1); Equal(60000, p.Start); Equal(6, p.VisibleCount);
            });
            Test("UI05 stale empty results and invalid counts cannot retain old pages", () => {
                var p = new EditorPageWindow(); p.SetCount(10000); p.Move(int.MaxValue); Equal(1, p.PageIndex);
                p.SetCount(0); Equal(0, p.Start); Equal(0, p.VisibleCount); Throws<ArgumentOutOfRangeException>(() => p.SetCount(-1));
            });
        }
    }
}
