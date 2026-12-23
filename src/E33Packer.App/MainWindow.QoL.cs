using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using E33ModEditor.Core;
using static E33Packer.App.AppLocalization;

namespace E33Packer.App;

public sealed partial class MainWindow
{
    private Control BuildQoLTab()
    {
        return Stack(
            Note(T("Convenience changes. Core balance is unchanged.")),
            Card(BuildPartyFormationCard()),
            Card(BuildPictoQolCard()),
            Card(BuildBattleProcCard()),
            Card(BuildLightStainCard()),
            Card(BuildTargetGlowCard()),
            Card(BuildWeaponQolCard()),
            Card(BuildBuildQolCard()));
    }

    private Control BuildPartyFormationCard()
    {
        var cshape = _profile.GetPartyFormationKind() == PartyFiveKit.FormationKind.CShape;
        return Stack(
            Head(T("Party formation")),
            Note(T("Party of Five always fields all five members. Choose the two-row layout or the C-shape crescent.")),
            ComboRow(T("Formation"),
                new[]
                {
                    T("Two-row (1/2 front, 3/5/4 back)"),
                    T("C-shape (1-5 left to right, no row damage)"),
                },
                cshape ? 1 : 0,
                i => _profile.PartyFormation = i == 1 ? "CShape" : "TwoRow",
                T("The C-shape opens toward the enemies. It has no front/back rows, so back-row damage is disabled.")));
    }

    private Control BuildPictoQolCard()
    {
        var q = _profile.QoL;
        return Stack(
            Head(T("Picto mastery")),
            Toggle(T("Instant Picto mastery"), q.PictoMastery == "instant",
                v => q.PictoMastery = v ? "instant" : "none",
                T("A found picto is mastered immediately. It does not grant pictos you have not found.")));
    }

    private Control BuildBattleProcCard()
    {
        var q = _profile.QoL;
        var capRow = IntRow(T("Max battle proc cards"), q.PictoPopupCap,
            0, PictoPopupCapKit.MaxCap, v => q.PictoPopupCap = v,
            tooltip: T("Limits how many picto/passive cards can stack on screen during battle. Set 0 to hide them completely."));
        var limit = Toggle(T("Limit battle proc cards"), q.LimitBattleProcCards,
            v => q.LimitBattleProcCards = v,
            T("When off, the vanilla unlimited stack is used. When on, the number below is the maximum; 0 hides every proc card."));
        EnableWith(limit, capRow);

        return Stack(
            Head(T("Battle proc cards")),
            limit,
            capRow);
    }

    private Control BuildLightStainCard()
    {
        var q = _profile.QoL;
        return Stack(
            Head(T("Light stains")),
            Toggle(T("Restore Light-stain substitution for Lune"), q.LightStainWildcard,
                v => q.LightStainWildcard = v,
                T("A held Light stain can cover another missing element. Elemental Genesis, Cataclysm and Mayhem stay strict.")),
            Note(T("Only this substitution changes. Ultima Noir still requires 4 Dark stains; no other move or value changes.")));
    }

    private Control BuildTargetGlowCard()
    {
        var q = _profile.QoL;
        return Stack(
            Head(T("Target glow")),
            Toggle(T("Show a coloured glow on the selected ally"), q.TargetGlow,
                v => q.TargetGlow = v,
                T("Quality-of-life targeting aid. Off by default.")));
    }

    private Control BuildWeaponQolCard()
    {
        var q = _profile.QoL;
        var levelsRow = IntRow(T("Levels per hold"), q.BulkUpgradeLevels, 1,
            WeaponBulkUpgradeKit.BulkLevels,
            v => q.BulkUpgradeLevels = v, tooltip: T("Maximum levels added by one hold."));
        var bulkToggle = Toggle(T("Bulk upgrade"), q.BulkUpgradeEnabled,
            v => q.BulkUpgradeEnabled = v,
            T("Hold to upgrade multiple levels at once, up to the current catalyst tier limit."));
        EnableWith(bulkToggle, levelsRow);

        return Stack(
            Head(T("Weapon upgrades")),
            bulkToggle,
            levelsRow);
    }

    private Control BuildBuildQolCard()
    {
        var autoOutput = new CheckBox
        {
            Content = T("Open the install folder after a build"),
            IsChecked = _app.AutoOpenOutput,
            Foreground = Cream,
            FontSize = 13,
        };
        ToolTip.SetTip(autoOutput, T("Open the game's ~mods folder when the build finishes."));
        autoOutput.IsCheckedChanged += (_, _) =>
        {
            _app.AutoOpenOutput = autoOutput.IsChecked == true;
            _app.Save();
        };
        var autoSpoiler = new CheckBox
        {
            Content = T("Open the spoiler folder after a build"),
            IsChecked = _app.AutoOpenSpoiler,
            Foreground = Cream,
            FontSize = 13,
        };
        ToolTip.SetTip(autoSpoiler,
            T("Open the folder that contains the generated spoiler page."));
        autoSpoiler.IsCheckedChanged += (_, _) =>
        {
            _app.AutoOpenSpoiler = autoSpoiler.IsChecked == true;
            _app.Save();
        };

        return Stack(
            Head(T("Build convenience")),
            autoOutput,
            autoSpoiler);
    }
}
