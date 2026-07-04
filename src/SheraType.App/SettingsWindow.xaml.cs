using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SheraType.App.Services;
using SheraType.Core.Settings;
using SheraType.Core.Storage;
using Forms = System.Windows.Forms;

namespace SheraType.App;

public partial class SettingsWindow : Window
{
    private readonly ObservableCollection<string> _ignoredProcesses = new();
    private string _selectedDataPath;

    public SettingsWindow(AppSettings settings)
    {
        Settings = settings;
        _selectedDataPath = SheraTypePaths.AppDataRoot;
        InitializeComponent();
        IgnoredProcessList.ItemsSource = _ignoredProcesses;
        LoadSettings();
    }

    public AppSettings Settings { get; private set; }
    public bool Saved { get; private set; }

    private void LoadSettings()
    {
        StartWithWindowsBox.IsChecked = StartupService.IsEnabled();
        DataPathBox.Text = _selectedDataPath;

        _ignoredProcesses.Clear();
        foreach (var process in Settings.IgnoredProcesses.Select(NormalizeProcessName).Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            _ignoredProcesses.Add(process);
        }
    }

    private void AddIgnoredProcessButton_Click(object sender, RoutedEventArgs e)
    {
        AddIgnoredProcess(IgnoredProcessInput.Text);
        IgnoredProcessInput.Clear();
        IgnoredProcessInput.Focus();
    }

    private void IgnoredProcessInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        AddIgnoredProcessButton_Click(sender, e);
    }

    private void IgnoredProcessInput_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        IgnoredProcessInputFrame.BorderBrush = (System.Windows.Media.Brush)FindResource("PrimaryBrush");
    }

    private void IgnoredProcessInput_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        IgnoredProcessInputFrame.BorderBrush = (System.Windows.Media.Brush)FindResource("LineBrush");
    }

    private void AddIgnoredProcess(string? rawProcessName)
    {
        var processName = NormalizeProcessName(rawProcessName);
        if (processName.Length == 0)
        {
            return;
        }

        if (_ignoredProcesses.Any(p => string.Equals(p, processName, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        _ignoredProcesses.Add(processName);
        IgnoredProcessList.SelectedItem = processName;
        IgnoredProcessList.ScrollIntoView(processName);
    }

    private void IgnoredProcessList_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Delete || IgnoredProcessList.SelectedItem is not string process)
        {
            return;
        }

        e.Handled = true;
        _ignoredProcesses.Remove(process);
    }

    private static string NormalizeProcessName(string? value)
    {
        var processName = Path.GetFileName((value ?? string.Empty).Trim().Trim('"')).ToLowerInvariant();
        if (processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            processName = processName[..^4];
        }

        return processName.Length == 0 ? string.Empty : processName + ".exe";
    }

    private void ChangeDataPathButton_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = "选择 SheraType 数据位置",
            SelectedPath = Directory.Exists(_selectedDataPath)
                ? _selectedDataPath
                : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() == Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            _selectedDataPath = dialog.SelectedPath;
            DataPathBox.Text = _selectedDataPath;
        }
    }

    private void OpenDataPathButton_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_selectedDataPath);
        Process.Start(new ProcessStartInfo
        {
            FileName = _selectedDataPath,
            UseShellExecute = true
        });
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = string.Empty;

        try
        {
            if (!string.Equals(
                    Path.TrimEndingDirectorySeparator(SheraTypePaths.AppDataRoot),
                    Path.TrimEndingDirectorySeparator(Path.GetFullPath(_selectedDataPath)),
                    StringComparison.OrdinalIgnoreCase))
            {
                SheraTypePaths.ChangeDataRoot(_selectedDataPath);
            }

            StartupService.SetEnabled(StartWithWindowsBox.IsChecked == true);
            Settings.StartWithWindows = StartWithWindowsBox.IsChecked == true;
            Settings.IgnoredProcesses = _ignoredProcesses
                .Select(p => p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? p[..^4] : p)
                .ToArray();
            Saved = true;
            Close();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            ErrorText.Text = ex.Message;
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Saved = false;
        Close();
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

}
