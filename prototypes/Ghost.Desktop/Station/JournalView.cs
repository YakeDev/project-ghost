using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>Selectable fields from the current simulated journal. Never submits an answer.</summary>
internal static class JournalView
{
    public static Tree Build(MissionBlueprint mission, Action<string> fill)
    {
        var tree = new Tree
        {
            Name = "LoginJournal", Columns = 4, ColumnTitlesVisible = true, HideRoot = true,
            HideFolding = true, SelectMode = Tree.SelectModeEnum.Single, FocusMode = Control.FocusModeEnum.All,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        tree.AddThemeStyleboxOverride("panel", Box(Abyss, Line));
        tree.AddThemeStyleboxOverride("focus", Box(Colors.Transparent, Accent, 2));
        tree.AddThemeStyleboxOverride("selected", Flat(AccentDim));
        tree.AddThemeStyleboxOverride("selected_focus", Flat(AccentDim));
        tree.AddThemeColorOverride("font_color", Ink);
        tree.AddThemeColorOverride("font_selected_color", Ink);
        tree.AddThemeFontOverride("font", Regular);
        tree.AddThemeFontSizeOverride("font_size", Body);
        tree.AddThemeConstantOverride("v_separation", 7);

        var titles = new[] { "Heure", "État", "Compte", "Source" };
        int[] widths = { 9, 8, 9, 16 };
        for (int i = 0; i < titles.Length; i++)
        {
            tree.SetColumnTitle(i, titles[i]);
            tree.SetColumnCustomMinimumWidth(i, (int)Math.Ceiling(Body * 0.62 * widths[i]) + 12);
        }
        var root = tree.CreateItem();
        foreach (var entry in NightShiftJournal.Read(mission.Scenario))
        {
            var item = tree.CreateItem(root);
            item.SetText(0, entry.Time);
            item.SetText(1, entry.Success ? "Réussi" : "Échec");
            item.SetCustomColor(1, entry.Success ? Ok : Danger);
            item.SetSelectable(1, false);
            item.SetText(2, entry.Account);
            item.SetText(3, entry.Source);
            for (int col = 0; col < titles.Length; col++) item.SetTooltipText(col, entry.Original);
        }
        tree.CellSelected += () =>
        {
            var column = tree.GetSelectedColumn();
            if (column is 0 or 2 or 3 && tree.GetSelected() is { } item)
                fill(item.GetText(column));
        };
        return tree;
    }
}
