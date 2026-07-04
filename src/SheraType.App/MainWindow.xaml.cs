using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using SheraType.App.Services;
using SheraType.Core.Models;
using SheraType.Core.Settings;
using SheraType.Core.Storage;
using SheraType.Core.Text;

namespace SheraType.App;

public partial class MainWindow : Window
{
    private readonly JsonSnippetStore _snippetStore = new();
    private readonly JsonSettingsStore _settingsStore = new();
    private readonly PlaceholderEngine _placeholderEngine = new();
    private readonly TextInjector _injector = new();
    private readonly ObservableCollection<Snippet> _snippets = new();
    private ICollectionView? _snippetView;
    private AppSettings _settings = new();
    private KeyboardHookService? _keyboardHook;
    private HotkeyService? _hotkeyService;
    private TrayIconService? _trayIcon;
    private readonly System.Windows.Threading.DispatcherTimer _autosaveTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private bool _loaded;
    private bool _isSaving;
    private bool _isReallyExiting;
    private bool _closeBalloonShown;
    private bool _isUpdatingSelectionUi;

    public MainWindow()
    {
        InitializeComponent();
        SnippetList.ItemsSource = _snippets;
        _autosaveTimer.Tick += AutosaveTimer_Tick;
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        _settings = await _settingsStore.LoadAsync();
        foreach (var snippet in await _snippetStore.LoadAsync())
        {
            _snippets.Add(snippet);
        }

        _snippetView = CollectionViewSource.GetDefaultView(_snippets);
        _snippetView.Filter = FilterSnippet;
        if (_snippets.Count > 0) SnippetList.SelectedIndex = 0;

        ApplySettingsToUi();
        ApplySelectedSnippetState();
        StartBackgroundServices();
        StatusText.Text = $"已加载 {_snippets.Count} 个片段";
    }

    private void StartBackgroundServices()
    {
        _keyboardHook = new KeyboardHookService(
            () => _snippets.ToList(),
            () => _settings,
            (snippet, trigger) => Dispatcher.BeginInvoke(async () => await ExpandSnippetAsync(snippet, trigger.Length, copyOnly: false)));
        _keyboardHook.Start();

        _hotkeyService = new HotkeyService();
        _hotkeyService.Register(new WindowInteropHelper(this), ShowSearchBar);

        _trayIcon = new TrayIconService(
            showMain: () => Dispatcher.Invoke(ShowMainWindow),
            showSearch: () => Dispatcher.Invoke(ShowSearchBar),
            toggleEnabled: () => Dispatcher.Invoke(ToggleEnabled),
            isEnabled: () => _settings.IsExpansionEnabled,
            exit: () => Dispatcher.Invoke(ExitFromTray));
    }

    private void ShowMainWindow()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private bool FilterSnippet(object obj)
    {
        if (obj is not Snippet snippet) return false;
        var q = FilterBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(q)) return true;
        return snippet.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
            || snippet.Trigger.Contains(q, StringComparison.OrdinalIgnoreCase)
            || snippet.Body.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void ApplySettingsToUi()
    {
        ExpansionStateText.Text = _settings.IsExpansionEnabled ? "已开启" : "已关闭";
        ExpansionStateDot.Fill = GetBrush(_settings.IsExpansionEnabled ? "ActiveBrush" : "OffBrush");
        PauseButton.Foreground = GetBrush(_settings.IsExpansionEnabled ? "ActiveBrush" : "OffBrush");
        PauseButton.Background = GetBrush(_settings.IsExpansionEnabled ? "ActiveSoftBrush" : "OffSoftBrush");
        PauseButton.BorderBrush = GetBrush(_settings.IsExpansionEnabled ? "ActiveLineBrush" : "OffLineBrush");
    }

    private System.Windows.Media.Brush GetBrush(string key) => (System.Windows.Media.Brush)FindResource(key);

    private async Task SaveAllAsync(string statusPrefix = "已保存")
    {
        if (_isSaving) return;
        _isSaving = true;
        foreach (var snippet in _snippets)
        {
            snippet.UpdatedAt = DateTimeOffset.Now;
        }
        try
        {
            await _snippetStore.SaveAsync(_snippets);
            await _settingsStore.SaveAsync(_settings);
            _snippetView?.Refresh();
            StatusText.Text = $"{statusPrefix} {DateTime.Now:HH:mm:ss}";
        }
        finally
        {
            _isSaving = false;
        }
    }

