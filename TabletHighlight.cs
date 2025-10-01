using ExileCore2;
using ExileCore2.PoEMemory.Components;
using ExileCore2.PoEMemory.MemoryObjects;
using System.Linq;
using System.Numerics;
using System.Drawing;
using System;
using System.Collections.Generic;
using RectangleF = ExileCore2.Shared.RectangleF;
using ExileCore2.Shared.Nodes;
using ExileCore2.PoEMemory.Elements.InventoryElements;
using Microsoft.VisualBasic.Logging;
using System.Diagnostics.Eventing.Reader;
using ExileCore2.Shared;
using System.Threading.Tasks;


namespace TabletHighlight;

public class TabletHighlight : BaseSettingsPlugin<TabletHighlightSettings> {
    internal static TabletHighlight Instance;
    internal List<CustomModGroup> CustomModGroups;
    internal IngameState InGameState => GameController.IngameState;
    private readonly List<TabletItem> tablets = new List<TabletItem>();

    private SyncTask<bool> _currentTask;
    private SyncTask<bool> _secondaryTask;
    private Queue<ServerInventory.InventSlotItem> _pendingInventoryItems = new Queue<ServerInventory.InventSlotItem>();
    private Queue<NormalInventoryItem> _pendingStashItems = new Queue<NormalInventoryItem>();
    private bool _isQuadTab;

    public override bool Initialise()
    {
        Instance = this;
        Settings.General.ReloadCustomModGroups.OnPressed += LoadCustomModGroups;
        if (CustomModGroups == null) {
            CustomModGroups = new List<CustomModGroup>();
        }
        LoadCustomModGroups();
        return base.Initialise();
    }

    public override void Tick() {
        if (_currentTask == null && _pendingInventoryItems.Count + _pendingStashItems.Count <= 0) {
            _currentTask = FetchItems();
        } else if (_pendingInventoryItems.Count + _pendingStashItems.Count > 0) {
            _currentTask = ProcessQueue(10);
        }
        if (_secondaryTask == null) {
            _secondaryTask = RefreshTablets();
        }

        if (_currentTask != null) {
            TaskUtils.RunOrRestart(ref _currentTask, () => null);
        }
        if (_secondaryTask != null) {
            TaskUtils.RunOrRestart(ref _secondaryTask, () => null);
        }
    }

    private async SyncTask<bool> FetchItems() {
        var stashPanel = InGameState.IngameUi.StashElement;
        var stashPanelGuild = InGameState.IngameUi.GuildStashElement;

        _isQuadTab = false;

        // Read stash items
        if (stashPanel.IsVisible && stashPanel.VisibleStash != null && stashPanel.VisibleStash.VisibleInventoryItems != null) {
            if (stashPanel.VisibleStash.TotalBoxesInInventoryRow == 24) {
                _isQuadTab = true;
            }
            if (_pendingStashItems.Count == 0) {
                foreach (var item in stashPanel.VisibleStash.VisibleInventoryItems) {
                    if (tablets.Any(tab => tab.memAddress == item.Address)) continue;
                    _pendingStashItems.Enqueue(item);
                }
            }
        } else if (stashPanelGuild.IsVisible && stashPanelGuild != null) {
            if (stashPanelGuild.VisibleStash.TotalBoxesInInventoryRow == 24) {
                _isQuadTab = true;
            }
            if (_pendingStashItems.Count == 0) {
                foreach (var item in stashPanelGuild.VisibleStash.VisibleInventoryItems) {
                    if (tablets.Any(tab => tab.memAddress == item.Address)) continue;
                    _pendingStashItems.Enqueue(item);
                }
            }
        }

        // Read inventory items
        if (GameController.IngameState.IngameUi.InventoryPanel.IsVisible) {
            var inventoryItems = GameController.IngameState.ServerData.PlayerInventories[0].Inventory.InventorySlotItems;
            if (_pendingInventoryItems.Count == 0) {
                foreach (var item in inventoryItems) {
                    if (tablets.Any(tab => tab.memAddress == item.Address)) continue;
                    _pendingInventoryItems.Enqueue(item);
                }
            }
        }

        if (_pendingInventoryItems.Count + _pendingStashItems.Count > 0) {
            return true;
        }
        await Task.Delay(100);
        return true;
    }

