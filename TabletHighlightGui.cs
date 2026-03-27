using ExileCore2.PoEMemory.Components;
using ExileCore2.Shared.Helpers;
using ImGuiNET;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using ExileCore2;
using Vector2 = System.Numerics.Vector2;
using Vector4 = System.Numerics.Vector4;

namespace TabletHighlight {
    internal static class TabletHighlightGui {
        private const int NumberFieldWidth = 100;
        private const int NameMaxLength = 64;
        private static string _newGroupName;
        private static string _openThisGroup;
        private static bool _setWindowFocus = false;
        internal static void DrawGroupEditor(TabletHighlight instance) {
            if (ImGui.Button("Clear Cache")) {
                instance.tablets.Clear();
                instance.discardedItems.Clear();
            }

            #region Readme Panel
            
            if (ImGui.CollapsingHeader($"Information")) {
                ImGui.BeginChild($"readme", Vector2.Zero, ImGuiChildFlags.Border | ImGuiChildFlags.AutoResizeY);
                ImGui.TextColored(new Vector4(0.9f, 0.9f, 0.1f, 1.0f), "[RULES]\n");
                ImGui.Spacing();
                ImGui.Text("Each group..");
                WrappedBulletText(".. applies one highlight style.");
                WrappedBulletText(".. can have one or multiple mod groups.");
                WrappedBulletText(".. matches when ALL of its mod groups match.");
                ImGui.Spacing();

                ImGui.Text("Mod groups..");
                WrappedBulletText(".. are lists of mod names and their minimal value(s).");
                WrappedBulletText(".. match when the specified minimum amount of their mods match.");
                ImGui.Spacing();

                ImGui.TextColored(new Vector4(0.4f, 0.8f, 1.0f, 1.0f), "\n[TIPS]\n");
                ImGui.Spacing();
                WrappedBulletText("You can hover over any tablet item and use the 'Inspect'-Hotkey to easily add its modifiers to a group.");
                WrappedBulletText("Mods are matched by their 'ItemMod'-Name. (Item -> Mods -> ItemMods -> Name");
                WrappedBulletText("By setting the 'Minimum Count' in mod groups to zero you can effectively disable them.");
                WrappedBulletText("Multiple styles (or group matches) apply on top of each other by order of priority (ascending) and then group name (ascending). " +
                    "You can adjust group priorities to your preferences.");
                WrappedBulletText("Mod values can be drawn directly onto a tablet item by ticking the 'Draw' option for the respective mod. " +
                    "Only when the overlying tablet group is a match.");
                ImGui.Spacing();

                ImGui.TextColored(new Vector4(1.0f, 0.4f, 0.4f, 1.0f), "\n[IMPORTANT]\n");
                ImGui.Spacing();
                WrappedBulletText("In order for changes to apply you need to either refresh your inventory by reopening / switching stash tabs " +
                    "or click the 'Clear Cache' button!");
                ImGui.Indent();
                WrappedBulletText("Changes to highlight style apply immediately.");
                ImGui.Unindent();
                ImGui.EndChild();
            }
            #endregion

            if (instance.Settings.TabletGroups.Count > 0) {
                instance.Settings.TabletGroups = instance.Settings.TabletGroups
                    .OrderBy(x => x.priority)
                    .ThenBy(x => x.displayName)
                    .ToList();
            }

            #region Draw tablet groups
            if (ImGui.CollapsingHeader($"Tablet Groups", ImGuiTreeNodeFlags.DefaultOpen)) {
                for (int index = 0; index < instance.Settings.TabletGroups.Count; index++) {
                    var group = instance.Settings.TabletGroups[index];
                    ImGui.PushID(group.displayName);
                    ImGui.Indent();
                    if (group.displayName == _openThisGroup && !string.IsNullOrEmpty(_openThisGroup)) {
                        ImGui.SetNextItemOpen(true);
                        _openThisGroup = string.Empty;
                    }
                    if (ImGui.CollapsingHeader($"{(!group.enabled ? "[DISABLED] " : string.Empty)}{group.displayName}" + 
                                               $"{(group.priority != 0 ? $" [{group.priority}]" : string.Empty)}",
                            ImGuiTreeNodeFlags.CollapsingHeader)) {
                        if (ImGui.Checkbox($"Enabled##{index}", ref group.enabled)) {
                            _openThisGroup = group.displayName;
                        }

                        ImGui.Spacing();
                        ImGui.Text("General");
                        ImGui.BeginChild($"tabletGroupGeneral##{index}", Vector2.Zero, ImGuiChildFlags.Border | ImGuiChildFlags.AutoResizeY);

                        var color = group.Color.ToImguiVec4();
                        if (ImGui.ColorButton($"framecolor##{index}", color)) {
                            ImGui.SetNextWindowPos(ImGui.GetMousePos());
                            ImGui.OpenPopup($"edit_framecolor##{index}");
                        }
                        if (ImGui.BeginPopup($"edit_framecolor##{index}", ImGuiWindowFlags.AlwaysAutoResize)) {
                            ImGui.ColorPicker4($"##framecolor_picker{index}", ref color, ImGuiColorEditFlags.AlphaBar | ImGuiColorEditFlags.AlphaPreview);
                            ImGui.EndPopup();
                        }
                        group.Color = color.ToColor();
                        var priority = group.priority;
                        ImGui.SameLine();
                        ImGui.Text("Highlight Color");
                        ImGui.Checkbox("Draw Border Highlight", ref group.drawBorder);
                        ImGui.SameLine();
                        ImGui.Checkbox("Draw Fill Highlight", ref group.drawFill);
                        ImGui.SameLine();
                        ImGui.Checkbox("Draw Box Highlight", ref group.drawBox);
                        ImGui.SetNextItemWidth(NumberFieldWidth * 2);
                        ImGui.InputInt("Draw Priority", ref group.priority);
                        ImGui.SetItemTooltip("Higher priority highlights are drawn on top of lower priortiy highlights.");
                        if (group.priority != priority) _openThisGroup = group.displayName;
                        ImGui.EndChild();

                        ImGui.Spacing();
                        ImGui.Text("Matching");
                        ImGui.BeginChild($"tabletGroupMatching##{index}", Vector2.Zero, ImGuiChildFlags.Border | ImGuiChildFlags.AutoResizeY);
                        ImGui.SetNextItemWidth(NumberFieldWidth);
                        ImGui.InputInt("Min Mods", ref group.minMods);
                        ImGui.SameLine();
                        ImGui.Spacing();
                        ImGui.SameLine();
                        ImGui.SetNextItemWidth(NumberFieldWidth);
                        ImGui.InputInt("Max Mods", ref group.maxMods);
                        ImGui.Checkbox("Match Uniques", ref group.matchUnique);
                        ImGui.EndChild();

                        ImGui.Spacing();
                        ImGui.Text("Mod Groups");
                        ImGui.BeginChild($"tabletGroupModGroups##{index}", Vector2.Zero, ImGuiChildFlags.Border | ImGuiChildFlags.AutoResizeY);
                        DrawModGroups(group, index);
                        ImGui.EndChild();

                        ImGui.Spacing();
                        if (ImGui.Button($"Rename Group##group{index}")) {
                            _newGroupName = group.displayName;
                            _setWindowFocus = true;
                            ImGui.OpenPopup("rename_group");
                        }
                        ImGui.SameLine();
                        if (ImGui.BeginPopup("rename_group")) {
                            if (_setWindowFocus) {
                                ImGui.SetKeyboardFocusHere();
                                _setWindowFocus = false;
                            }
                            bool enter = ImGui.InputTextWithHint("Name", "New name..", ref _newGroupName, NameMaxLength, ImGuiInputTextFlags.EnterReturnsTrue);
                            bool alreadyExists = instance.Settings.TabletGroups.Any(g => g.displayName == _newGroupName && g != group);
                            if ((ImGui.Button("Save") || enter)) {
                                if (!alreadyExists) {
                                    group.displayName = _newGroupName;
                                    _openThisGroup = _newGroupName;
                                    ImGui.CloseCurrentPopup();
                                } else {
                                    Logger.Log($"Tablet group '{_newGroupName}' already exists.");
                                }
                            }
                            ImGui.EndPopup();
                        }

                        if (DrawDeleteButtonConfirm($"group##{index}", "Delete Group")) {
                            instance.Settings.TabletGroups.RemoveAt(index);
                        }

                        ImGui.Spacing();
                    }
                    ImGui.Unindent();
                    ImGui.PopID();
                }

                if (ImGui.Button("Add new group")) {
                    instance.Settings.TabletGroups.Add(TabletGroup.CreateNew());
                }
            }
            #endregion

            if (ImGui.CollapsingHeader("Reset Defaults", ImGuiTreeNodeFlags.CollapsingHeader)) {
                if (ImGui.Button($"Delete all groups and restore defaults")) {
                    ImGui.OpenPopup($"restore_confirm");
                }
                if (ImGui.BeginPopup($"restore_confirm")) {
                    ImGui.AlignTextToFramePadding();
                    ImGui.Text("Do you really want to delete all configured groups\nand restore defaults?");
                    var btnS = new Vector2(ImGui.CalcTextSize("Yes").X * 1.5f, ImGui.CalcTextSize("Yes").Y * 1.2f);
                    if (ImGui.Button("Yes", btnS)) {
                        instance.Settings.TabletGroups = CreateDefaults();
                        ImGui.CloseCurrentPopup();
                    }
                    ImGui.SameLine();
                    ImGui.Spacing();
                    ImGui.SameLine();
                    if (ImGui.Button("No", btnS)) {
                        ImGui.CloseCurrentPopup();
                    }
                    ImGui.EndPopup();
                }

            }
        }

