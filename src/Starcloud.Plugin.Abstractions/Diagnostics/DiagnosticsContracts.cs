using Starcloud.Plugin.Abstractions.Resolution;

namespace Starcloud.Plugin.Abstractions.Diagnostics;

public interface IStartupReportBuilder
{
    string Build(DependencyPlan plan);
}
