using System.Collections.Specialized;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using WinSlim.App.ViewModels;
using WinSlim.Core.Models;
using WinSlim.Core.Services;

namespace WinSlim.App.Views;

// Jendela utama frameless WinSlim dengan persistensi posisi/ukuran/Maximized dan file picker preset JSON
[SupportedOSPlatform("windows")]
public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly PortableStorageService _storage;
    private PixelPoint _lastNormalPosition;
    private Size _lastNormalSize = new(1280, 800);
    private bool _hasTrackedNormalBounds;
    private bool _restoreMaximizedOnOpen;
    private bool _isResizingLogs;
    private double _logsResizeStartY;
    private double _logsResizeStartHeight;
    private const double MinLogsHeight = 100;
    private const double DefaultLogsHeight = 180;
    private const double MinWorkspaceContentHeight = 120;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = null!;
        _storage = null!;
    }

    public MainWindow(MainWindowViewModel viewModel, PortableStorageService storage)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _storage = storage;
        DataContext = _viewModel;

        // Wire drag area dan double-click maximize pada custom titlebar & sidebar header
        TitleBarDragArea.PointerPressed += OnTitleBarPointerPressed;
        TitleBarDragArea.DoubleTapped += OnTitleBarDoubleTapped;
        SidebarDragArea.PointerPressed += OnTitleBarPointerPressed;
        SidebarDragArea.DoubleTapped += OnTitleBarDoubleTapped;

        // Wire drag resize vertikal pada batas atas panel Live Logs
        LogsResizeHandle.PointerPressed += OnLogsResizePointerPressed;
        LogsResizeHandle.PointerMoved += OnLogsResizePointerMoved;
        LogsResizeHandle.PointerReleased += OnLogsResizePointerReleased;
        LogsResizeHandle.PointerCaptureLost += OnLogsResizePointerCaptureLost;
        LogsResizeHandle.DoubleTapped += OnLogsResizeDoubleTapped;

        // Shortcut Ctrl+B untuk melipat/membuka sidebar
        KeyDown += OnWindowKeyDown;

        // Wire FilePicker callback untuk Export / Import Profile JSON
        _viewModel.PickSaveJsonPathAsync = PickSaveJsonFileAsync;
        _viewModel.PickOpenJsonPathAsync = PickOpenJsonFileAsync;

        Opened += OnWindowOpened;
        PositionChanged += OnWindowPositionChanged;
        PropertyChanged += OnWindowPropertyChanged;
        Closing += OnWindowClosing;
        _viewModel.LogEntries.CollectionChanged += OnLogEntriesChanged;

        RestoreSavedWindowState();
    }

    private void OnWindowOpened(object? sender, EventArgs e)
    {
        if (_restoreMaximizedOnOpen && WindowState != WindowState.Maximized)
        {
            WindowState = WindowState.Maximized;
        }
        else if (WindowState == WindowState.Normal)
        {
            _lastNormalPosition = Position;
            _hasTrackedNormalBounds = true;
        }

        UpdateMaximizeGlyph();
        _ = _viewModel.InitializeAsync();
    }

    private void RestoreSavedWindowState()
    {
        var saved = _storage.LoadWindowState();
        var screens = GetOrderedScreens();

        var validated = PortableStorageService.ValidateWindowBounds(saved, screens, MinWidth, MinHeight);

        Width = validated.Width;
        Height = validated.Height;
        _lastNormalSize = new Size(validated.Width, validated.Height);

        if (validated.HasCustomPosition)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(validated.X, validated.Y);
            _lastNormalPosition = Position;
            _hasTrackedNormalBounds = true;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            _hasTrackedNormalBounds = false;
        }

        if (validated.IsMaximized)
        {
            _restoreMaximizedOnOpen = true;
            WindowState = WindowState.Maximized;
        }
    }

    private List<ScreenBoundsRect> GetOrderedScreens()
    {
        var result = new List<ScreenBoundsRect>();
        var primary = Screens.Primary;
        if (primary is not null)
        {
            result.Add(new ScreenBoundsRect(
                primary.WorkingArea.X,
                primary.WorkingArea.Y,
                primary.WorkingArea.Width,
                primary.WorkingArea.Height,
                primary.Scaling));
        }

        foreach (var s in Screens.All)
        {
            if (primary is not null && s.WorkingArea == primary.WorkingArea)
            {
                continue;
            }

            result.Add(new ScreenBoundsRect(
                s.WorkingArea.X,
                s.WorkingArea.Y,
                s.WorkingArea.Width,
                s.WorkingArea.Height,
                s.Scaling));
        }

        return result;
    }

    private void OnWindowPositionChanged(object? sender, PixelPointEventArgs e)
    {
        if (WindowState == WindowState.Normal)
        {
            _lastNormalPosition = e.Point;
            _hasTrackedNormalBounds = true;
        }
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == WindowStateProperty)
        {
            UpdateMaximizeGlyph();
            ClampLogsPanelHeightToWindow();
        }
        else if (e.Property == ClientSizeProperty || e.Property == WidthProperty || e.Property == HeightProperty)
        {
            if (WindowState == WindowState.Normal
                && Bounds.Width >= MinWidth
                && Bounds.Height >= MinHeight)
            {
                _lastNormalSize = new Size(Bounds.Width, Bounds.Height);
            }

            ClampLogsPanelHeightToWindow();
        }
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.LogEntries.CollectionChanged -= OnLogEntriesChanged;
        }

        try
        {
            var isMax = WindowState == WindowState.Maximized;
            var isNormal = WindowState == WindowState.Normal;
            var hasValidPos = isNormal || _hasTrackedNormalBounds;
            var pos = !isNormal && _hasTrackedNormalBounds ? _lastNormalPosition : Position;
            var width = !isNormal ? _lastNormalSize.Width : (Bounds.Width >= MinWidth ? Bounds.Width : Width);
            var height = !isNormal ? _lastNormalSize.Height : (Bounds.Height >= MinHeight ? Bounds.Height : Height);

            _storage.SaveWindowState(new WindowStateData
            {
                X = pos.X,
                Y = pos.Y,
                Width = width,
                Height = height,
                IsMaximized = isMax,
                HasCustomPosition = hasValidPos
            });
        }
        catch
        {
            // Jangan blokir penutupan jendela bila gagal menulis window-state.json
        }
    }

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void OnTitleBarDoubleTapped(object? sender, TappedEventArgs e)
    {
        ToggleMaximize();
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.B)
        {
            _viewModel.ToggleSidebarCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnLogsResizePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _isResizingLogs = true;
        _logsResizeStartY = e.GetPosition(this).Y;
        _logsResizeStartHeight = _viewModel.LogsPanelHeight;
        LogsResizeHandle.Classes.Add("dragging");
        e.Pointer.Capture(LogsResizeHandle);
        e.Handled = true;
    }

    private void OnLogsResizePointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_isResizingLogs)
        {
            return;
        }

        var currentY = e.GetPosition(this).Y;
        var deltaY = _logsResizeStartY - currentY;
        var targetHeight = _logsResizeStartHeight + deltaY;
        _viewModel.LogsPanelHeight = Math.Clamp(targetHeight, MinLogsHeight, GetMaxLogsHeight());
        e.Handled = true;
    }

    private void OnLogsResizePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isResizingLogs)
        {
            return;
        }

        FinishLogsResize(e.Pointer);
        e.Handled = true;
    }

    private void OnLogsResizePointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (!_isResizingLogs)
        {
            return;
        }

        FinishLogsResize(null);
    }

    private void OnLogsResizeDoubleTapped(object? sender, TappedEventArgs e)
    {
        _viewModel.LogsPanelHeight = Math.Clamp(DefaultLogsHeight, MinLogsHeight, GetMaxLogsHeight());
        _viewModel.CommitLogsPanelHeight();
        e.Handled = true;
    }

    private void FinishLogsResize(IPointer? pointer)
    {
        _isResizingLogs = false;
        LogsResizeHandle.Classes.Remove("dragging");
        if (pointer is not null && Equals(pointer.Captured, LogsResizeHandle))
        {
            pointer.Capture(null);
        }
        _viewModel.CommitLogsPanelHeight();
    }

    private double GetMaxLogsHeight()
    {
        // Sisakan topbar (44px), splitter (6px), dan ruang minimal konten workspace (120px)
        var containerHeight = RightWorkspaceGrid.Bounds.Height > 0
            ? RightWorkspaceGrid.Bounds.Height
            : Math.Max(Bounds.Height - 26, MinHeight - 26);

        return Math.Max(MinLogsHeight, containerHeight - 44 - 6 - MinWorkspaceContentHeight);
    }

    private void ClampLogsPanelHeightToWindow()
    {
        if (_viewModel is null || RightWorkspaceGrid is null || RightWorkspaceGrid.Bounds.Height <= 0)
        {
            return;
        }

        var max = GetMaxLogsHeight();
        if (_viewModel.LogsPanelHeight > max)
        {
            _viewModel.LogsPanelHeight = max;
        }
    }

    private void OnLogEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action is NotifyCollectionChangedAction.Add or NotifyCollectionChangedAction.Reset)
        {
            Dispatcher.UIThread.Post(() => LogsScrollViewer?.ScrollToEnd(), DispatcherPriority.Background);
        }
    }

    private async void OnCopyLogsClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is null || _viewModel.LogEntries.Count == 0)
        {
            return;
        }

        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is null)
            {
                return;
            }

            var text = string.Join(Environment.NewLine, _viewModel.LogEntries.Select(entry => entry.FormattedLine));
            await clipboard.SetTextAsync(text);
            _viewModel.ShowToast("Logs Copied", $"Copied {_viewModel.LogEntries.Count} log entries to clipboard.", LogLevel.Info);
        }
        catch (Exception ex)
        {
            _viewModel.ShowToast("Copy Failed", ex.Message, LogLevel.Warning);
        }
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void OnMaximizeRestoreClick(object? sender, RoutedEventArgs e)
    {
        ToggleMaximize();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
        UpdateMaximizeGlyph();
    }

    private void UpdateMaximizeGlyph()
    {
        if (MaximizeGlyph is not null)
        {
            MaximizeGlyph.Text = WindowState == WindowState.Maximized ? "❐" : "▢";
        }
    }

    private async Task<string?> PickSaveJsonFileAsync(string suggestedName)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export WinSlim Preset Profile",
            SuggestedFileName = suggestedName,
            DefaultExtension = "json",
            FileTypeChoices =
            [
                new FilePickerFileType("WinSlim Profile JSON") { Patterns = ["*.json"] }
            ]
        });

        return file?.TryGetLocalPath();
    }

    private async Task<string?> PickOpenJsonFileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import WinSlim Preset Profile",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("WinSlim Profile JSON") { Patterns = ["*.json"] }
            ]
        });

        return files.FirstOrDefault()?.TryGetLocalPath();
    }
}
