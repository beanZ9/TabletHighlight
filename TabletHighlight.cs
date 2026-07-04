using ExileCore2;
using ExileCore2.PoEMemory.Components;
using ExileCore2.PoEMemory.Elements;
using ExileCore2.PoEMemory.Elements.InventoryElements;
using ExileCore2.PoEMemory.MemoryObjects;
using ExileCore2.PoEMemory.Models;
using ExileCore2.Shared;
using ExileCore2.Shared.Enums;
using ExileCore2.Shared.Helpers;
using ImGuiNET;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using ExileCore2.PoEMemory;
using RectangleF = ExileCore2.Shared.RectangleF;


namespace TabletHighlight;

public class TabletHighlight : BaseSettingsPlugin<TabletHighlightSettings> {
    internal static TabletHighlight Instance;
    private static readonly int[] FragmentsStashSubTabsRootPath = { 1, 0, 0, 0, 1 };
    private static readonly int[] FragmentsStashVisibleItemsPath = { 0, 0 };
    private const int FragmentsStashSubTabCount = 6;
    private static bool _isTabletGroupEditorTab = true;
    private IngameState InGameState => GameController.IngameState;

    internal readonly Dictionary<int,TabletItem> tablets = new Dictionary<int, TabletItem>();
    internal readonly DiscardedItems discardedItems = new DiscardedItems();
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
    private int _lastIdentityHash;
    private int _lastContentHash;
    private bool _hasIdentityBaseline;
    private bool _contentRescanPending;
    private long _lastContentScanMs;

    private bool _initialized;
    private int _batchSize;

    private TabletItem _currentTablet;

    internal bool inspectWindowOpen;
    internal Entity inspectItem;

    public override bool Initialise() {
        Instance = this;

        Settings.DebugSettings.BatchSize.SetListValues(["36", "72", "144", "288", "576"]);
        if (string.IsNullOrEmpty(Settings.DebugSettings.BatchSize.Value)) Settings.DebugSettings.BatchSize.Value = "144";

        if (Settings.FirstUse) {
            Settings.TabletGroups = TabletHighlightGui.CreateDefaults();
            Settings.FirstUse.Value = false;
        }
        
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
            _pendingInventoryItems.Clear();
            _pendingStashItems.Clear();
            _currentTask = null;
            _processingDone = false;
            _processing = false;
            _lastIdentityHash = 0;
            _lastContentHash = 0;
            _hasIdentityBaseline = false;
            _contentRescanPending = false;
            _lastContentScanMs = 0;
            return;
        }

        var now = Environment.TickCount64;
        var identityHash = GetVisibleIdentityHash();
        var contentHash = GetVisibleContentSignature();
        var identityChanged = !_hasIdentityBaseline || identityHash != _lastIdentityHash;

        if (identityChanged) {
            _lastContentHash = contentHash;
        } else if (contentHash != _lastContentHash) {
            if (now - _lastContentScanMs >= Settings.DebugSettings.RescanDebounceFloorMs.Value) {
                _contentRescanPending = true;
                _lastContentHash = contentHash;
                _lastContentScanMs = now;
            }
        }

        _lastIdentityHash = identityHash;
        _hasIdentityBaseline = true;

        if (identityChanged) {
            _contentRescanPending = false; // the full rescan below supersedes any incremental one owed
            var resetKeys = tablets.Values.Where(x => x.location != ItemLocation.Inventory).Select(x => x.hash).ToList();
            foreach (var key in resetKeys) {
                tablets.Remove(key);
            }
            _processingDone = false;
            _processing = false;
            _pendingInventoryItems.Clear();
            _pendingStashItems.Clear();
            _currentTask = FetchItems();
        }

        int queueSize = _pendingInventoryItems.Count + _pendingStashItems.Count;

        if (_currentTask == null && queueSize > 0 && !_processing) {
            _currentTask = ProcessQueue();
        }

        if (_currentTask == null && _contentRescanPending && _processingDone) {
            _contentRescanPending = false;
            _currentTask = RefreshTablets();
        }

