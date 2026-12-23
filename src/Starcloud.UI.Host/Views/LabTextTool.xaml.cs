using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 彩色文字生成器尚未接入后端；当前保留输入与预览的最小假实现。
public partial class LabTextTool : UserControl
{
    private readonly ComboBox _precisionCombo;
    private readonly TextBox _fromColorBox;
    private readonly TextBox _toColorBox;
    private readonly TextBox _textEditor;
    private readonly SelectableTextBlock _textPreview;
    private readonly TextBox _textOutput;
    private readonly TextBlock _textHint;

    public LabTextTool()
    {
        AvaloniaXamlLoader.Load(this);
        _precisionCombo = this.FindControl<ComboBox>("PrecisionCombo")!;
        _fromColorBox = this.FindControl<TextBox>("FromColorBox")!;
        _toColorBox = this.FindControl<TextBox>("ToColorBox")!;
        _textEditor = this.FindControl<TextBox>("TextEditor")!;
        _textPreview = this.FindControl<SelectableTextBlock>("TextPreview")!;
        _textOutput = this.FindControl<TextBox>("TextOutput")!;
        _textHint = this.FindControl<TextBlock>("TextHint")!;
        _textHint.Text = "TODO：彩色文字生成尚未接入后端（假数据：输出原文）。";
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        var text = _textEditor.Text ?? "";
        _textPreview.Text = text;
        _textOutput.Text = text;
    }

    private void Format_Click(object? sender, RoutedEventArgs e) =>
        _textHint.Text = $"TODO：格式“{(sender as Button)?.Tag}”尚未接入后端（假数据）。";

    private void Precision_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (_textHint is null) return;
        _textHint.Text = $"TODO：精度模式 {_precisionCombo.SelectedIndex} 尚未接入后端（假数据）。";
    }

    private void Gradient_Click(object? sender, RoutedEventArgs e) =>
        _textHint.Text = $"TODO：渐变 {_fromColorBox.Text} → {_toColorBox.Text} 尚未接入后端（假数据）。";

    private void Rainbow_Click(object? sender, RoutedEventArgs e) =>
        _textHint.Text = "TODO：彩虹文字尚未接入后端（假数据）。";

    private void TextEditor_Changed(object? sender, TextChangedEventArgs e) => UpdatePreview();

    private void CopyText_Click(object? sender, RoutedEventArgs e) =>
        _ = ShellHelper.CopyTextAsync(this, _textOutput.Text ?? "");
}
