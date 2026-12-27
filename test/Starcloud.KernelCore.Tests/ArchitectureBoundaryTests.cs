using System.Xml.Linq;
using Xunit;

namespace Starcloud.KernelCore.Tests;

public sealed class ArchitectureBoundaryTests
{
    [Fact]
    public void KernelCore_DoesNotReference_ZygoteImplementationProject()
    {
        var repositoryRoot = FindRepositoryRoot();
        var kernelCoreProject = Path.Combine(
            repositoryRoot,
            "src",
            "Starcloud.KernelCore",
            "Starcloud.KernelCore.csproj");
        var references = ReadProjectReferences(kernelCoreProject);

        Assert.DoesNotContain(references, reference =>
            Path.GetFileNameWithoutExtension(reference) == "Starcloud.Zygote");
        Assert.DoesNotContain(references, reference =>
            string.Equals(reference, "../Starcloud.Zygote/Starcloud.Zygote.csproj", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void KernelCore_DoesNotCompileAgainst_ZygoteNamespace()
    {
        var repositoryRoot = FindRepositoryRoot();
        var sourceDirectory = Path.Combine(repositoryRoot, "src", "Starcloud.KernelCore");
        foreach (var file in Directory.EnumerateFiles(sourceDirectory, "*.cs", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("using Starcloud.Zygote;", text, StringComparison.Ordinal);

            foreach (var line in text.Split('\n'))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("using Starcloud.Zygote.", StringComparison.Ordinal)
                    && !trimmed.StartsWith("using Starcloud.Zygote.Contracts", StringComparison.Ordinal))
                {
                    Assert.Fail($"{file} imports Zygote implementation namespace: {trimmed}");
                }
            }
        }
    }

    [Fact]
    public void Updater_DoesNotReference_KernelOrZygoteImplementation()
    {
        var repositoryRoot = FindRepositoryRoot();
        foreach (var projectName in new[] { "Starcloud.Updater", "Starcloud.Updater.Contracts", "Starcloud.Zygote.Contracts" })
        {
            var project = Path.Combine(repositoryRoot, "src", projectName, projectName + ".csproj");
            var references = ReadProjectReferences(project);
            Assert.DoesNotContain(references, reference =>
                Path.GetFileNameWithoutExtension(reference) is "Starcloud.KernelCore"
                    or "Starcloud.KernelEntry"
                    or "Starcloud.Zygote");
        }
    }

    private static IReadOnlyList<string> ReadProjectReferences(string projectPath)
    {
        var document = XDocument.Load(projectPath);
        return document
            .Descendants("ProjectReference")
            .Select(element => element.Attribute("Include")?.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!.Replace('\\', '/'))
            .ToList();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Starcloud-Minecraft-Launcher.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