        private static void DrawModGroups(TabletGroup group, int parentIndex) {
            for (int index = 0; index < group.TabletModGroups.Count; index++) {
                var modGroup = group.TabletModGroups[index];
                ImGui.PushID($"modgroup##{index}");
                ImGui.InputText($"##modgroup##{index}", ref modGroup.name, NameMaxLength);
                ImGui.BeginChild($"modgroups##{index}", Vector2.Zero, ImGuiChildFlags.Border | ImGuiChildFlags.AutoResizeY);
                ImGui.SetNextItemWidth(NumberFieldWidth);
                ImGui.InputInt("Minimum Count", ref modGroup.minCount);
                if (modGroup.minCount > modGroup.Mods.Count)  modGroup.minCount = modGroup.Mods.Count;
                if (modGroup.minCount < 0)  modGroup.minCount = 0;
                for (int modIndex = 0; modIndex < modGroup.Mods.Count; modIndex++) {
                    ImGui.Spacing();
                    ImGui.PushID($"modgroup##{index}-modindex##{modIndex}");
                    var mod = modGroup.Mods[modIndex];
                    var name = mod.Name;
                    ImGui.InputText($"##mod-{modIndex}-name", ref name, NameMaxLength);
                    mod.Name = name;
                    ImGui.SameLine();
                    ImGui.Checkbox($"Draw##{modIndex}", ref mod.drawInOverlay);
                    ImGui.SetItemTooltip("When checked this mod's value will be drawn on matching tablets.");
                    if (mod.drawInOverlay) {
                        ImGui.SameLine();
                        ImGui.SetNextItemWidth(NumberFieldWidth);
                        ImGui.InputTextWithHint($"##mod-{modIndex}-prefix-{modIndex}", "Prefix", ref mod.drawPrefix,
                            NameMaxLength);
                        ImGui.SetItemTooltip("Add a prefix to the mod value drawn on matching tablets.");
                    }

                    ImGui.SameLine();
                    ImGui.Spacing();
                    ImGui.SameLine();
                    ImGui.Spacing();
                    ImGui.SameLine();
                    if (mod.Values.Count > 1) {
                        ImGui.Text("Min. Values");
                    } else {
                        ImGui.Text("Min. Value");
                    }

                    for (int i = 0; i < mod.Values.Count; i++) {
                        var val = mod.Values[i];
                        ImGui.SameLine();
                        ImGui.Spacing();
                        ImGui.SameLine();
                        ImGui.SetNextItemWidth(NumberFieldWidth);
                        ImGui.InputInt($"##mod-{modIndex}-value-{i}", ref val);
                        mod.Values[i] = val;
                        if (i > 0) {
                            ImGui.SameLine();
                            if (ImGui.Button($"X##{i}")) {
                                mod.Values.RemoveAt(i);
                            }
                        }
                    }

                    ImGui.SameLine();
                    if (ImGui.Button("Add Value")) {
                        mod.Values.Add(0);
                    }

                    // ImGui.SameLine();
                    if (DrawDeleteButtonConfirm($"mod##{modIndex}")) {
                        modGroup.Mods.RemoveAt(modIndex);
                    }

                    ImGui.PopID();
                }

                if (ImGui.Button("Add mod")) {
                    modGroup.Mods.Add(new TabletMod() { Values = new List<int> { 0 } });
                }

                ImGui.SameLine();
                if (DrawDeleteButtonConfirm($"modgroup##{index}", "Delete Mod Group")) {
                    group.TabletModGroups.RemoveAt(index);
                }

                ImGui.EndChild();
                ImGui.Spacing();
                ImGui.PopID();
            }
            ImGui.Spacing();
            if (ImGui.Button("Add new mod group")) {
                var modGroup = TabletModGroup.CreateNew(group);
                modGroup.Mods = new List<TabletMod>() { new TabletMod() { Values = new List<int> { 0 } } };
                group.TabletModGroups.Add(modGroup);
            }
        }

