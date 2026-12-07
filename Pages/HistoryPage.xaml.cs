using System.Collections.ObjectModel;
using Tron.Models;
using Tron.Services;

namespace Tron.Pages;

public partial class HistoryPage : ContentPage
{
    private readonly HistoryService _history;

    public ObservableCollection<HistoryEntry> Entries { get; } = new();

    public HistoryPage(HistoryService history)
    {
        InitializeComponent();
        _history = history;
        HistoryView.ItemsSource = Entries;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimateInAsync(RootLayout);
        LoadHistory();
    }

    private void LoadHistory()
    {
        Entries.Clear();

        foreach (var entry in _history.GetHistory())
            Entries.Add(entry);
    }

    private void OnClearClicked(object sender, EventArgs e)
    {
        _history.Clear();
        LoadHistory();
    }
}
