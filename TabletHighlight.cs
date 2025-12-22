using ExileCore2;
using ExileCore2.PoEMemory.Elements;
using ExileCore2.PoEMemory.Elements.InventoryElements;
using ExileCore2.PoEMemory.MemoryObjects;
using ExileCore2.Shared;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using RectangleF = ExileCore2.Shared.RectangleF;


namespace TabletHighlight;

public class TabletHighlight : BaseSettingsPlugin<TabletHighlightSettings> {
    internal static TabletHighlight Instance;
    internal List<CustomModGroup> CustomModGroups;
    internal IngameState InGameState => GameController.IngameState;

    private readonly Dictionary<int,TabletItem> tablets = new Dictionary<int, TabletItem>();
    private readonly DiscardedItems discardedItems = new DiscardedItems();
    private readonly Queue<ServerInventory.InventSlotItem> _pendingInventoryItems = new Queue<ServerInventory.InventSlotItem>();
    private readonly Queue<NormalInventoryItem> _pendingStashItems = new Queue<NormalInventoryItem>();

    private SyncTask<bool> _currentTask;
    private bool _processingDone;
    private bool _processing;
    private bool _isQuadTab;

    private InventoryElement _inventoryPanel;
    private StashElement _stashPanel;
    private StashElement _stashPanelGuild;
    private VendorStashTabContainer _merchantPanel;
    private StashElement _ownMerchantPanel;
    private int _lastStash;
    private int _lastStashGuild;
    private int _lastMerchant;
    private int _lastOwnMerchant;

    private bool _initialized;
    private int _batchSize;

    private TabletItem _currentTablet;

    public override bool Initialise() {
        Instance = this;

        Settings.General.ReloadCustomModGroups.OnPressed += LoadCustomModGroups;
        if (CustomModGroups == null) {
            CustomModGroups = new List<CustomModGroup>();
        }
        LoadCustomModGroups();

        Settings.DebugSettings.BatchSize.SetListValues(["36", "72", "144", "288", "576"]);
        if (string.IsNullOrEmpty(Settings.DebugSettings.BatchSize.Value)) Settings.DebugSettings.BatchSize.Value = "144";
        
        _initialized = true;
        return base.Initialise();
    }

    public override void Tick() {
        if (!_initialized) Initialise();

        _stashPanel = InGameState.IngameUi.StashElement;
        _stashPanelGuild = InGameState.IngameUi.GuildStashElement;
        _inventoryPanel = GameController.IngameState.IngameUi.InventoryPanel;
        _merchantPanel = GameController.IngameState.IngameUi.PurchaseWindowHideout.TabContainer;
        _ownMerchantPanel = GameController.IngameState.IngameUi.OfflineMerchantPanel;
        _batchSize = int.Parse(Settings.DebugSettings.BatchSize.Value);

        if(!_inventoryPanel.IsVisible && !_stashPanel.IsVisible && !_stashPanelGuild.IsVisible && !_merchantPanel.IsVisible && !_ownMerchantPanel.IsVisible) {
            tablets.Clear();
            discardedItems.Clear();
            return;
        }

        var reset = false;
        if (_stashPanel.VisibleStash != null) {
            int stashHash = _stashPanel.VisibleStash.GetHashCode();
            if (_lastStash != stashHash) reset = true;
            _lastStash = stashHash;
        }

        if (_stashPanelGuild.VisibleStash != null) {
            int stashGuildHash = _stashPanelGuild.GetHashCode();
            if (_lastStashGuild != stashGuildHash) reset = true;
            _lastStashGuild = stashGuildHash;
        }

        if (_merchantPanel.VisibleStash != null) {
            int merchantHash = _merchantPanel.GetHashCode();
            if (_lastMerchant != merchantHash) reset = true;
            _lastMerchant = merchantHash;
        }

        if (_ownMerchantPanel.VisibleStash != null) {
            int ownMerchantHash = _ownMerchantPanel.GetHashCode();
            if (_lastOwnMerchant != ownMerchantHash) reset = true;
            _lastOwnMerchant = ownMerchantHash;
        }

        if (reset) {
            tablets.Clear();
            _processingDone = false;
            _processing = false;
            _pendingInventoryItems.Clear();
            _pendingStashItems.Clear();
            _currentTask = FetchItems();
        }

        int queueSize = _pendingInventoryItems.Count + _pendingStashItems.Count;

        if (_currentTask == null && queueSize > 0 && !_processing) {
            _currentTask = ProcessQueue();
        } else if (_currentTask == null && queueSize <= 0 && tablets.Count <= 0) {
            _currentTask = FetchItems();
        }

        if (_currentTask == null && _processingDone) {
            _currentTask = RefreshTablets();
        }

        if (_currentTask != null) {
            TaskUtils.RunOrRestart(ref _currentTask, () => null);
        }
    }