        private static bool DrawDeleteButtonConfirm(string id, string label = "") {
            if (string.IsNullOrEmpty(label)) {
                label = "Delete";
            }
            bool result = false;
            if (ImGui.Button($"{label}##{id}")) {
                ImGui.OpenPopup($"popup##{id}");
            }
            if (ImGui.BeginPopup($"popup##{id}")) {
                ImGui.AlignTextToFramePadding();
                ImGui.Text("Are you sure?");
                var btnS = new Vector2(ImGui.CalcTextSize("Yes").X * 1.5f, ImGui.CalcTextSize("Yes").Y * 1.2f);
                if (ImGui.Button("Yes", btnS)) {
                    ImGui.CloseCurrentPopup();
                    result = true;
                }
                ImGui.SameLine();
                ImGui.Spacing();
                ImGui.SameLine();
                if (ImGui.Button("No", btnS)) {
                    ImGui.CloseCurrentPopup();
                    result = false;
                }
                ImGui.EndPopup();
            }
            return result;

        }

        private static List<bool> _inspectSelectedMods = new List<bool>();
        private static string _inspectorActionResult = string.Empty;
        private static int _selectedGroup = 0;
        private static int _selectedModGroup = 0;
        internal static void DrawInspectWindow(TabletHighlight instance) {
            if (!instance.inspectWindowOpen) return;
            if (!instance.inspectItem.TryGetComponent<Mods>(out var modC) || !instance.inspectItem.Path.Contains("/TowerAugment/")) {
                return;
            }
            ImGui.SetNextWindowPos(ImGui.GetCursorPos(), ImGuiCond.FirstUseEver);
            if (ImGui.Begin("Inspect Tablet Mods", ref instance.inspectWindowOpen, ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse)) {
                if (_inspectSelectedMods.Count < 1) {
                    _inspectSelectedMods = Enumerable.Repeat(false, modC.ItemMods.Count).ToList();
                }
                ImGui.Text("Tablet Mods (Hover for translation)");
                ImGui.Spacing();
                ImGui.BeginChild("inspector_mods", Vector2.Zero, ImGuiChildFlags.Border | ImGuiChildFlags.AutoResizeY);
                for (int i = 0; i < modC.ItemMods.Count; i++) {
                    var mod = modC.ItemMods[i];
                    var add = _inspectSelectedMods[i];
                    ImGui.Checkbox($"##{mod.Address}", ref add);
                    _inspectSelectedMods[i] = add;
                    ImGui.SameLine();

                    ImGui.Text(mod.Name);
                    if (ImGui.IsItemHovered()) {
                        ImGui.BeginTooltip();
                        ImGui.TextUnformatted(mod.Translation ?? string.Empty);
                        ImGui.EndTooltip();
                    }
                }
                ImGui.EndChild();

                var groups = instance.Settings.TabletGroups.Select(g => g.displayName).ToArray();
                groups = groups.Append("Create a new group..").ToArray();
                if (_selectedGroup >= groups.Length) _selectedGroup = groups.Length - 1;
                ImGui.Combo("Group##group_selection", ref _selectedGroup, groups, groups.Length);

                string[] modGroups = [];
                if (_selectedGroup < groups.Length - 1) {
                    modGroups = instance.Settings.TabletGroups[_selectedGroup].TabletModGroups.Select(g => g.name).ToArray();
                    modGroups = modGroups.Append("Create a new mod group..").ToArray();
                    if (_selectedModGroup >= modGroups.Length) _selectedModGroup = modGroups.Length - 1;
                    ImGui.Combo("Mod Group##modgroup_selection", ref _selectedModGroup, modGroups, modGroups.Length);
                }

                ImGui.Spacing();
                if (ImGui.Button("Add selection") && _inspectSelectedMods.Any(x => x)) {
                    var tabletGroup = TabletGroup.CreateNew();
                    if (_selectedGroup == groups.Length - 1) {
                        instance.Settings.TabletGroups.Add(tabletGroup);
                    } else if (_selectedModGroup == modGroups.Length - 1) {
                        var modGroup = TabletModGroup.CreateNew(tabletGroup);
                        instance.Settings.TabletGroups[_selectedGroup].TabletModGroups.Add(modGroup);
                    }
                    for (int i = 0; i < _inspectSelectedMods.Count; i++) {
                        if (!_inspectSelectedMods[i]) continue;
                        var mod = new TabletMod() { Name = modC.ItemMods[i].Name, Values = new List<int> { modC.ItemMods[i].ValuesMinMax[0].Min } };
                        instance.Settings.TabletGroups[_selectedGroup].TabletModGroups[_selectedModGroup].Mods.Add(mod);
                    }
                    _inspectorActionResult = "Successfully added!";
                }

                ImGui.SameLine();
                ImGui.Spacing();
                ImGui.SameLine();
                if (ImGui.Button("Close")) {
                    ImGui.CloseCurrentPopup();
                    ResetInspectWindow();
                    instance.inspectWindowOpen = false;
                }

                if (!string.IsNullOrEmpty(_inspectorActionResult)) {
                    ImGui.Spacing();
                    ImGui.Text(_inspectorActionResult);
                }
                
                ImGui.End();
            }
        }
        