    private async Task<bool> ExpandSnippetAsync(Snippet snippet, int deleteTriggerLength, bool copyOnly)
    {
        var clipboardText = _injector.TryGetClipboardText();
        var expanded = snippet.IsBuiltIn
            ? new ExpansionResult(BuiltInSnippetFormatter.Expand(snippet), 0)
            : _placeholderEngine.Expand(snippet.Body, clipboardText);

        snippet.UseCount++;
        snippet.LastUsedAt = DateTimeOffset.Now;
        snippet.UpdatedAt = DateTimeOffset.Now;
        await _snippetStore.SaveAsync(_snippets);

        if (copyOnly)
        {
            System.Windows.Clipboard.SetText(expanded.Text);
            StatusText.Text = $"已复制：{snippet.Title}";
            return true;
        }

        var injected = await _injector.DeleteAndInjectAsync(deleteTriggerLength, expanded.Text, expanded.CursorBackSteps, _settings);
        StatusText.Text = injected
            ? $"已展开：{snippet.Title}"
            : $"插入失败：{snippet.Title}。目标窗口可能以管理员权限运行。";
        return injected;
    }

    private void ShowSearchBar()
    {
        var target = NativeMethods.GetForegroundWindow();
        var window = new SearchBarWindow(_snippets.ToList(), async (snippet, copyOnly) =>
        {
            if (!copyOnly && target != IntPtr.Zero)
            {
                NativeMethods.SetForegroundWindow(target);
                await Task.Delay(90);
            }
            await ExpandSnippetAsync(snippet, deleteTriggerLength: 0, copyOnly);
        })
        {
            Owner = this
        };
        window.Show();
    }

    private void ToggleEnabled()
    {
        _settings.IsExpansionEnabled = !_settings.IsExpansionEnabled;
        ApplySettingsToUi();
        StatusText.Text = _settings.IsExpansionEnabled ? "已开启" : "已关闭";
        _ = _settingsStore.SaveAsync(_settings);
    }

    private void FilterBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => _snippetView?.Refresh();

    private void EditorChanged(object sender, RoutedEventArgs e) => ScheduleAutosave();