    private async SyncTask<bool> FetchItems() {
        Logger.Log("Fetching items..");

        // Read inventory items
        List<Task<ServerInventory.InventSlotItem>> fetchInventoryTasks = new List<Task<ServerInventory.InventSlotItem>>();
        if (_inventoryPanel.IsVisible) {
            var inventoryItems = GameController.IngameState.ServerData.PlayerInventories[0].Inventory.InventorySlotItems;
            if (_pendingInventoryItems.Count == 0) {
                foreach (var item in inventoryItems) {
                    fetchInventoryTasks.Add(Task.Run(() => FetchItem(item, item.GetHashCode())));
                }
            }
        }

        // Read stash items
        List<Task<NormalInventoryItem>> fetchStashTasks = new List<Task<NormalInventoryItem>>();
        if (_stashPanel.IsVisible && _stashPanel.VisibleStash != null && _stashPanel.VisibleStash.VisibleInventoryItems?.Count > 0) {
            foreach (var item in _stashPanel.VisibleStash.VisibleInventoryItems) {
                if (_pendingStashItems.Count == 0) {
                    fetchStashTasks.Add(Task.Run(() => FetchItem(item, item.GetHashCode())));
                }
            }
        } else if (_stashPanelGuild.IsVisible && _stashPanelGuild != null) {
            foreach (var item in _stashPanelGuild.VisibleStash.VisibleInventoryItems) {
                if (_pendingStashItems.Count == 0) {
                    fetchStashTasks.Add(Task.Run(() => FetchItem(item, item.GetHashCode())));
                }
            }
        }

        // Read merchant items
        List<Task<NormalInventoryItem>> fetchMerchantTasks = new List<Task<NormalInventoryItem>>();
        if (_merchantPanel.IsVisible && _merchantPanel.VisibleStash != null && _merchantPanel.VisibleStash.VisibleInventoryItems?.Count > 0) {
            foreach (var item in _merchantPanel.VisibleStash.VisibleInventoryItems) {
                if (_pendingStashItems.Count == 0) {
                    fetchMerchantTasks.Add(Task.Run(() => FetchItem(item, item.GetHashCode())));
                }
            }
        }

        // Read own merchant items
        if (_ownMerchantPanel.IsVisible && _ownMerchantPanel.VisibleStash != null && _ownMerchantPanel.VisibleStash.VisibleInventoryItems?.Count > 0) {
            foreach (var item in _ownMerchantPanel.VisibleStash.VisibleInventoryItems) {
                if (_pendingStashItems.Count == 0) {
                    fetchMerchantTasks.Add(Task.Run(() => FetchItem(item, item.GetHashCode())));
                }
            }
        }

        var fetchedStashItems = await Task.WhenAll(fetchStashTasks);
        var fetchedInventoryItems = await Task.WhenAll(fetchInventoryTasks);
        var fetchedMerchantItems = await Task.WhenAll(fetchMerchantTasks);
        fetchedStashItems = fetchedStashItems.Where(x => x != null).ToArray();
        fetchedInventoryItems = fetchedInventoryItems.Where(x => x != null).ToArray();
        fetchedMerchantItems = fetchedMerchantItems.Where(x => x != null).ToArray();

        foreach (var item in fetchedMerchantItems) {
            _pendingStashItems.Enqueue(item);
        }
        foreach (var item in fetchedStashItems) {
            _pendingStashItems.Enqueue(item);
        }
        foreach (var item in fetchedInventoryItems) {
            _pendingInventoryItems.Enqueue(item);
        }

        int total = _pendingStashItems.Count + _pendingInventoryItems.Count;
        Logger.Log($"Fetchine done.. Items fetched: {total}");
        if (total > 0) {
            _processing = false;
            return true;
        }
        await Task.Delay(40);
        return true;
    }

    private ServerInventory.InventSlotItem FetchItem(ServerInventory.InventSlotItem item, int itemHash) {
        if (discardedItems.Contains(itemHash)) return null;
        if (tablets.TryGetValue(itemHash, out var tab)) {
            tab.Stale = false;
            return null;
        }
        return item;
    }
    private NormalInventoryItem FetchItem(NormalInventoryItem item, int itemHash) {
        if (discardedItems.Contains(itemHash)) return null;
        if (tablets.TryGetValue(itemHash, out var tab)) {
            tab.Stale = false;
            return null;
        }
        return item;
    }

