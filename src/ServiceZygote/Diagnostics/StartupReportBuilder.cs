using System.Text;
using Starcloud.Plugin.Abstractions.Diagnostics;
using Starcloud.Plugin.Abstractions.Resolution;

namespace ServiceZygote.Diagnostics;

public sealed class StartupReportBuilder : IStartupReportBuilder
{
    public string Build(DependencyPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var builder = new StringBuilder();
        builder.AppendLine($"激活顺序（{plan.Order.Count}）：");
        for (var i = 0; i < plan.Order.Count; i++)
        {
            var descriptor = plan.Order[i].Manifest;
            builder.AppendLine($"  {i + 1}. {descriptor.Id} {descriptor.Version} [{descriptor.RuntimeType}]");
        }

        builder.AppendLine("阻断：");
        if (plan.Blocked.Count == 0)
        {
            builder.AppendLine("  无");
        }
        else
        {
            foreach (var issue in plan.Blocked)
            {
                builder.AppendLine($"  - {issue.PluginId}: {issue.Reason}");
            }
        }

        builder.AppendLine("提示：");
        if (plan.Warnings.Count == 0)
        {
            builder.AppendLine("  无");
        }
        else
        {
            foreach (var warning in plan.Warnings)
            {
                builder.AppendLine($"  - {warning.PluginId}: {warning.Reason}");
            }
        }

        return builder.ToString();
    }
}