        if (_currentTask != null) {
            TaskUtils.RunOrRestart(ref _currentTask, () => null);
        }
    }

    private int GetVisibleIdentityHash() {
        var hash = new HashCode();
        hash.Add(_inventoryPanel?.IsVisible ?? false);
        AddStashPanelIdentity(ref hash, _stashPanel);
        AddStashPanelIdentity(ref hash, _stashPanelGuild);
        AddStashPanelIdentity(ref hash, _ownMerchantPanel);
        hash.Add(_merchantPanel?.IsVisible ?? false);
        hash.Add(_merchantPanel?.VisibleStash?.GetHashCode() ?? 0);
        return hash.ToHashCode();
    }

    private static void AddStashPanelIdentity(ref HashCode hash, StashElement panel) {
        var visible = panel is { IsValid: true, IsVisible: true };
        hash.Add(visible);
        if (!visible) return;

        hash.Add(panel.VisibleStash?.GetHashCode() ?? 0);
        hash.Add(panel.IndexVisibleStash);
        hash.Add(FindVisibleFragmentsItemsContainer(panel)?.GetHashCode() ?? 0);
    }

    private static readonly InventorySlotE[] TrackedContentInventSlots = {
        InventorySlotE.StashInventoryId,
        InventorySlotE.MainInventory1,
        InventorySlotE.ExpandedInventory1,
    };

    private int GetVisibleContentSignature() {
        var candidates = GetTrackedInventoryCandidates(GameController.IngameState.ServerData);
        return HashCode.Combine(SumTrackedServerRequestCounters(candidates));
    }

    private static long SumTrackedServerRequestCounters(IReadOnlyList<ServerInventory> candidates) {
        long sum = 0;
        try {
            foreach (var candidate in candidates) sum += candidate.ServerRequestCounter;
        } catch {
            // Ignore transient reads.
        }
        return sum;
    }

    private static List<ServerInventory> GetTrackedInventoryCandidates(ServerData serverData) {
        var result = new List<ServerInventory>();
        try {
            AddTrackedInventories(serverData.PlayerInventories, result);
            AddTrackedInventories(serverData.GuildInventories, result);
            AddTrackedInventories(serverData.NPCInventories, result);
        } catch {
            // Ignore transient reads.
        }
        return result;
    }

    private static void AddTrackedInventories(IList<InventoryHolder> holders, List<ServerInventory> result) {
        if (holders == null) return;
        foreach (var holder in holders) {
            if (holder?.Inventory is { } inventory && Array.IndexOf(TrackedContentInventSlots, inventory.InventSlot) >= 0) {
                result.Add(inventory);
            }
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
        if (_stashPanel.IsVisible && _stashPanel.VisibleStash != null) {
            foreach (var item in GetVisibleStashItems(_stashPanel)) {
                if (_pendingStashItems.Count == 0) {
                    fetchStashTasks.Add(Task.Run(() => FetchItem(item, item.GetHashCode())));
                }
            }
        } else if (_stashPanelGuild.IsVisible && _stashPanelGuild != null) {
            foreach (var item in GetVisibleStashItems(_stashPanelGuild)) {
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
        Logger.Log($"Fetching done.. Items fetched: {total}");
        if (total > 0) {
            _processing = false;
            return true;
        }
        await Task.Delay(40);
        return true;
    }

    private static IEnumerable<NormalInventoryItem> GetVisibleStashItems(StashElement stashPanel) {
        if (stashPanel?.VisibleStash == null) yield break;

        // temporary workaround for fragments tab until it's mapped correctly in core
        if (stashPanel.VisibleStash.InvType == InventoryType.BreachStash) {
            foreach (var item in GetVisibleFragmentsStashItems(stashPanel)) yield return item;
            yield break;
        }

        var visibleItems = stashPanel.VisibleStash.VisibleInventoryItems;
        if (visibleItems == null) yield break;

        foreach (var item in visibleItems) {
            if (item != null) yield return item;
        }
    }

    private static Element FindVisibleFragmentsItemsContainer(StashElement stashPanel) {
        if (stashPanel == null || stashPanel.Address == 0 ||
            stashPanel.VisibleStash?.InvType != InventoryType.BreachStash) {
            return null;
        }

        var subTabsRoot = TryGetChildByPath(stashPanel.StashInventoryPanel, FragmentsStashSubTabsRootPath);
        if (subTabsRoot == null) return null;

        for (var i = 0; i < FragmentsStashSubTabCount; i++) {
            var subTab = TryGetChildAt(subTabsRoot, i);
            if (subTab?.IsVisible == true) {
                return TryGetChildByPath(subTab, FragmentsStashVisibleItemsPath);
            }
        }

        return null;
    }

    private static IEnumerable<NormalInventoryItem> GetVisibleFragmentsStashItems(StashElement stashPanel) {
        var itemsContainer = FindVisibleFragmentsItemsContainer(stashPanel);
        if (itemsContainer == null) yield break;

        IEnumerable<Element> children;
        try {
            children = itemsContainer.Children ?? [];
        } catch {
            yield break;
        }

        foreach (var child in children) {
            NormalInventoryItem item;
            try {
                if (child is not { Address: not 0, IsVisible: true }) continue;
                var entity = child.Entity;
                if (entity == null || !entity.IsValid || !entity.HasComponent<RenderItem>()) continue;
                item = child.AsObject<NormalInventoryItem>();
                if (item?.Item == null || item.Item.Address == 0 || !item.Item.IsValid) continue;
            } catch {
                continue;
            }

            yield return item;
        }
    }

    private static Element TryGetChildByPath(Element root, IReadOnlyList<int> path) {
        var current = root;
        foreach (var index in path) {
            current = TryGetChildAt(current, index);
            if (current == null) return null;
        }

        return current;
    }

    private static Element TryGetChildAt(Element element, int index) {
        if (element == null || element.Address == 0 || index < 0) return null;

        try {
            var i = 0;
            foreach (var child in element.Children) {
                if (i == index) return child;
                i++;
            }
        } catch {
            return null;
        }

        return null;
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
        if (_pendingInventoryItems.Count + _pendingStashItems.Count <= 0) {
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

        foreach (var tab in tablets.Values) {
            tab.Stale = true;
        }

        await FetchItems();

        var staleTablets = tablets.Keys.Where(tabHash => tablets[tabHash].Stale).ToList();
        if (staleTablets.Count != 0) {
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
        hoveredItem = GameController.IngameState.UIHoverTooltip is { Address: not 0, IsValid: true } tooltipHover ? tooltipHover : hoveredItem;

        if (Input.IsKeyDown(Settings.General.InspectKey.Value.Key) && hoveredItem != null && 
            hoveredItem.IsValid && hoveredItem.Entity.TryGetComponent<Mods>(out var _) &&
            hoveredItem.Entity.Path.Contains("/TowerAugment/")) {
            if (!inspectWindowOpen) {
                inspectWindowOpen = true;
            }
            inspectItem = hoveredItem.Entity;
            TabletHighlightGui.ResetInspectWindow();
        }
        
        TabletHighlightGui.DrawInspectWindow(this);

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

            // Drawing overlay stats
            if (tablet != null && tablet.location != ItemLocation.QuadStash) {
                using (Graphics.SetTextScale(Settings.Graphics.ModsFontSizeMultiplier)) {
                    if (tablet.overlayText.Count > 0) {
                        Graphics.DrawText(string.Join("\n", tablet.overlayText), new Vector2(tablet.rect.Left + 5, tablet.rect.Top + 4), FontAlign.Left);
                    }
                }
            }

            if (Settings.General.MinUsesMerchantOnly) {
                if (tablet.usesLeft < Settings.General.MinUsesLeft.Value && tablet.location == ItemLocation.Merchant) continue;
            } else {
                if (tablet.usesLeft < Settings.General.MinUsesLeft.Value) continue;
            }

            if (tablet.matchedGroups.Count > 0) {
                foreach (var match in tablet.matchedGroups
                             .Where(g => g.enabled)
                             .OrderBy(g => g.priority)
                             .ThenBy(g => g.displayName)) {
                    if (match.drawBorder) {
                        DrawBorderHighlight(tablet.rect, match.Color, Settings.Graphics.BorderHighlightRounding, Settings.Graphics.BorderThickness);
                    }
                    if (match.drawFill) {
                        DrawBoxHighlight(tablet.rect, match.Color, Settings.Graphics.FillHighlightRounding.Value);
                    }
                    if (match.drawBox) {
                        DrawBoxHighlight(tablet.rect, match.Color, 0);
                    }
                }
            }
        }
    }

    private void DrawBorderHighlight(RectangleF rect, Color color, int rounding, int thickness)
    {
        int scale = thickness - 1;
        int innerX = (int)rect.X + 1 + (int)(0.5 * scale);
        int innerY = (int)rect.Y + 1 + (int)(0.5 * scale);
        int innerWidth = (int)rect.Width - 1 - scale;
        int innerHeight = (int)rect.Height - 1 - scale;
        RectangleF scaledFrame = new RectangleF(innerX, innerY, innerWidth, innerHeight);
        Graphics.DrawFrame(scaledFrame.TopLeft, scaledFrame.BottomRight, color, rounding, thickness, 0);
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

    public override void DrawSettings() {
        ImGui.BeginTabBar("TabBar");
        if (ImGui.TabItemButton("Group Editor")) _isTabletGroupEditorTab = true;
        if (ImGui.TabItemButton("Settings")) _isTabletGroupEditorTab = false;
        ImGui.EndTabBar();

        if (_isTabletGroupEditorTab) {
            TabletHighlightGui.DrawGroupEditor(this);
        } else {
            base.DrawSettings();   
        }
    }

}