    private void SnippetList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        ApplySelectedSnippetState();
    }

    private void ApplySelectedSnippetState()
    {
        if (!_loaded) return;
        _isUpdatingSelectionUi = true;
        try
        {
            var snippet = SnippetList.SelectedItem as Snippet;
            var isBuiltIn = snippet?.IsBuiltIn == true;
            TitleBox.IsReadOnly = isBuiltIn;
            TriggerBox.IsReadOnly = isBuiltIn;
            BodyBox.IsReadOnly = isBuiltIn;
            DuplicateButton.IsEnabled = snippet is not null && !isBuiltIn;
            BuiltInFormatPanel.Visibility = isBuiltIn ? Visibility.Visible : Visibility.Collapsed;

            RefreshBuiltInFormatChoices(snippet);
        }
        finally
        {
            _isUpdatingSelectionUi = false;
        }
    }

    private void RefreshBuiltInFormatChoices(Snippet? snippet)
    {
        BuiltInFormatChoices.Children.Clear();
        if (snippet is null || !snippet.IsBuiltIn || snippet.BuiltInKind is SnippetBuiltInKind.None)
        {
            BuiltInPreviewText.Text = "当前输出：";
            return;
        }

        snippet.Format = BuiltInSnippetFormatter.NormalizeFormat(snippet.BuiltInKind, snippet.Format);
        BuiltInPreviewText.Text = $"当前输出：{BuiltInSnippetFormatter.Expand(snippet)}";
        foreach (var option in BuiltInSnippetFormatter.GetFormatOptions(snippet.BuiltInKind))
        {
            var choice = new System.Windows.Controls.RadioButton
            {
                Content = option.Label,
                GroupName = $"BuiltInFormat-{snippet.Id}",
                Tag = option.Format,
                Style = (Style)FindResource("OptionRadioButton"),
                IsChecked = option.Format == snippet.Format,
                ToolTip = option.Format
            };
            choice.Checked += BuiltInFormatChoice_Checked;
            BuiltInFormatChoices.Children.Add(choice);
        }
    }

    private void BuiltInFormatChoice_Checked(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingSelectionUi) return;
        if (sender is not System.Windows.Controls.RadioButton choice || choice.Tag is not string format) return;
        if (SnippetList.SelectedItem is not Snippet snippet || !snippet.IsBuiltIn) return;

        snippet.Format = format;
        BuiltInPreviewText.Text = $"当前输出：{BuiltInSnippetFormatter.Expand(snippet)}";
        _snippetView?.Refresh();
        ScheduleAutosave();
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var snippet = new Snippet
        {
            Title = "新片段",
            Trigger = ";new",
            Body = "在这里输入要展开的内容 {{cursor}}",
            ExpandOnSpace = _settings.DefaultExpandOnSpace,
            ExpandOnEnter = _settings.DefaultExpandOnEnter,
            ExpandOnTab = _settings.DefaultExpandOnTab
        };
        _snippets.Add(snippet);
        SnippetList.SelectedItem = snippet;
        await SaveAllAsync();
    }

    private async void DuplicateButton_Click(object sender, RoutedEventArgs e)
    {
        if (SnippetList.SelectedItem is not Snippet source) return;
        if (source.IsBuiltIn)
        {
            StatusText.Text = "系统默认片段不能复制";
            return;
        }

        var copy = new Snippet
        {
            Title = source.Title + " 副本",
            Trigger = source.Trigger + "2",
            Body = source.Body,
            IsEnabled = source.IsEnabled,
            IsFavorite = source.IsFavorite,
            ExpandOnSpace = source.ExpandOnSpace,
            ExpandOnEnter = source.ExpandOnEnter,
            ExpandOnTab = source.ExpandOnTab
        };
        _snippets.Add(copy);
        SnippetList.SelectedItem = copy;
        await SaveAllAsync();
    }

    private async Task DeleteSelectedSnippetAsync()
    {
        if (SnippetList.SelectedItem is not Snippet snippet) return;
        if (snippet.IsBuiltIn)
        {
            StatusText.Text = "系统默认片段不能删除";
            return;
        }

        var dialog = new ConfirmDialog("删除片段", $"删除“{snippet.Title}”？这个操作不能撤销。")
        {
            Owner = this
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        _snippets.Remove(snippet);
        await SaveAllAsync();
    }

    private async void SnippetList_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Delete) return;
        e.Handled = true;
        await DeleteSelectedSnippetAsync();
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e) => ShowSearchBar();

    private async void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await SaveAllAsync("已保存");
            var window = new SettingsWindow(_settings)
            {
                Owner = this
            };
            window.ShowDialog();
            if (!window.Saved)
            {
                return;
            }

            _settings = window.Settings;
            await SaveAllAsync("已保存");
            ApplySettingsToUi();
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
        }
    }

    private void PauseButton_Click(object sender, RoutedEventArgs e) => ToggleEnabled();

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void ExitFromTray()
    {
        _isReallyExiting = true;
        System.Windows.Application.Current.Shutdown();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInsideButton(e.OriginalSource as DependencyObject))
        {
            return;
        }

        DragMove();
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is System.Windows.Controls.Button)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void ScheduleAutosave()
    {
        if (!_loaded) return;
        _autosaveTimer.Stop();
        StatusText.Text = "正在编辑";
        _autosaveTimer.Start();
    }

    private async void AutosaveTimer_Tick(object? sender, EventArgs e)
    {
        _autosaveTimer.Stop();
        await SaveAllAsync("已自动保存");
    }

    private async void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        _autosaveTimer.Stop();
        if (!_isReallyExiting)
        {
            e.Cancel = true;
            Hide();
            await SaveAllAsync("已自动保存");
            if (!_closeBalloonShown)
            {
                _trayIcon?.ShowBalloon("SheraType 仍在运行", "从系统托盘可以重新打开或退出。");
                _closeBalloonShown = true;
            }
            return;
        }

        await SaveAllAsync("已保存");
        _keyboardHook?.Dispose();
        _hotkeyService?.Dispose();
        _trayIcon?.Dispose();
    }
}
