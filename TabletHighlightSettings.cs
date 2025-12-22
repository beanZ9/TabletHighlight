using System.Windows.Forms;
using System.Drawing;
using ExileCore2;
using ExileCore2.Shared.Attributes;
using ExileCore2.Shared.Interfaces;
using ExileCore2.Shared.Nodes;
using Newtonsoft.Json;

namespace TabletHighlight;

public class TabletHighlightSettings : ISettings
{
  public ToggleNode Enable { get; set; } = new ToggleNode(false);

    [Menu("General Settings")]
    public GeneralSettings General { get; set; } = new GeneralSettings();
    
    [Menu("Graphics, Colors, and Font Settings")]
    public GraphicSettings Graphics { get; set; } = new GraphicSettings();

    [Menu("Debug Settings")]
    public DebugSettings DebugSettings { get; set; } = new DebugSettings();
}


[Submenu(CollapsedByDefault = false)]
public class GeneralSettings
{
    //Mandatory setting to allow enabling/disabling your plugin
    public ToggleNode Enable { get; set; } = new ToggleNode(false);

    [Menu("Minimum monster effectiveness")]
    public RangeNode<int> MinEffectiveness { get; set; } = new RangeNode<int>(7, 7, 11);

    [Menu("Minimum increased item rarity")]
    public RangeNode<int> MinRarity { get; set; } = new RangeNode<int>(25, 10, 30);

    [Menu("Minimum increased item quantity")]
    public RangeNode<int> MinQuantity { get; set; } = new RangeNode<int>(8, 4, 10);
    
    [Menu("Minimum increased rare monsters")]
    public RangeNode<int> MinIncRareMonsters { get; set; } = new RangeNode<int>(30, 15, 40);

    [Menu("Minimum increased map quantity")]
    public RangeNode<int> MinMapQuantity { get; set; } = new RangeNode<int>(50, 20, 50);

    [Menu("Minimum uses left", "Only highlight tablets that have at least this many uses left")]
    public RangeNode<int> MinUsesLeft { get; set; } = new RangeNode<int>(1, 1, 10);
    [Menu("Merchants only", "Hide highlight on tablets below minimum use only in merchant tabs")]
    public ToggleNode MinUsesMerchantOnly { get; set; } = new ToggleNode(true);

    [Menu("Custom mod group 1", "List of mods to highlight, separated with ','.\nLocate them by alt-clicking on item and hovering over affix tier ('U') on the right")]
    public TextNode CustomModGroup1 { get; set; } = new TextNode("");

    [Menu("Custom mod group 2", "List of mods to highlight, separated with ','.\nLocate them by alt-clicking on item and hovering over affix tier ('U') on the right")]
    public TextNode CustomModGroup2 { get; set; } = new TextNode("");

    [Menu("Custom mod group 3", "List of mods to highlight, separated with ','.\nLocate them by alt-clicking on item and hovering over affix tier ('U') on the right")]
    public TextNode CustomModGroup3 { get; set; } = new TextNode("");

    [JsonIgnore]
    public ButtonNode ReloadCustomModGroups { get; set; } = new ButtonNode();

    [Menu("Highlight craftable tablets", "Draw a highlight over tablets with open affixes")]
    public ToggleNode HighlightCraftable { get; set; } = new ToggleNode(true);
}

[Submenu(CollapsedByDefault = false)]
public class GraphicSettings {
    //HIGHLIGHT COLOR
    [Menu("Rarity highlight color", "Highlight color for tablets meeting the minimum increased item rarity")]
    public ColorNode RarityHighlightColor { get; set; } = new ColorNode(Color.Green);

    [Menu("Quantity highlight color", "Highlight color for tablets meeting the minimum increased item rarity")]
    public ColorNode QuantityHighlightColor { get; set; } = new ColorNode(Color.Cyan);

    [Menu("Increased rare monsters highlight color", "Highlight color for tablets meeting the minimum increased rare monsters")]
    public ColorNode MapIncreasedRaresColor { get; set; } = new ColorNode(Color.Yellow);

    [Menu("Map quantity highlight color", "Highlight color for tablets meeting the minimum increased item rarity")]
    public ColorNode MapQuantityHighlightColor { get; set; } = new ColorNode(Color.Red);
    [Menu("Custom group 1 highlight color", "Highlight color for tablets matching one of the mods defined in custom group 1")]
    public ColorNode CustomGroup1HighlightColor { get; set; } = new ColorNode(Color.White);

    [Menu("Custom group 2 highlight color", "Highlight color for tablets matching one of the mods defined in custom group 2")]
    public ColorNode CustomGroup2HighlightColor { get; set; } = new ColorNode(Color.Yellow);

    [Menu("Custom group 3 highlight color", "Highlight color for tablets matching one of the mods defined in custom group 3")]
    public ColorNode CustomGroup3HighlightColor { get; set; } = new ColorNode(Color.Pink);
    [Menu("Craftable highlight color", "Highlight color for tablets with an open affix")]
    public ColorNode CraftHighlightColor { get; set; } = new ColorNode(Color.FromArgb(80, Color.White));

    //HIGHLIGHT SETTINGS
    [Menu("Highlight Style", "1 = Border; 2 = Filled box/dot")]
    public RangeNode<int> HighlightStyle { get; set; } = new RangeNode<int>(1, 1, 2);

    [Menu("Border Highlight Thickness", "Thickness of the border for highlighted tablets")]
    public RangeNode<int> BorderThickness { get; set; } = new RangeNode<int>(3, 1, 5);

    [Menu("Box Highlight Rounding", "Rounding of the box for highlighted tablets")]
    public RangeNode<int> BannedBoxRounding { get; set; } = new RangeNode<int>(55, 0, 60);

    [Menu("Craft Highlight Style", "1 = Border; 2 = Filled box/dot")]
    public RangeNode<int> CraftHighlightStyle { get; set; } = new RangeNode<int>(2, 1, 2);

    [Menu("Craft Border Highlight Thickness", "Thickness of the border for craftable tablets")]
    public RangeNode<int> CraftBorderThickness { get; set; } = new RangeNode<int>(3, 1, 5);

    [Menu("Craft Box Highlight Rounding", "Rounding of the box for craftable tablets")]
    public RangeNode<int> CraftBannedBoxRounding { get; set; } = new RangeNode<int>(0, 0, 60);

    [Menu("Font Size Settings")]
    public FontSizeSettings FontSize { get; set; } = new FontSizeSettings();
}

[Submenu(CollapsedByDefault = true)]
public class FontSizeSettings {
    //FONT SIZE (Needs modifications as text scales from origin point and doesn't change position accordingly)
    [Menu("Mods Font Size", "Size of the font for mod values shown directly on the tablet item")]
    public RangeNode<float> ModsFontSizeMultiplier { get; set; } = new RangeNode<float>(1.0f, 0.5f, 2f);

    [Menu("Affected Maps Font Size", "Size of the font for how many maps are affected in range (e.g. number of breaches added in range)")]
    public RangeNode<float> AffectedMapsFontSizeMultiplier { get; set; } = new RangeNode<float>(1.0f, 0.5f, 2f);
}

[Submenu(CollapsedByDefault = true)]
public class DebugSettings {
    [Menu("Show debug logs")]
    public ToggleNode ShowDebug { get; set; } = new ToggleNode(false);
    [Menu("Processing batch size")]
    public ListNode BatchSize { get; set; } = new ListNode() { AllowCustomValues = false };
}
