using ExileCore2;
using ExileCore2.PoEMemory.Components;
using ExileCore2.PoEMemory.Elements.InventoryElements;
using ExileCore2.PoEMemory.MemoryObjects;
using ExileCore2.Shared;
using ExileCore2.Shared.Enums;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace TabletHighlight
{
    internal enum ItemLocation {
        Inventory = 0,
        Stash = 1
    }

    internal class TabletType {
        internal static readonly string Irradiated = "Precursor Tablet";
        internal static readonly string Breach = "Breach Precursor Tablet";
        internal static readonly string Delirium = "Delirium Precursor Tablet";
        internal static readonly string Ritual = "Ritual Precursor Tablet";
        internal static readonly string Expedition = "Expedition Precursor Tablet";
        internal static readonly string Boss = "Overseer Precursor Tablet";
        internal static readonly List<string> All = new List<string> { Irradiated, Breach, Delirium, Ritual, Expedition, Boss };
    }

    internal class TabletItem {
        internal ServerInventory.InventSlotItem inventoryItem;
        internal NormalInventoryItem stashItem;
        internal Base baseComponent;
        internal Mods mods;
        internal long memAddress;
        internal string tabletType;
        internal RectangleF rect;
        internal Vector2 slot;
        internal ItemLocation location;
        internal int groupMatch = 0;
        internal int iir;
        internal int iiq;
        internal int imq;
        internal int explicitModCount;
        internal ItemRarity rarity;
        internal int affectedMaps;
        internal bool aboveThreshold;
        internal bool Processed { get; private set; }
        internal bool Stale { get; set; }

        internal TabletItem(ServerInventory.InventSlotItem item, ItemLocation location) {
            this.inventoryItem = item;
            this.memAddress = item.Address;
            this.baseComponent = item.Item.GetComponent<Base>();
            this.mods = item.Item.GetComponent<Mods>();
            this.rect = item.GetClientRect();
            this.location = location;
            this.slot = inventoryItem.InventoryPosition;
        }
        internal TabletItem(NormalInventoryItem item, ItemLocation location) {
            this.stashItem = item;
            this.memAddress = item.Address;
            this.baseComponent = item.Item.GetComponent<Base>();
            this.mods = item.Item.GetComponent<Mods>();
            this.rect = item.GetClientRectCache;
            this.location = location;
            this.slot = stashItem.Position;
        }

        internal RectangleF UpdatePosition() {
            if (inventoryItem != null) {
                rect = inventoryItem.GetClientRect();
            }
            if (stashItem != null) {
                rect = stashItem.GetClientRectCache;
            }
            return rect;
        }

        internal void Process() {
            if (Processed) return;

            explicitModCount = mods.ExplicitMods.Count;
            rarity = mods.ItemRarity;

            // Iterate through mods
            foreach (var mod in mods.ItemMods) {
                if (mod == null || mod.Values == null || mod.Values.Count <= 0) continue;
                var value = mod.Values[0];

                // Find mods
                switch (mod.Name) {
                    case "TowerDroppedItemRarityIncrease":
                        iir += value;
                        break;
                    case "TowerDroppedItemQuantityIncrease":
                        iiq += value;
                        break;
                    case "TowerMapDroppedMapsIncrease":
                        imq += value;
                        break;
                    case "TowerAddIrradiatedToMapsImplicit":
                        affectedMaps += value;
                        break;
                    case "TowerAddBreachToMapsImplicit":
                        affectedMaps += value;
                        break;
                    case "TowerAddDeliriumToMapsImplicit":
                        affectedMaps += value;
                        break;
                    case "TowerAddRitualToMapsImplicit":
                        affectedMaps += value;
                        break;
                    case "TowerAddExpeditionToMapsImplicit":
                        affectedMaps += value;
                        break;
                    case "TowerAddMapBossesToMapsImplicit":
                        affectedMaps += value;
                        break;
                }
            }

            foreach (var group in TabletHighlight.Instance.CustomModGroups) {
                if (group.Match(this)) {
                    groupMatch = TabletHighlight.Instance.CustomModGroups.IndexOf(group) + 1;
                }
            }

            // Check if min affected maps is met
            if (baseComponent.Name == TabletType.Irradiated && affectedMaps >= TabletHighlight.Instance.Settings.General.MinIrradiatedMaps) {
                aboveThreshold = true;
            } else if (baseComponent.Name == TabletType.Breach && affectedMaps >= TabletHighlight.Instance.Settings.General.MinBreachMaps) {
                aboveThreshold = true;
            } else if (baseComponent.Name == TabletType.Delirium && affectedMaps >= TabletHighlight.Instance.Settings.General.MinDeliriumMaps) {
                aboveThreshold = true;
            } else if (baseComponent.Name == TabletType.Ritual && affectedMaps >= TabletHighlight.Instance.Settings.General.MinRitualMaps) {
                aboveThreshold = true;
            } else if (baseComponent.Name == TabletType.Expedition && affectedMaps >= TabletHighlight.Instance.Settings.General.MinExpeditionMaps) {
                aboveThreshold = true;
            } else if (baseComponent.Name == TabletType.Boss && affectedMaps >= TabletHighlight.Instance.Settings.General.MinBossMaps) {
                aboveThreshold = true;
            }

            Processed = true;
        }

        internal bool IsValid() {
            if (mods == null || mods.ItemMods == null) return false;
            if (inventoryItem != null
                && inventoryItem.Item != null
                && inventoryItem.Item.IsValid 
                && TabletHighlight.Instance.GameController.IngameState.IngameUi.InventoryPanel.IsVisible 
                && inventoryItem.InventoryPosition == slot) {
                return true;
            }
            if (stashItem != null && stashItem.IsVisible
                && stashItem.IndexInParent != null
                && stashItem.Item.IsValid
                && stashItem.IsVisibleLocal
                && stashItem.Position == slot) {
                return true;
            }
            return false;
        }
    }
}
