using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using SheraType.Core.Models;
using SheraType.Core.Text;

namespace SheraType.App;

public partial class SearchBarWindow : Window
{
    private readonly IReadOnlyList<Snippet> _allSnippets;
    private readonly Func<Snippet, bool, Task> _onPick;
    private readonly ObservableCollection<Snippet> _results = new();

    public SearchBarWindow(IReadOnlyList<Snippet> snippets, Func<Snippet, bool, Task> onPick)
    {
        InitializeComponent();
        _allSnippets = snippets;
        _onPick = onPick;
        ResultsList.ItemsSource = _results;
        RefreshResults();
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        QueryBox.Focus();
    }

    private void QueryBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => RefreshResults();

    private void RefreshResults()
    {
        _results.Clear();
        foreach (var snippet in SnippetSearch.Search(_allSnippets, QueryBox.Text, 20))
        {
            _results.Add(snippet);
        }
        if (_results.Count > 0 && ResultsList.SelectedIndex < 0)
        {
            ResultsList.SelectedIndex = 0;
        }
    }

    private async void QueryBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            return;
        }
        if (e.Key == Key.Down)
        {
            ResultsList.Focus();
            if (ResultsList.SelectedIndex < 0 && ResultsList.Items.Count > 0) ResultsList.SelectedIndex = 0;
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await PickSelectedAsync((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control);
        }
    }

    private async void ResultsList_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            return;
        }
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await PickSelectedAsync((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control);
        }
    }

    private async void ResultsList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await PickSelectedAsync(copyOnly: false);

    private async Task PickSelectedAsync(bool copyOnly)
    {
        if (ResultsList.SelectedItem is not Snippet snippet) return;
        Hide();
        await _onPick(snippet, copyOnly);
        Close();
    }
}
