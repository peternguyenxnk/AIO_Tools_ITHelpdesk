using System.Collections.Generic;

namespace Optimizer {
    /// <summary>
    /// Pure sidebar group-header layout (P2, 2026-12-19): given the
    /// module key of each navigation item in display order, computes
    /// where a non-interactive group header row goes (whenever the
    /// module changes) and the Y offset of every item. SidebarNav only
    /// paints/hit-tests with these numbers, so navigation order, lazy
    /// panel loading and keyboard behaviour are untouched. Headers are
    /// derived from contiguous module runs - the tab order in
    /// MainForm.ReorderTabsForNavigation already groups modules, and
    /// Options is its own System group so no header repeats.
    /// Unit-tested via Optimizer.Tests linking this file.
    /// </summary>
    internal static class NavGroupLayout {
        internal sealed class HeaderRow {
            internal int BeforeIndex;   // item index this header precedes
            internal string Module = string.Empty;
            internal int Y;
        }

        internal sealed class Result {
            internal readonly List<HeaderRow> Headers = new List<HeaderRow>();
            internal int[] ItemY = new int[0];
            internal int ContentHeight;
        }

        internal static Result Compute(IList<string> modules, int topOffset,
            int itemHeight, int gap, int headerHeight, bool showHeaders)
        {
            Result result = new Result();
            int count = modules == null ? 0 : modules.Count;
            result.ItemY = new int[count];
            int y = topOffset;
            string previous = null;
            for (int i = 0; i < count; i++)
            {
                string module = modules[i] ?? string.Empty;
                if (showHeaders && (i == 0 || module != previous))
                {
                    result.Headers.Add(new HeaderRow
                    {
                        BeforeIndex = i,
                        Module = module,
                        Y = y
                    });
                    y += headerHeight;
                }
                result.ItemY[i] = y;
                y += itemHeight + gap;
                previous = module;
            }
            result.ContentHeight = y;
            return result;
        }
    }
}