        private static void WrappedBulletText(string text) {
            ImGui.Bullet();
            ImGui.SameLine();
            ImGui.TextWrapped(text);
        }

        internal static void ResetInspectWindow() {
            _inspectSelectedMods.Clear();
            _inspectorActionResult = string.Empty;
        }

        internal static List<TabletGroup> CreateDefaults() {
            return new List<TabletGroup> {
                new TabletGroup {
                    displayName = "Craftable (Magic)",
                    drawBorder = false,
                    drawBox = true,
                    minMods = 1,
                    maxMods = 2,
                    priority = -10,
                    Color = Color.FromArgb(69, 0, 145, 255)
                },
                new TabletGroup {
                    displayName = "Craftable (Normal)",
                    drawBorder = false,
                    drawBox = true,
                    minMods = 0,
                    maxMods = 0,
                    priority = -10,
                    Color = Color.FromArgb(69, 255, 255, 255)
                },
                new TabletGroup {
                    displayName = "Craftable (Rare)",
                    drawBorder = false,
                    drawBox = true,
                    minMods = 3,
                    maxMods = 3,
                    priority = -10,
                    Color = Color.FromArgb(69, 245, 255, 0)
                },
                new TabletGroup {
                    displayName = "Uniques",
                    drawBorder = false,
                    drawBox = true,
                    matchUnique = true,
                    priority = -10,
                    Color = Color.FromArgb(100, 255, 92, 0),
                    TabletModGroups = new List<TabletModGroup> {
                        new TabletModGroup {
                            name = "Valuable",
                            Mods = new List<TabletMod> {
                                new TabletMod {
                                    Name = "UniqueMapsAccessedWithoutConnection",
                                    Values = [1]
                                },
                                new TabletMod {
                                    Name = "UniqueMapsAddIrridiationWhenCompleting",
                                    Values = [1]
                                },
                                new TabletMod {
                                    Name = "UniqueMapAbyssOverrun",
                                    Values = [14, 1, 4]
                                }
                            }
                        }
                    }
                },
                new TabletGroup {
                    displayName = "Effectiveness",
                    drawBorder = true,
                    minMods = -1,
                    maxMods = -1,
                    Color = Color.FromArgb(255, 185, 0),
                    TabletModGroups = new List<TabletModGroup> {
                        new TabletModGroup {
                            name = "Effectiveness",
                            Mods = new List<TabletMod> {
                                new TabletMod {
                                    Name = "TowerMonsterEffectiveness",
                                    Values = new List<int> { 7 }
                                }
                            }
                        }
                    }
                },
                new TabletGroup {
                    displayName = "XP",
                    drawBorder = true,
                    minMods = -1,
                    maxMods = -1,
                    Color = Color.FromArgb(0, 255, 255),
                    TabletModGroups = new List<TabletModGroup> {
                        new TabletModGroup {
                            name = "XP Mods",
                            minCount = 2,
                            Mods = new List<TabletMod> {
                                new TabletMod {
                                    Name = "TowerExperienceGainIncrease",
                                    Values = new List<int> { 10 }
                                },
                                new TabletMod {
                                    Name = "TowerMagicPackIncrease",
                                    Values = new List<int> { 50 }
                                }
                            }
                        }
                    }
                }
            };
        }
    }
}
