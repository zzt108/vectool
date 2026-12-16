using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using VecTool.Studio.ViewModels.RecentFiles;

namespace VecTool.Studio.Views;

/// <summary>Recent files list: drag out, drop in, double-tap, right-click selection, row colours.</summary>
public partial class RecentFilesView : UserControl
{
    private const double DragThreshold = 4;

    private readonly DataGrid _grid;
    private RecentFilesViewModel? _viewModel;
    private bool _restoringSelection;

    // Drag out: storage files of the current selection, resolved ahead so nothing is awaited before DoDragDropAsync.
    private IReadOnlyList<IStorageFile> _dragFiles = Array.Empty<IStorageFile>();
    private int _dragFilesVersion;

    // Press state for drag out; a press on a row of a multi-selection keeps the selection until release.
    private Point? _pressPoint;
    private DataGridRow? _pressRow;
    private bool _collapseOnRelease;

    public RecentFilesView()
    {
        AvaloniaXamlLoader.Load(this);
        _grid = this.FindControl<DataGrid>("FilesGrid")!;

        _grid.LoadingRow += OnLoadingRow;
        _grid.SelectionChanged += OnGridSelectionChanged;
        _grid.DoubleTapped += OnGridDoubleTapped;
        _grid.AddHandler(PointerPressedEvent, OnGridPointerPressed, RoutingStrategies.Tunnel);
        _grid.AddHandler(PointerMovedEvent, OnGridPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        _grid.AddHandler(PointerReleasedEvent, OnGridPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);

        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.SelectionRestored -= OnSelectionRestored;
        }

        _viewModel = DataContext as RecentFilesViewModel;
        if (_viewModel is not null)
        {
            _viewModel.SelectionRestored += OnSelectionRestored;
        }
    }

    private void OnLoadingRow(object? sender, DataGridRowEventArgs e)
    {
        if (e.Row.DataContext is not RecentFileItemViewModel item)
        {
            return;
        }

        e.Row.Classes.Set("missing", !item.Exists);
        e.Row.Foreground = item.Exists ? FileTypeBrushConverter.ToBrush(item.DisplayType) : Brushes.Gray;
    }

    private void OnGridSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_restoringSelection || _viewModel is null)
        {
            return;
        }

        _viewModel.SelectedRows = _grid.SelectedItems.OfType<RecentFileItemViewModel>().ToList();
        _ = ResolveDragFilesAsync();
    }

    private void OnSelectionRestored(object? sender, EventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        _restoringSelection = true;
        try
        {
            _grid.SelectedItems.Clear();
            foreach (var row in _viewModel.SelectedRows)
            {
                _grid.SelectedItems.Add(row);
            }

            if (_viewModel.SelectedItem is not null)
            {
                _grid.SelectedItem = _viewModel.SelectedItem;
                if (!_grid.SelectedItems.Contains(_viewModel.SelectedItem))
                {
                    _grid.SelectedItems.Add(_viewModel.SelectedItem);
                }
            }
        }
        finally
        {
            _restoringSelection = false;
        }

        _viewModel.SelectedRows = _grid.SelectedItems.OfType<RecentFileItemViewModel>().ToList();
        _ = ResolveDragFilesAsync();
    }

    private async Task ResolveDragFilesAsync()
    {
        var version = ++_dragFilesVersion;
        _dragFiles = Array.Empty<IStorageFile>();

        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null || _viewModel is null)
        {
            return;
        }

        var files = new List<IStorageFile>();
        foreach (var path in _viewModel.GetDragPaths(_viewModel.SelectedRows))
        {
            if (await storage.TryGetFileFromPathAsync(path) is { } file)
            {
                files.Add(file);
            }
        }

        if (version == _dragFilesVersion)
        {
            _dragFiles = files;
        }
    }

    private void OnGridPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        _pressPoint = null;
        _pressRow = null;
        _collapseOnRelease = false;

        var row = FindRow(e.Source);
        if (row?.DataContext is not RecentFileItemViewModel item)
        {
            return;
        }

        var point = e.GetCurrentPoint(_grid);
        var isSelected = _grid.SelectedItems.Contains(item);

        if (point.Properties.IsRightButtonPressed)
        {
            // As the WinForms ListView: right-click on an unselected row selects only that row.
            if (!isSelected)
            {
                _grid.SelectedItems.Clear();
                _grid.SelectedItem = item;
            }

            return;
        }

        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        _pressPoint = point.Position;
        _pressRow = row;

        // Keep a multi-selection for dragging; it collapses to this row on release when no drag started.
        if (isSelected && _grid.SelectedItems.Count > 1 && e.KeyModifiers == KeyModifiers.None)
        {
            _collapseOnRelease = true;
            e.Handled = true;
        }
    }

    private async void OnGridPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pressPoint is null || _viewModel is null || !e.GetCurrentPoint(_grid).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var delta = e.GetPosition(_grid) - _pressPoint.Value;
        if (Math.Abs(delta.X) < DragThreshold && Math.Abs(delta.Y) < DragThreshold)
        {
            return;
        }

        var pressedItem = _pressRow?.DataContext as RecentFileItemViewModel;
        _pressPoint = null;
        _pressRow = null;
        _collapseOnRelease = false;

        var files = _dragFiles;
        if (pressedItem is null || !_grid.SelectedItems.Contains(pressedItem) || files.Count == 0)
        {
            return;
        }

        var transfer = new DataTransfer();
        foreach (var file in files)
        {
            transfer.Add(DataTransferItem.CreateFile(file));
        }

        _viewModel.IsDragging = true;
        try
        {
            await DragDrop.DoDragDropAsync(e, transfer, DragDropEffects.Copy);
        }
        catch (Exception ex)
        {
            // async void: an escaping exception would end the app.
            (Application.Current as App)?.ServiceProvider.GetService<ILogger<RecentFilesView>>()
                ?.LogError(ex, "Dragging {Count} files out failed", files.Count);
        }
        finally
        {
            _viewModel.IsDragging = false;
        }
    }

    private void OnGridPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_collapseOnRelease && _pressRow?.DataContext is RecentFileItemViewModel item)
        {
            _grid.SelectedItems.Clear();
            _grid.SelectedItem = item;
        }

        _pressPoint = null;
        _pressRow = null;
        _collapseOnRelease = false;
    }

    private void OnGridDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (FindRow(e.Source) is null || _viewModel is null)
        {
            return;
        }

        if (_viewModel.OpenFileCommand.CanExecute(null))
        {
            _viewModel.OpenFileCommand.Execute(null);
        }
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        var accept = _viewModel is { IsDragging: false } && e.DataTransfer.TryGetFiles() is { Length: > 0 };
        e.DragEffects = accept ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        if (_viewModel is not { IsDragging: false } || e.DataTransfer.TryGetFiles() is not { Length: > 0 } items)
        {
            return;
        }

        var paths = items
            .Select(item => item.TryGetLocalPath())
            .OfType<string>()
            .ToList();
        _viewModel.AddDroppedFiles(paths);
    }

    private static DataGridRow? FindRow(object? source) =>
        (source as Visual)?.FindAncestorOfType<DataGridRow>(includeSelf: true);
}
