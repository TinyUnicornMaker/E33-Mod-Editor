using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using E33ModEditor.App.ViewModels;
using E33ModEditor.Core;

namespace E33ModEditor.App.Views;

/// <summary>
/// Party of Five submodule. Folded into Export/ExpeditionInfinity_<seed>_P;
/// settings are written to work/party_five.json and applied on Apply &amp; Pack.
/// </summary>
internal static class PartyFivePanels
{
    private static readonly IBrush Gold = new SolidColorBrush(Color.Parse("#FFC9A961"));
    private static readonly IBrush Cream = new SolidColorBrush(Color.Parse("#FFEFE3C8"));
    private static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#FF9C9280"));

    private static readonly string[] TwoRowSpotLabels =
    {
        "Spot 0 → party 2 (character 2, front right)",
        "Spot 1 → party 4 (character 4, back-right flank)",
        "Spot 2 → party 1 (character 1, front left)",
        "Spot 3 → party 3 (character 3, back-left flank)",
        "Spot 4 → party 5 (character 5, back centre)",
    };

    private static readonly string[] CShapeSpotLabels =
    {
        "Spot 0 → party 3 (character 3, centre back)",
        "Spot 1 → party 5 (character 5, right wing)",
        "Spot 2 → party 1 (character 1, left wing)",
        "Spot 3 → party 2 (character 2, left-mid)",
        "Spot 4 → party 4 (character 4, right-mid)",
    };

    public static Control Build(MainViewModel vm)
    {
        var s = vm.PartyFive;
        var parts = new List<Control>
        {
            new TextBlock
            {
                Text = "Party of Five",
                Foreground = Gold,
                FontSize = PictosEditorPanels.FontTitle,
                FontFamily = new FontFamily("Georgia, Liberation Serif, Times New Roman"),
            },
            PictosEditorPanels.Note(
                "Raises the battle party cap to five and offers two layouts: the two-row formation " +
                "(members 1/2 front, 3/5/4 back) or a C-shape crescent filled 1→5 left to right. " +
                "Built from vanilla assets only. This is a submodule of the main pack now: apply & pack " +
                "writes it into Export/ExpeditionInfinity_<seed>_P and there is no separate party pack to install."),
            PictosEditorPanels.Note(
                "Because the pack now owns AC_jRPG_BattleManager, AC_jRPG_CharactersManager and " +
                "FL_jRPG_CustomFunctionLibrary, turning this on supersedes the third-party Bigger Party Mod " +
                "compatibility option (Gameplay Tweaks ▸ Compatibility) — the two cannot both own those " +
                "assets. With Party of Five on, compatibility is skipped automatically."),
        };

        var toggle = new CheckBox
        {
            Content = "Enable Party of Five",
            IsChecked = s.Enabled,
            FontSize = PictosEditorPanels.FontInput,
            Foreground = Cream,
            Margin = new Thickness(0, 4, 0, 8),
        };
        toggle.IsCheckedChanged += (_, _) =>
        {
            s.Enabled = toggle.IsChecked == true;
            vm.SavePartyFive();
        };

        parts.Add(PictosEditorPanels.Card(
            PictosEditorPanels.Head("Party size"),
            PictosEditorPanels.Note(
                "Fixed at 5 members. The former 3- and 4-member options are retired."),
            toggle));

        var twoRowCard = FormationCard(
            "Two-row formation",
            "Members 1/2 form the front row and 3/5/4 the back row, left to right. Offsets are in each " +
            "spot's own facing frame (forward = toward the enemies, right = the spot's right), so they stay " +
            "correct on rotated battle maps. Keep neighbours at least ~200 units apart (the default layout's " +
            "smallest gap is 221). Characters 3/5 alias vanilla anchors, so their offsets reach the back flanks " +
            "and back centre. Back-row damage applies when that module is enabled.",
            TwoRowSpotLabels, s.Formation, vm);

        var cShapeCard = FormationCard(
            "C-shape formation",
            "The crescent opens toward the enemies: characters 1 and 5 are the forward wings, 2 and 4 step " +
            "back, and character 3 is the deepest centre. Members fill 1→5 left to right. The C shape has no " +
            "front/back rows, so the back-row damage rule is disabled while it is selected. Same local-frame " +
            "offset convention as the two-row layout; keep neighbours ~200 units apart (default smallest gap 208).",
            CShapeSpotLabels, s.CShapeFormation, vm);

        twoRowCard.IsVisible = !s.IsCShape;
        cShapeCard.IsVisible = s.IsCShape;

        var twoRowRadio = new RadioButton
        {
            Content = "Two-row (1/2 front, 3/5/4 back)",
            GroupName = "PartyFiveFormation",
            IsChecked = !s.IsCShape,
            FontSize = PictosEditorPanels.FontInput,
            Foreground = Cream,
            Margin = new Thickness(0, 4, 0, 4),
        };
        var cShapeRadio = new RadioButton
        {
            Content = "C-shape (1→5 left to right, no row damage)",
            GroupName = "PartyFiveFormation",
            IsChecked = s.IsCShape,
            FontSize = PictosEditorPanels.FontInput,
            Foreground = Cream,
            Margin = new Thickness(0, 4, 0, 4),
        };

        void SelectShape(PartyFiveKit.FormationKind shape)
        {
            if (s.Shape == shape) return;
            s.Shape = shape;
            twoRowCard.IsVisible = shape == PartyFiveKit.FormationKind.TwoRow;
            cShapeCard.IsVisible = shape == PartyFiveKit.FormationKind.CShape;
            vm.SavePartyFive();
        }

        twoRowRadio.IsCheckedChanged += (_, _) =>
        {
            if (twoRowRadio.IsChecked == true) SelectShape(PartyFiveKit.FormationKind.TwoRow);
        };
        cShapeRadio.IsCheckedChanged += (_, _) =>
        {
            if (cShapeRadio.IsChecked == true) SelectShape(PartyFiveKit.FormationKind.CShape);
        };

        var radios = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        radios.Children.Add(twoRowRadio);
        radios.Children.Add(cShapeRadio);

        parts.Add(PictosEditorPanels.Card(
            PictosEditorPanels.Head("Formation"),
            PictosEditorPanels.Note(
                "Switching formation swaps the spot remap, the spawn offsets and the ally left-to-right order. " +
                "Each layout keeps its own editable offsets, so you can switch back without losing tuning."),
            radios));

        parts.Add(twoRowCard);
        parts.Add(cShapeCard);

        parts.Add(PictosEditorPanels.Card(
            PictosEditorPanels.Head("Bisect switches (advanced)"),
            PictosEditorPanels.Note(
                "Debug aids for isolating a crash. Leave all on for the full experience."),
            Toggle("Apply the formation offsets", s.UseFormationOffsets, v => { s.UseFormationOffsets = v; vm.SavePartyFive(); }),
            Toggle("Patch battle spawn / spot order (cap + remap still on)", s.UseSpawnPatch, v => { s.UseSpawnPatch = v; vm.SavePartyFive(); }),
            Toggle("On-screen home-snap debug print", s.UseResetDebugPrint, v => { s.UseResetDebugPrint = v; vm.SavePartyFive(); })));

        return PictosEditorPanels.Page(parts.ToArray());
    }

