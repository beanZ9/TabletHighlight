using System.Windows.Forms;
using System.Drawing;
using ExileCore2;
using ExileCore2.Shared.Attributes;
using ExileCore2.Shared.Interfaces;
using ExileCore2.Shared.Nodes;
using Newtonsoft.Json;
using ImGuiNET;
using System.Collections.Generic;

namespace TabletHighlight;

public class TabletHighlightSettings : ISettings
{
  public ToggleNode Enable { get; set; } = new ToggleNode(false);

    [Menu("General Settings")]
    public GeneralSettings General { get; set; } = new GeneralSettings();
    
    [Menu("Graphics Settings")]
    public GraphicSettings Graphics { get; set; } = new GraphicSettings();

    [Menu("Debug Settings")]
    public DebugSettings DebugSettings { get; set; } = new DebugSettings();

    [IgnoreMenu]
    public List<TabletGroup> TabletGroups { get; set; } = new List<TabletGroup>();

    [IgnoreMenu] public ToggleNode FirstUse { get; set; } = new ToggleNode(true);
}


[Submenu(CollapsedByDefault = false)]
public class GeneralSettings
{
    //Mandatory setting to allow enabling/disabling your plugin
    public ToggleNode Enable { get; set; } = new ToggleNode(false);
    public HotkeyNodeV2 InspectKey { get; set; } = new HotkeyNodeV2(Keys.None);

    [Menu("Minimum uses left", "Never highlight tablets with less than this many uses left")]
    public RangeNode<int> MinUsesLeft { get; set; } = new RangeNode<int>(1, 1, 10);
    [Menu("Merchants only", "Apply 'minimum uses left' only in merchant window (to avoid buying them from other players)")]
    public ToggleNode MinUsesMerchantOnly { get; set; } = new ToggleNode(true);

    [JsonIgnore]
    public ButtonNode ReloadCustomModGroups { get; set; } = new ButtonNode();
}

[Submenu(CollapsedByDefault = false)]
public class GraphicSettings {
    //HIGHLIGHT SETTINGS
    [Menu("Border Highlight Thickness", "Thickness of the border for highlighted tablets")]
    public RangeNode<int> BorderThickness { get; set; } = new RangeNode<int>(3, 1, 5);

    [Menu("Fill Highlight Rounding", "Rounding of the box for highlighted tablets")]
    public RangeNode<int> FillHighlightRounding { get; set; } = new RangeNode<int>(50, 10, 60);

    [Menu("Border Highlight Rounding", "Rounding of the border for highlighted tablets")]
    public RangeNode<int> BorderHighlightRounding { get; set; } = new RangeNode<int>(0, 0, 50);

    [Menu("Font Size", "Font size for highlight text\nCan look blurry. Consider changing HUD font size instead.")]
    public RangeNode<float> ModsFontSizeMultiplier { get; set; } = new RangeNode<float>(1.0f, 0.5f, 2f);
}

[Submenu(CollapsedByDefault = true)]
public class DebugSettings {
    [Menu("Show debug logs")]
    public ToggleNode ShowDebug { get; set; } = new ToggleNode(false);
    [Menu("Processing batch size")]
    public ListNode BatchSize { get; set; } = new ListNode() { AllowCustomValues = false };
    [Menu("Rescan debounce floor (ms)", "Minimum time between content-only rescans (e.g. rapidly dumping/selling many items). Does not delay tab-switch rescans.")]
    public RangeNode<int> RescanDebounceFloorMs { get; set; } = new RangeNode<int>(50, 0, 1000);
}