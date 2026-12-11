using System.Linq;
using System.Windows;
using System.Windows.Controls;
using SafeSweep.App.ViewModels;
using SafeSweep.Core.Models;

namespace SafeSweep.App;

public partial class CleanConfirmDialog : Window
{
    private readonly bool _requiresTyping;

    public CleanConfirmDialog(IReadOnlyList<ItemViewModel> items)
    {
        InitializeComponent();

        var total = items.Sum(i => i.SizeBytes);
        var highest = items.Any(i => i.Tier == CleanupTier.Risk)
            ? CleanupTier.Risk
            : items.Any(i => i.Tier == CleanupTier.Moderate) ? CleanupTier.Moderate : CleanupTier.Safe;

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

        itemsList.ItemsSource = items;
        totalText.Text = $"Total: {ItemViewModel.FormatSize(total)}";

        typePanel.Visibility = _requiresTyping ? Visibility.Visible : Visibility.Collapsed;
        confirmBtn.IsEnabled = !_requiresTyping;
    }

    private void TypeBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_requiresTyping)
            confirmBtn.IsEnabled = typeBox.Text.Trim() == "CLEAN";
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