    private static Control FormationCard(string title, string note, string[] labels,
        (double Fwd, double Right)[] formation, MainViewModel vm)
    {
        var rows = new List<Control> { PictosEditorPanels.Note(note) };
        for (int i = 0; i < formation.Length && i < labels.Length; i++)
        {
            int idx = i;
            var fwd = NumberBox(formation[i].Fwd,
                v => { formation[idx] = (v, formation[idx].Right); vm.SavePartyFive(); });
            var right = NumberBox(formation[i].Right,
                v => { formation[idx] = (formation[idx].Fwd, v); vm.SavePartyFive(); });
            rows.Add(Labeled(labels[i], Pair(fwd, right)));
        }

        var card = new List<Control> { PictosEditorPanels.Head(title) };
        card.AddRange(rows);
        return PictosEditorPanels.Card(card.ToArray());
    }

    private static Control Pair(Control a, Control b)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new TextBlock { Text = "fwd", Foreground = Muted, FontSize = PictosEditorPanels.FontHint, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(a);
        row.Children.Add(new TextBlock { Text = "right", Foreground = Muted, FontSize = PictosEditorPanels.FontHint, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(b);
        return row;
    }

    private static TextBox NumberBox(double value, Action<double> set)
    {
        var box = MakeBox(value.ToString("0.###", CultureInfo.InvariantCulture), t =>
        {
            if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v >= -400 && v <= 400)
                set(v);
        });
        box.Width = 110;
        return box;
    }

    private static Control Toggle(string label, bool on, Action<bool> set)
    {
        var box = new CheckBox
        {
            Content = label,
            IsChecked = on,
            FontSize = PictosEditorPanels.FontInput,
            Foreground = Cream,
            Margin = new Thickness(0, 4, 0, 8),
        };
        box.IsCheckedChanged += (_, _) => set(box.IsChecked == true);
        return box;
    }

    private static TextBox MakeBox(string text, Action<string> onChange)
    {
        var box = new TextBox
        {
            Text = text,
            FontSize = PictosEditorPanels.FontInput,
            Foreground = Cream,
            Width = 160,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        box.LostFocus += (_, _) => onChange(box.Text ?? "");
        box.KeyDown += (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Enter) return;
            onChange(box.Text ?? "");
            e.Handled = true;
        };
        return box;
    }

    private static Control Labeled(string label, Control input)
    {
        var line = new Grid
        {
            ColumnDefinitions = ColumnDefinitions.Parse($"{PictosEditorPanels.LabelCol + 60},*"),
            Margin = new Thickness(0, 4),
        };
        var lab = new TextBlock
        {
            Text = label,
            Foreground = Cream,
            FontSize = PictosEditorPanels.FontLabel,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(lab, 0);
        Grid.SetColumn(input, 1);
        line.Children.Add(lab);
        line.Children.Add(input);
        return line;
    }
}
