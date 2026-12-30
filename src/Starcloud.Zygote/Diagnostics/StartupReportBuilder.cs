using System.Text;
using Starcloud.Zygote.dto;

namespace Starcloud.Zygote.Diagnostics;

public static class StartupReportBuilder
{
    public static string Build(DependencyPlan plan, IReadOnlyList<PluginStatus> invalidPlugins)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(invalidPlugins);

        var builder = new StringBuilder();
        builder.AppendLine($"激活顺序（{plan.Order.Count}）：");
        if (plan.Order.Count == 0)
        {
            builder.AppendLine("  无");
        }
        else
        {
            for (var i = 0; i < plan.Order.Count; i++)
            {
                var descriptor = plan.Order[i];
                builder.AppendLine(
                    $"  {i + 1}. {descriptor.Id} {descriptor.Manifest.Version} [{descriptor.Manifest.RuntimeType}]");
            }
        }

        builder.AppendLine("阻断：");
        AppendIssues(builder, plan.Blocked.Select(issue => $"{issue.PluginId}: {issue.Reason}"));
        if (invalidPlugins.Count > 0)
        {
            builder.AppendLine("无效插件：");
            foreach (var invalid in invalidPlugins)
            {
                builder.AppendLine($"  - {invalid.PluginId}: {invalid.Error ?? invalid.State.ToString()}");
            }
        }

        builder.AppendLine("提示：");
        AppendIssues(builder, plan.Warnings.Select(issue => $"{issue.PluginId}: {issue.Reason}"));
        return builder.ToString();
    }

    private static void AppendIssues(StringBuilder builder, IEnumerable<string> lines)
    {
        var any = false;
        foreach (var line in lines)
        {
            builder.AppendLine($"  - {line}");
            any = true;
        }

        if (!any)
        {
            builder.AppendLine("  无");
        }
    }
}