    private async SyncTask<bool> ProcessQueue(int batchSize) {

        // Add items
        int itemsTaken = 0;
        while (_pendingInventoryItems.Count > 0 && itemsTaken < batchSize) {
            AddInventoryItem(_pendingInventoryItems.Dequeue());
            itemsTaken++;
        }
        while (_pendingStashItems.Count > 0 && itemsTaken < batchSize) {
            AddStashItem(_pendingStashItems.Dequeue());
            itemsTaken++;
        }

        // Process tablet items
        foreach (var tablet in tablets) {
            tablet.Process();
        }

        await Task.Delay(5);
        return true;
    }

    private async SyncTask<bool> RefreshTablets() {
        if (tablets.Count <= 0) return true;

        foreach (var tab in tablets) {
            if (tab.IsValid()) {
                tab.Stale = false;
            } else {
                tab.Stale = true;
            }
        }

        var staleTablets = tablets.Where(tab => tab.Stale);
        if (staleTablets.Count() > 0) {
            DebugWindow.LogMsg($"Removing {staleTablets.Count()} stale tablets");
            tablets.RemoveAll(tab => staleTablets.Contains(tab));
        }
        await Task.Delay(100);
        return true;
    }

    private async SyncTask<bool> AddItems() {
        foreach (var tab in tablets) {
            tab.Stale = true;
        }

        var stashPanel = InGameState.IngameUi.StashElement;
        var stashPanelGuild = InGameState.IngameUi.GuildStashElement;

        _isQuadTab = false;

        // Read stash items
        if (stashPanel.IsVisible && stashPanel.VisibleStash != null) {
            if (stashPanel.VisibleStash.VisibleInventoryItems == null) {
                return true;
            }
            if (stashPanel.VisibleStash.TotalBoxesInInventoryRow == 24) {
                _isQuadTab = true;
            }
            if (_pendingStashItems.Count == 0) {
                foreach (var item in stashPanel.VisibleStash.VisibleInventoryItems) {
                    _pendingStashItems.Enqueue(item);
                    //AddStashItem(item);
                }
            }
        } else if (stashPanelGuild.IsVisible && stashPanelGuild != null) {
            if (stashPanelGuild.VisibleStash.TotalBoxesInInventoryRow == 24) {
                _isQuadTab = true;
            }
            if (_pendingStashItems.Count == 0) {
                foreach (var item in stashPanelGuild.VisibleStash.VisibleInventoryItems) {
                    _pendingStashItems.Enqueue(item);
                    //AddStashItem(item);
                }
            }
        }

        // Read inventory items
        if (GameController.IngameState.IngameUi.InventoryPanel.IsVisible) {
            var inventoryItems = GameController.IngameState.ServerData.PlayerInventories[0].Inventory.InventorySlotItems;
            if (_pendingInventoryItems.Count == 0) {
                foreach (var item in inventoryItems) {
                    _pendingInventoryItems.Enqueue(item);
                    //AddInventoryItem(item);
                }
            }
        }

        // Add items
        int itemsTaken = 0;
        while (_pendingInventoryItems.Count > 0 && itemsTaken < 100) {
            AddInventoryItem(_pendingInventoryItems.Dequeue());
            itemsTaken++;
        }
        while (_pendingStashItems.Count > 0 && itemsTaken < 100) {
            AddStashItem(_pendingStashItems.Dequeue());
            itemsTaken++;
        }

        // Process tablet items
        foreach (var tablet in tablets) {
            tablet.Process();
        }

        // Remove stale tablet items
        var staleTablets = tablets.Where(tab => tab.Stale);
        if (staleTablets.Count() > 0) {
            DebugWindow.LogMsg($"Removing {staleTablets.Count()} stale tablets");
            tablets.RemoveAll(tab => staleTablets.Contains(tab));
        }

        await Task.Delay(20);
        return true;
    }