    private async SyncTask<bool> ProcessQueue() {
        Logger.Log("Processing queue..");
        Stopwatch timer = Stopwatch.StartNew();
        _processing = true;
        _isQuadTab = IsQuadTab();

        List<Task<List<TabletItem>>> parseTasks = new List<Task<List<TabletItem>>>();
        while (_pendingInventoryItems.Count + _pendingStashItems.Count > 0) {
            int itemsTaken = 0;
            List<ServerInventory.InventSlotItem> inventoryBatch = new List<ServerInventory.InventSlotItem>();
            List<NormalInventoryItem> stashBatch = new List<NormalInventoryItem>();
            while (_pendingInventoryItems.Count > 0 && itemsTaken < _batchSize) {
                inventoryBatch.Add(_pendingInventoryItems.Dequeue());
                itemsTaken++;
            }
            if (inventoryBatch.Count > 0) {
                parseTasks.Add(Task.Run(() => ProcessBatch(inventoryBatch)));
            }
            while (_pendingStashItems.Count > 0 && itemsTaken < _batchSize) {
                stashBatch.Add(_pendingStashItems.Dequeue());
                itemsTaken++;
            }
            if (stashBatch.Count > 0) {
                parseTasks.Add(Task.Run(() => ProcessBatch(stashBatch)));
            }
        }

        var batchResults = await Task.WhenAll(parseTasks);
        var newTablets = new List<TabletItem>();

        newTablets.AddRange(batchResults
            .SelectMany(result => result)
            .Where(tab => tab != null)
            .ToArray());

        // Process tablet items
        List<Task> processTasks = new List<Task>();
        foreach (var tablet in newTablets) {
            processTasks.Add(Task.Run(() => tablet.Process()));
        }

        await Task.WhenAll(processTasks);
        foreach (var tablet in newTablets) {
            tablets.Add(tablet.hash, tablet);
        }

        timer.Stop();
        Logger.Log($"Processing queue done.. Parsed tablets: {tablets.Count}, Left in queue: {_pendingInventoryItems.Count + _pendingStashItems.Count}");
        Logger.Log($"Processing queue took {timer.ElapsedMilliseconds}ms", 5);
        if (_pendingInventoryItems.Count + _pendingStashItems.Count <= 0 && tablets.Count > 0) {
            _processingDone = true;
            return true;
        }
        _processing = false;
        return false;
    }

    private List<TabletItem> ProcessBatch(List<ServerInventory.InventSlotItem> batch) {
        Logger.Log($"Processing batch.. Size: {batch.Count}");
        List <TabletItem> parsedTablets = new List<TabletItem>(); 
        foreach (var item in batch) {
            try {
                var itemHash = item.GetHashCode();
                if (string.IsNullOrEmpty(item.Item.Metadata) || !item.Item.Metadata.Contains("TowerAugment")) {
                    discardedItems.Add(itemHash);
                    continue;
                }
                parsedTablets.Add(new TabletItem(item, ItemLocation.Inventory));
            } catch (Exception ex) {
                Logger.LogError($"Error while processing tablet: {ex})");
                continue;
            }
        }
        Logger.Log($"Batch processed.. Parsed tablets: {parsedTablets.Count}");
        return parsedTablets;
    }

    private List<TabletItem> ProcessBatch(List<NormalInventoryItem> batch) {
        Logger.Log($"Processing batch.. Size: {batch.Count}");
        List<TabletItem> parsedTablets = new List<TabletItem>();
        foreach (var item in batch) {
            try {
                var itemHash = item.GetHashCode();
                if (string.IsNullOrEmpty(item.Item.Metadata) || !item.Item.Metadata.Contains("TowerAugment")) {
                    discardedItems.Add(itemHash);
                    continue;
                }
                parsedTablets.Add(new TabletItem(item, _isQuadTab ? ItemLocation.QuadStash : ItemLocation.Stash));
            } catch (Exception ex) {
                Logger.LogError($"Error while processing tablet: {ex})");
                continue;
            }
        }
        Logger.Log($"Batch processed.. Parsed tablets: {parsedTablets.Count}");
        return parsedTablets;
    }

