using ExileCore2.PoEMemory.Components;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TabletHighlight {
    internal class CustomModGroup {
        internal List<string> Mods;

        internal CustomModGroup(List<string> mods) {
            Mods = mods;
        }

        internal bool Match(TabletItem tablet) {
            if (Mods.Count <= 0) return false;
            return Mods.Any(mod => tablet.mods.ItemMods.Any(tabletMod => tabletMod.DisplayName.Contains(mod, StringComparison.OrdinalIgnoreCase)));
        }
    }
}
