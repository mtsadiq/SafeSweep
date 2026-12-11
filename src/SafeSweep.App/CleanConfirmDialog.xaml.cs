using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using SafeSweep.App.Services;
using SafeSweep.App.ViewModels;
using SafeSweep.Core.Models;

namespace SafeSweep.App;

public partial class CleanConfirmDialog : Window
{
    private readonly bool _requiresTyping;

    public CleanConfirmDialog(IReadOnlyList<ItemViewModel> items)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeManager.ApplyWindowTitleBar(this);

        var sorted = items
            .OrderByDescending(i => i.Tier == CleanupTier.Risk ? 2 : i.Tier == CleanupTier.Moderate ? 1 : 0)
            .ThenByDescending(i => i.SizeBytes)
            .ToList();

        var total = sorted.Sum(i => i.SizeBytes);
        var highest = sorted.Any(i => i.Tier == CleanupTier.Risk)
            ? CleanupTier.Risk
            : sorted.Any(i => i.Tier == CleanupTier.Moderate) ? CleanupTier.Moderate : CleanupTier.Safe;

        _requiresTyping = highest == CleanupTier.Risk;

        headerText.Text = $"{highest.ToDisplay()} cleanup";
        noteText.Text = highest switch
        {
            CleanupTier.Risk =>
                "These items are rated Risk. Deleting them is irreversible and may require re-downloading large files or re-syncing data.",
            CleanupTier.Moderate =>
                "These items regenerate, but rebuilding or re-downloading may be slow.",
            _ =>
                "These items are safe to delete and will regenerate automatically."
        };

        itemsList.ItemsSource = sorted;
        totalText.Text = $"Total: {ItemViewModel.FormatSize(total)}";

        typePanel.Visibility = _requiresTyping ? Visibility.Visible : Visibility.Collapsed;
        confirmBtn.IsEnabled = !_requiresTyping;
        confirmBtn.IsDefault = !_requiresTyping;

        if (_requiresTyping)
        {
            confirmBtn.Style = (Style)FindResource("DialogDangerButton");
            Loaded += (_, _) => typeBox.Focus();
        }
    }

    private void TypeBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_requiresTyping)
            confirmBtn.IsEnabled = string.Equals(typeBox.Text.Trim(), "CLEAN", StringComparison.OrdinalIgnoreCase);
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
