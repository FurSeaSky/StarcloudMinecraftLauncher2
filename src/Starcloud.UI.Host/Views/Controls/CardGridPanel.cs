using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Starcloud.UI.Host.Views.Controls;

public sealed class CardGridPanel : Panel
{
    public static readonly StyledProperty<int> ColumnsProperty =
        AvaloniaProperty.Register<CardGridPanel, int>(nameof(Columns), 12);
    public static readonly StyledProperty<int> RowsProperty =
        AvaloniaProperty.Register<CardGridPanel, int>(nameof(Rows), 6);
    public static readonly StyledProperty<double> ColumnGapProperty =
        AvaloniaProperty.Register<CardGridPanel, double>(nameof(ColumnGap), 24);
    public static readonly StyledProperty<double> RowGapProperty =
        AvaloniaProperty.Register<CardGridPanel, double>(nameof(RowGap), 16);
    public static readonly StyledProperty<bool> IsEditingProperty =
        AvaloniaProperty.Register<CardGridPanel, bool>(nameof(IsEditing));

    public static readonly AttachedProperty<string?> CardIdProperty =
        AvaloniaProperty.RegisterAttached<CardGridPanel, Control, string?>("CardId");
    public static readonly AttachedProperty<string?> CardTypeProperty =
        AvaloniaProperty.RegisterAttached<CardGridPanel, Control, string?>("CardType");
    public static readonly AttachedProperty<int> ColumnProperty =
        AvaloniaProperty.RegisterAttached<CardGridPanel, Control, int>("Column");
    public static readonly AttachedProperty<int> RowProperty =
        AvaloniaProperty.RegisterAttached<CardGridPanel, Control, int>("Row");
    public static readonly AttachedProperty<int> ColumnSpanProperty =
        AvaloniaProperty.RegisterAttached<CardGridPanel, Control, int>("ColumnSpan", 1);
    public static readonly AttachedProperty<int> RowSpanProperty =
        AvaloniaProperty.RegisterAttached<CardGridPanel, Control, int>("RowSpan", 1);

    private readonly Border _dropPreview = new()
    {
        ZIndex = 1000,
        IsVisible = false,
        IsHitTestVisible = false,
        Background = new SolidColorBrush(Color.Parse("#22FFD322")),
        BorderBrush = new SolidColorBrush(Color.Parse("#CCFFD322")),
        BorderThickness = new Thickness(2),
        CornerRadius = new CornerRadius(14),
    };
    private string? _selectedCardId;

    public CardGridPanel()
    {
        Children.Add(_dropPreview);
    }

    public int Columns { get => GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }
    public int Rows { get => GetValue(RowsProperty); set => SetValue(RowsProperty, value); }
    public double ColumnGap { get => GetValue(ColumnGapProperty); set => SetValue(ColumnGapProperty, value); }
    public double RowGap { get => GetValue(RowGapProperty); set => SetValue(RowGapProperty, value); }
    public bool IsEditing { get => GetValue(IsEditingProperty); set => SetValue(IsEditingProperty, value); }

    public static string? GetCardId(Control control) => control.GetValue(CardIdProperty);
    public static void SetCardId(Control control, string? value) => control.SetValue(CardIdProperty, value);
    public static string? GetCardType(Control control) => control.GetValue(CardTypeProperty);
    public static void SetCardType(Control control, string? value) => control.SetValue(CardTypeProperty, value);
    public static int GetColumn(Control control) => control.GetValue(ColumnProperty);
    public static void SetColumn(Control control, int value) => control.SetValue(ColumnProperty, value);
    public static int GetRow(Control control) => control.GetValue(RowProperty);
    public static void SetRow(Control control, int value) => control.SetValue(RowProperty, value);
    public static int GetColumnSpan(Control control) => control.GetValue(ColumnSpanProperty);
    public static void SetColumnSpan(Control control, int value) => control.SetValue(ColumnSpanProperty, value);
    public static int GetRowSpan(Control control) => control.GetValue(RowSpanProperty);
    public static void SetRowSpan(Control control, int value) => control.SetValue(RowSpanProperty, value);

    // TODO(frontend): 拖拽/编辑布局与持久化由 Zygote 首页布局服务提供，当前仅做网格布局。
    public event Action<string?>? SelectionChanged;
    public event Action? RemoveCardRequested;

    public string? SelectedCardId
    {
        get => _selectedCardId;
        set
        {
            if (string.Equals(_selectedCardId, value, StringComparison.Ordinal)) return;
            _selectedCardId = value;
            SelectionChanged?.Invoke(value);
        }
    }

    public void RemoveCard(Control card)
    {
        if (!Children.Contains(card)) return;
        Children.Remove(card);
        if (SelectedCardId == GetCardId(card)) SelectedCardId = null;
        RemoveCardRequested?.Invoke();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        var height = double.IsInfinity(availableSize.Height) ? 0 : availableSize.Height;
        var cellSize = CellSize(width, height, out _);
        foreach (var child in Children)
        {
            if (ReferenceEquals(child, _dropPreview)) { child.Measure(cellSize); continue; }
            child.Measure(SizeFor(child, cellSize));
        }
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var cellSize = CellSize(finalSize.Width, finalSize.Height, out var cell);
        foreach (var child in Children)
        {
            if (ReferenceEquals(child, _dropPreview)) { child.Arrange(new Rect(0, 0, 0, 0)); continue; }
            var column = Math.Clamp(GetColumn(child), 0, Math.Max(0, Columns - 1));
            var row = Math.Clamp(GetRow(child), 0, Math.Max(0, Rows - 1));
            var width = Widen(GetColumnSpan(child), cell.Width, ColumnGap);
            var height = Widen(GetRowSpan(child), cell.Height, RowGap);
            child.Arrange(new Rect(column * (cell.Width + ColumnGap), row * (cell.Height + RowGap), width, height));
        }
        return finalSize;
    }

    private Size CellSize(double width, double height, out Size cell)
    {
        var columns = Math.Max(1, Columns);
        var rows = Math.Max(1, Rows);
        var cellWidth = Math.Max(0, (width - ColumnGap * (columns - 1)) / columns);
        var cellHeight = Math.Max(0, (height - RowGap * (rows - 1)) / rows);
        cell = new Size(cellWidth, cellHeight);
        return new Size(width, height);
    }

    private static Size SizeFor(Control child, Size cell)
    {
        var width = Widen(GetColumnSpan(child), cell.Width, 0);
        var height = Widen(GetRowSpan(child), cell.Height, 0);
        return new Size(width, height);
    }

    private static double Widen(int span, double cell, double gap) =>
        Math.Max(1, span) * cell + Math.Max(0, Math.Max(1, span) - 1) * gap;
}
