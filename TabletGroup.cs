using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TabletHighlight {
    public class TabletGroup {
        public bool enabled = true;
        public string displayName = "New Group";
        public bool drawBorder = true;
        public bool drawBox = false;
        public bool drawFill = false;
        public int minMods = -1;
        public int maxMods = -1;
        public bool matchUnique = false;
        public int priority = 0;
        public Color Color { get; set; } = Color.White;
        public List<TabletModGroup> TabletModGroups { get; set; }

        public TabletGroup() { 
            TabletModGroups = new List<TabletModGroup>();
        }

        internal static TabletGroup CreateNew(string name = "New Group")
        {
            var group = new TabletGroup();
            var count = 1;
            while (TabletHighlight.Instance.Settings.TabletGroups.Any(g => g.displayName == group.displayName)) {
                group.displayName = $"{name} {count + 1}";
                count++;
            }
            return group;
        }
    }
}
