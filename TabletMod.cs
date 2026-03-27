using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TabletHighlight {
    public class TabletMod {
        public string Name { get; set; } = string.Empty;
        public bool drawInOverlay = false;
        public string drawPrefix = string.Empty;
        public List<int> Values { get; set; }
    }
}
