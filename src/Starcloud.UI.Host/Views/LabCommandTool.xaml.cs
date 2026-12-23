using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 指令模板库与参数生成由 Zygote 实验服务提供，当前为假数据。
public partial class LabCommandTool : UserControl
{
    private sealed record TemplateCategory(string Name, IReadOnlyList<CommandTemplate> Templates);
    private sealed record CommandTemplate(string Title, string Command, string Note)
    {
        public override string ToString() => Title;
    }

    private readonly ListBox _templateList;
    private readonly TextBlock _templateTitle;
    private readonly TextBlock _templateNote;
    private readonly StackPanel _paramHost;
    private readonly TextBox _commandBox;
    private readonly TextBlock _commandStatus;
    private readonly ComboBox _categoryBox;
    private readonly ObservableCollection<CommandTemplate> _templates = [];
    private readonly IReadOnlyList<TemplateCategory> _categories =
    [
        new("传送", [new("传送到坐标", "/tp @s ~ ~ ~", "相对坐标，参数为假数据"), new("传送到玩家", "/tp @s <玩家名>", "TODO：玩家参数")]),
        new("天气", [new("晴天", "/weather clear", ""), new("雷雨", "/weather thunder 600", "")]),
    ];

    public LabCommandTool()
    {
        AvaloniaXamlLoader.Load(this);
        _categoryBox = this.FindControl<ComboBox>("CategoryBox")!;
        _templateList = this.FindControl<ListBox>("TemplateList")!;
        _templateTitle = this.FindControl<TextBlock>("TemplateTitle")!;
        _templateNote = this.FindControl<TextBlock>("TemplateNote")!;
        _paramHost = this.FindControl<StackPanel>("ParamHost")!;
        _commandBox = this.FindControl<TextBox>("CommandBox")!;
        _commandStatus = this.FindControl<TextBlock>("CommandStatus")!;
        _categoryBox.ItemsSource = _categories.Select(c => c.Name).ToList();
        _templateList.ItemsSource = _templates;
        _categoryBox.SelectedIndex = 0;
    }

    private void Category_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_categoryBox.SelectedIndex < 0 || _categoryBox.SelectedIndex >= _categories.Count) return;
        _templates.Clear();
        foreach (var template in _categories[_categoryBox.SelectedIndex].Templates) _templates.Add(template);
        _templateList.SelectedIndex = 0;
    }

    private void Template_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_templateList.SelectedItem is not CommandTemplate template) return;
        _templateTitle.Text = template.Title;
        _templateNote.Text = "TODO：指令模板由后端提供（假数据）。";
        _templateNote.IsVisible = true;
        _commandBox.Text = template.Command;
        _commandStatus.Text = "";
        // TODO(frontend): 参数表单由模板元数据生成。
        _paramHost.Children.Clear();
        _paramHost.Children.Add(new TextBlock { Text = "TODO：参数表单尚未接入后端（假数据）。" });
    }

    private void Command_TextChanged(object? sender, TextChangedEventArgs e) => _commandStatus.Text = "";

    private void Copy_Click(object? sender, RoutedEventArgs e) =>
        _ = ShellHelper.CopyTextAsync(this, _commandBox.Text ?? "");

    private void Reset_Click(object? sender, RoutedEventArgs e)
    {
        if (_templateList.SelectedItem is not CommandTemplate template) return;
        _commandBox.Text = template.Command;
        _commandStatus.Text = "已恢复默认参数（假数据）。";
    }
}
