using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TabletHighlight {
    public class TabletModGroup {
        public string name = "New Mod Group";
        public int minCount = 1;
        public List<TabletMod> Mods { get; set; }
        
        public TabletModGroup() { 
            Mods = new List<TabletMod>();
        }
        
        internal static TabletModGroup CreateNew(TabletGroup group)
        {
            var tabletModGroup = new TabletModGroup();
            string name = "New Mod Group";
            var count = 1;
            while (group.TabletModGroups.Count(g => g.name == tabletModGroup.name) > 0) {
                tabletModGroup.name = $"{name} {count + 1}";
                count++;
            }
            return tabletModGroup;
        }

    }
}