    public override void Render() {
        //if (!_processingDone) return;

        var hoveredItemTooltip = GameController.IngameState.UIHoverElement.Tooltip is { Address: not 0, IsValid: true } hover ? hover : null;

        foreach (var tablet in tablets) {
            if (hoveredItemTooltip != null) {
                var tooltip = hoveredItemTooltip.GetClientRectCache;
                tooltip.Inflate(-10, -10);
                if (tooltip.Intersects(tablet.rect)) continue;
            }

            if (tablet.Stale || !tablet.Processed) continue;

            //var bbox = tablet.UpdatePosition();
            var bbox = tablet.rect;

            // Drawing stats text
            if (tablet != null && tablet.location == ItemLocation.Inventory || (tablet.location == ItemLocation.Stash && !_isQuadTab)) {

                // Stats
                // SetTextScale doesn't scale well we need to change origin point or add x:y placement modifications depending on scale
                using (Graphics.SetTextScale(Settings.Graphics.FontSize.ModsFontSizeMultiplier)) {
                    Graphics.DrawText(tablet.iir.ToString(), new Vector2(bbox.Left + 5, bbox.Top + 4), ExileCore2.Shared.Enums.FontAlign.Left);
                    Graphics.DrawText(tablet.iiq.ToString(), new Vector2(bbox.Left + 5, bbox.Top + 6 + (10 * Settings.Graphics.FontSize.ModsFontSizeMultiplier)), ExileCore2.Shared.Enums.FontAlign.Left);
                    Graphics.DrawText(tablet.imq.ToString(), new Vector2(bbox.Left + 5, bbox.Bottom - 4 - (15 * Settings.Graphics.FontSize.AffectedMapsFontSizeMultiplier)), ExileCore2.Shared.Enums.FontAlign.Left);
                }

                // number of maps affected
                // SetTextScale doesn't scale well we need to change origin point or add x:y placement modifications depending on scale
                using (Graphics.SetTextScale(Settings.Graphics.FontSize.AffectedMapsFontSizeMultiplier)) {
                    Graphics.DrawText(tablet.affectedMaps.ToString(), new Vector2(bbox.Right - 5, bbox.Top + 4), ExileCore2.Shared.Enums.FontAlign.Right);
                }
            }

            if (tablet == null || tablet.baseComponent == null || !tablet.aboveThreshold) continue;

            // Drawing highlight
            if (tablet.iiq >= Settings.General.MinQuantity) {
                DrawHighlight(bbox, Settings.Graphics.QuantityHighlightColor);
            } else if (tablet.iir >= Settings.General.MinRarity) {
                DrawHighlight(bbox, Settings.Graphics.RarityHighlightColor);
            } else if (tablet.imq >= Settings.General.MinMapQuantity) {
                DrawHighlight(bbox, Settings.Graphics.MapQuantityHighlightColor);
            } else if (tablet.groupMatch == 1) {
                DrawHighlight(bbox, Settings.Graphics.CustomGroup1HighlightColor);
            } else if (tablet.groupMatch == 2) {
                DrawHighlight(bbox, Settings.Graphics.CustomGroup2HighlightColor);
            } else if (tablet.groupMatch == 3) {
                DrawHighlight(bbox, Settings.Graphics.CustomGroup3HighlightColor);
            }

            if (Settings.General.HighlightCraftable) {
                if (tablet.explicitModCount < 2 && tablet.rarity != ExileCore2.Shared.Enums.ItemRarity.Unique) {
                    DrawCraftableHighlight(bbox, Settings.Graphics.CraftHighlightColor);
                }
                if (tablet.explicitModCount < 1 && tablet.rarity != ExileCore2.Shared.Enums.ItemRarity.Unique) {
                    DrawCraftableHighlight(bbox, Settings.Graphics.CraftHighlightColor);
                    DrawCraftableHighlight(bbox, Settings.Graphics.CraftHighlightColor);
                }
            }
        }
    }

