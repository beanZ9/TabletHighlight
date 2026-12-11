using ExileCore2;
using ExileCore2.PoEMemory.Components;
using ExileCore2.PoEMemory.Elements.InventoryElements;
using ExileCore2.PoEMemory.MemoryObjects;
using ExileCore2.Shared;
using ExileCore2.Shared.Enums;
using System.Collections.Generic;
using System.Linq;

namespace TabletHighlight
{
    internal enum ItemLocation {
        Inventory = 0,
        Stash = 1,
        QuadStash = 2,
        Merchant = 3
    }
    
    internal class TabletItem {
        internal ServerInventory.InventSlotItem inventoryItem;
        internal readonly List<TabletGroup> matchedGroups = new List<TabletGroup>();
        internal readonly List<string> overlayText = new List<string>();
        internal readonly int hash;
        internal RectangleF rect;
        internal ItemLocation location;
        internal int usesLeft;
        internal bool Processed { get; private set; }
        internal bool Stale { get; set; }
        
        private readonly NormalInventoryItem _stashItem;
        private readonly Mods _mods;
        private ItemRarity _rarity;
        private int _explicitModCount;

        internal TabletItem(ServerInventory.InventSlotItem item, ItemLocation location) {
            this.inventoryItem = item;
            this.hash = item.GetHashCode();
            this._mods = item.Item.GetComponent<Mods>();
            this.rect = item.GetClientRect();
            this.location = location;
        }
        internal TabletItem(NormalInventoryItem item, ItemLocation location) {
            this._stashItem = item;
            this.hash = item.GetHashCode();
            this._mods = item.Item.GetComponent<Mods>();
            this.rect = item.GetClientRectCache;
            this.location = location;
        }

        internal void Process() {
            if (Processed) return;

            if (_mods == null) {
                Processed = true;
                return;
            }

            _explicitModCount = _mods.ExplicitMods.Count;
            _rarity = _mods.ItemRarity;

            if (location == ItemLocation.Stash) {
                if (!string.IsNullOrEmpty(_stashItem.Item.GetComponent<Base>().PublicPrice)) location = ItemLocation.Merchant;
            }

            // Get uses left from implicit
            foreach (var mod in _mods.ItemMods) {
                if (mod == null || mod.Values == null || mod.Values.Count <= 0) continue;
                if (mod.Name.EndsWith("ToMapsImplicit") && mod.Values.Count > 0) {
                    usesLeft = mod.Values.First();
                }
            }

            foreach (var tabletGroup in TabletHighlight.Instance.Settings.TabletGroups.Where(g => g.enabled)) {
                var trackedStats = new List<string>();
                if (!tabletGroup.drawBorder && !tabletGroup.drawBox && !tabletGroup.drawFill) {
                    continue;
                }
                if (tabletGroup.minMods > -1 && _explicitModCount < tabletGroup.minMods ||
                    tabletGroup.maxMods > -1 && _explicitModCount > tabletGroup.maxMods) {
                    continue;
                }
                if (!tabletGroup.matchUnique && _rarity == ItemRarity.Unique) {
                    continue;
                }
                bool matched = true;
                foreach (var modGroup in tabletGroup.TabletModGroups) {
                    int matchCount = 0;
                    foreach (var requiredMod in modGroup.Mods) {
                        if (requiredMod.Name == string.Empty) continue;
                        var itemMod = _mods.ItemMods.FirstOrDefault(m => m.Name.Equals(requiredMod.Name));
                        if (itemMod != null) {
                            int matchingValues = 0;
                            for (int i = 0; i < requiredMod.Values.Count; i++) {
                                if (itemMod.Values.Count >= i + 1 && itemMod.Values[i] >= requiredMod.Values[i]) {
                                    matchingValues++;
                                    if (requiredMod.drawInOverlay) {
                                        var text = itemMod.Values[i].ToString();
                                        if (!string.IsNullOrEmpty(requiredMod.drawPrefix)) {
                                            text = text.Insert(0, requiredMod.drawPrefix);
                                        }
                                        trackedStats.Add(text);
                                    }
                                }
                            }
                            if (matchingValues >= requiredMod.Values.Count) {
                                matchCount++;
                            }
                        }
                    }
                    matched &= matchCount >= modGroup.minCount;
                    if (!matched) { 
                        trackedStats.Clear();
                    }
                }
                if (matched) {
                    matchedGroups.Add(tabletGroup);
                    overlayText.AddRange(trackedStats);
                } else {
                    trackedStats.Clear();
                }
            }
            Processed = true;
        }
    }
}