    private async SyncTask<bool> RefreshTablets() {
        Logger.Log("Refreshing tablets..");
        await Task.Delay(10);
        if (tablets.Count <= 0) return true;

        foreach (var tab in tablets.Values) {
            tab.Stale = true;
        }

        await FetchItems();

        var staleTablets = tablets.Keys.Where(tab => tablets[tab].Stale);
        if (staleTablets.Any()) {
            Logger.Log($"Removing {staleTablets.Count()} stale tablets");
            foreach (var staleTab in staleTablets) {
                tablets.Remove(staleTab);
            }
        }
        return true;
    }

    private bool IsQuadTab() {
        if (_stashPanel.IsVisible && _stashPanel.VisibleStash != null && _stashPanel.VisibleStash.VisibleInventoryItems != null) {
            return _stashPanel.VisibleStash.TotalBoxesInInventoryRow == 24;
        } else if (_stashPanelGuild.IsVisible && _stashPanelGuild != null) {
            return _stashPanelGuild.VisibleStash.TotalBoxesInInventoryRow == 24;
        }
        return false;
    }

    public override void Render() {
        if (!_inventoryPanel.IsVisible && !_stashPanel.IsVisible && !_stashPanelGuild.IsVisible && !_merchantPanel.IsVisible && !_ownMerchantPanel.IsVisible) return;

        var hoveredItem = GameController.IngameState.UIHover is { Address: not 0, IsValid: true } hover ? hover : null;

        foreach (var tablet in tablets.Values) {
            _currentTablet = tablet;

            if (tablet == null || !tablet.Processed) continue;

            if (hoveredItem != null && hoveredItem.Tooltip != null && hoveredItem.Entity != null) {
                var tooltip = hoveredItem.Tooltip.GetClientRectCache;
                tooltip.Inflate(-10, -10);
                if (tooltip.Intersects(tablet.rect)) {
                    continue;
                }
            }

            var bbox = tablet.rect;

            // Drawing stats text
            if (tablet != null && tablet.location != ItemLocation.QuadStash) {
                // Stats
                // SetTextScale doesn't scale well we need to change origin point or add x:y placement modifications depending on scale
                using (Graphics.SetTextScale(Settings.Graphics.FontSize.ModsFontSizeMultiplier)) {
                    Graphics.DrawText(tablet.iir.ToString(), new Vector2(bbox.Left + 5, bbox.Top + 4), ExileCore2.Shared.Enums.FontAlign.Left);
                    Graphics.DrawText(tablet.iiq.ToString(), new Vector2(bbox.Left + 5, bbox.Top + 6 + (10 * Settings.Graphics.FontSize.ModsFontSizeMultiplier)), ExileCore2.Shared.Enums.FontAlign.Left);
                    Graphics.DrawText(tablet.rarePacksPct.ToString(), new Vector2(bbox.Left + 5, bbox.Bottom - 4 - (15 * Settings.Graphics.FontSize.AffectedMapsFontSizeMultiplier)), ExileCore2.Shared.Enums.FontAlign.Left);
                }
            }

            if (Settings.General.MinUsesMerchantOnly) {
                if (tablet.usesLeft < Settings.General.MinUsesLeft.Value && tablet.location == ItemLocation.Merchant) continue;
            } else {
                if (tablet.usesLeft < Settings.General.MinUsesLeft.Value) continue;
            }

            // Drawing highlight
            if (tablet.effectiveness >= Settings.General.MinEffectiveness) {
                DrawHighlight(bbox, Settings.Graphics.QuantityHighlightColor);
            } else if (tablet.iiq >= Settings.General.MinQuantity) {
                DrawHighlight(bbox, Settings.Graphics.QuantityHighlightColor);
            } else if (tablet.rarePacksPct >= Settings.General.MinIncRareMonsters) {
                DrawHighlight(bbox, Settings.Graphics.MapIncreasedRaresColor);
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

            if (Settings.General.HighlightCraftable && tablet.mods.Identified) {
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
        rounding = _currentTablet.location == ItemLocation.QuadStash ? rounding / 2 : rounding;
        int innerX = (int)rect.X + 1 + (int)(0.5 * rounding);
        int innerY = (int)rect.Y + 1 + (int)(0.5 * rounding);
        int innerWidth = (int)rect.Width - 1 - rounding;
        int innerHeight = (int)rect.Height - 1 - rounding;
        RectangleF scaledBox = new RectangleF(innerX, innerY, innerWidth, innerHeight);
        Graphics.DrawBox(scaledBox, color, rounding);
    }
}
