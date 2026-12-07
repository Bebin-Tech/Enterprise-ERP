using System.Xml.Linq;

namespace BebinEnterprise.ArchitectureTests;

public sealed class DependencyBoundaryTests
{
    [Fact]
    public void ProjectReferencesRespectCleanArchitecture()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "BebinEnterprise.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        var allowed = new Dictionary<string, string[]>
        {
            ["Shared"] = [], ["Domain"] = ["Shared"],
            ["Application"] = ["Domain", "Shared"],
            ["Infrastructure"] = ["Application", "Domain", "Shared"],
            ["API"] = ["Application", "Infrastructure"], ["Worker"] = ["Application", "Infrastructure"]
        };
        foreach (var (project, dependencies) in allowed)
        {
            var name = $"BebinEnterprise.{project}";
            var file = Path.Combine(root.FullName, "src", "backend", name, $"{name}.csproj");
            var document = XDocument.Load(file);
            foreach (var reference in document.Descendants("ProjectReference"))
            {
                var target = Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value).Replace("BebinEnterprise.", "");
                Assert.Contains(target, dependencies);
            }
            if (project is "Domain" or "Shared")
                Assert.Empty(document.Descendants("PackageReference"));
        }
    }
}