    private void AddInventoryItem(ServerInventory.InventSlotItem item) {
        try {
            if (!item.Item.IsValid || string.IsNullOrEmpty(item.Item.Metadata) || !item.Item.Metadata.Contains("TowerAugment")) {
                return;
            }
            var existingTab = tablets.FirstOrDefault(tab => tab.memAddress == item.Address);
            if (existingTab != null && existingTab.Processed && existingTab.IsValid()) {
                existingTab.Stale = false;
                return;
            }
            tablets.Add(new TabletItem(item, ItemLocation.Inventory));
        } catch (Exception ex) {
            Logger.Log.Warning($"Could not add tablet due to {ex})");
        }
    }

    private void AddStashItem(NormalInventoryItem item) {
        try {
            if (!item.Item.IsValid || !item.IsVisible || string.IsNullOrEmpty(item.Item.Metadata) || !item.Item.Metadata.Contains("TowerAugment")) {
                return;
            }
            var existingTab = tablets.FirstOrDefault(tab => tab.memAddress == item.Address);
            if (existingTab != null && existingTab.Processed && existingTab.IsValid()) {
                existingTab.Stale = false;
                return;
            }
            tablets.Add(new TabletItem(item, ItemLocation.Stash));
        } catch (Exception ex) {
            Logger.Log.Warning($"Could not add tablet due to {ex})");
        }
    }

    private static List<string> ParseModifiers(string input) {
        List<string> mods = new List<string>();
        List<string> parsedInput = input
            .Split(",")
            .Select(x => x.Trim().ToLower())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
        if (parsedInput != null && parsedInput.Count > 0) {
            mods = parsedInput;
        }
        return mods;
    }

    private void LoadCustomModGroups() {
        CustomModGroups.Clear();
        CustomModGroups.Add(new CustomModGroup(ParseModifiers(Settings.General.CustomModGroup1.Value)));
        CustomModGroups.Add(new CustomModGroup(ParseModifiers(Settings.General.CustomModGroup2.Value)));
        CustomModGroups.Add(new CustomModGroup(ParseModifiers(Settings.General.CustomModGroup3.Value)));
    }

    private void DrawHighlight(RectangleF rect, Color color) {
        switch (Settings.Graphics.HighlightStyle) {
            case 1:
                DrawBorderHighlight(rect, color, Settings.Graphics.BorderThickness);
                break;
            case 2:
                DrawBoxHighlight(rect, color, Settings.Graphics.BannedBoxRounding.Value);
                break;
        }
    }
    private void DrawCraftableHighlight(RectangleF rect, Color color) {
        switch (Settings.Graphics.CraftHighlightStyle) {
            case 1:
                DrawBorderHighlight(rect, color, Settings.Graphics.CraftBorderThickness);
                break;
            case 2:
                DrawBoxHighlight(rect, color, Settings.Graphics.CraftBannedBoxRounding.Value);
                break;
        }
    }

    private void DrawBorderHighlight(RectangleF rect, Color color, int thickness)
    {
        int scale = thickness - 1;
        int innerX = (int)rect.X + 1 + (int)(0.5 * scale);
        int innerY = (int)rect.Y + 1 + (int)(0.5 * scale);
        int innerWidth = (int)rect.Width - 1 - scale;
        int innerHeight = (int)rect.Height - 1 - scale;
        RectangleF scaledFrame = new RectangleF(innerX, innerY, innerWidth, innerHeight);
        Graphics.DrawFrame(scaledFrame, color, thickness);
    }

    private void DrawBoxHighlight(RectangleF rect, Color color, int rounding)
    {
        rounding = _isQuadTab ? rounding / 2 : rounding;
        int innerX = (int)rect.X + 1 + (int)(0.5 * rounding);
        int innerY = (int)rect.Y + 1 + (int)(0.5 * rounding);
        int innerWidth = (int)rect.Width - 1 - rounding;
        int innerHeight = (int)rect.Height - 1 - rounding;
        RectangleF scaledBox = new RectangleF(innerX, innerY, innerWidth, innerHeight);
        Graphics.DrawBox(scaledBox, color, rounding);
    }
}
