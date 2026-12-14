using System.Xml.Linq;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// Dependencies point one way: each production project references only what its row of
/// "Projects and dependencies" (Docs/architecture.md) allows.
/// </summary>
/// <remarks>
/// These tests read the <c>.csproj</c> files, not the compiled assemblies: the compiler keeps in an
/// assembly only the references its code uses, so a forbidden reference in a project with no code
/// yet would leave no trace there.
/// </remarks>
public sealed class ProjectDependencyTests
{
    private static readonly Dictionary<string, string[]> AllowedProjectReferences = new()
    {
        ["RetroComputer.Modding"] = [],
        ["RetroComputer.Modding.Testing"] = ["RetroComputer.Modding"],
        ["RetroComputer.Simulation"] = ["RetroComputer.Modding"],
        ["RetroComputer.Game"] = ["RetroComputer.Simulation", "RetroComputer.Modding"],
        ["RetroComputer.Mods.Core"] = ["RetroComputer.Modding"],
        ["RetroComputer.Presentation"] = ["RetroComputer.Game", "RetroComputer.Modding"],
        ["RetroComputer.View"] = ["RetroComputer.Presentation"],
    };

    private static readonly string[] ProductionFolders = ["modding", "src", "mods"];

    private const string ViewProject = "RetroComputer.View";

    public static TheoryData<string> ProductionProjects => new(AllowedProjectReferences.Keys);

    public static TheoryData<string> ProjectsOtherThanTheView =>
        new(AllowedProjectReferences.Keys.Where(project => project != ViewProject));

    [Fact]
    public void Every_production_project_has_a_row()
    {
        var found = FindProductionProjects().Keys.Order(StringComparer.Ordinal);

        Assert.Equal(AllowedProjectReferences.Keys.Order(StringComparer.Ordinal), found);
    }

    [Theory]
    [MemberData(nameof(ProductionProjects))]
    public void A_production_project_references_only_the_projects_its_row_allows(string project)
    {
        var referenced = ProjectReferences(project);

        Assert.Empty(referenced.Except(AllowedProjectReferences[project]));
    }

    [Theory]
    [InlineData("RetroComputer.Modding")]
    [InlineData("RetroComputer.Mods.Core")]
    public void The_contract_and_the_core_mod_reference_no_package(string project)
    {
        Assert.Empty(PackageReferences(project));
    }

    [Fact]
    public void The_view_references_Avalonia()
    {
        Assert.NotEmpty(AvaloniaPackages(ViewProject));
    }

    [Theory]
    [MemberData(nameof(ProjectsOtherThanTheView))]
    public void A_project_other_than_the_view_references_no_Avalonia_package(string project)
    {
        Assert.Empty(AvaloniaPackages(project));
    }

    private static IEnumerable<string> AvaloniaPackages(string project) =>
        PackageReferences(project)
            .Where(package => package.StartsWith("Avalonia", StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> ProjectReferences(string project) =>
        Items(project, "ProjectReference")
            .Select(path => Path.GetFileNameWithoutExtension(path.Replace('\\', '/')));

    private static IEnumerable<string> PackageReferences(string project) =>
        Items(project, "PackageReference");

    private static IEnumerable<string> Items(string project, string itemType)
    {
        var path = FindProductionProjects().GetValueOrDefault(project)
            ?? throw new FileNotFoundException($"No project file for {project} under {string.Join(", ", ProductionFolders)}.");

        return XDocument.Load(path)
            .Descendants(itemType)
            .Select(item => (string?)item.Attribute("Include"))
            .OfType<string>()
            .ToList();
    }

    private static Dictionary<string, string> FindProductionProjects()
    {
        var root = RepositoryRoot();

        return ProductionFolders
            .Select(folder => Path.Combine(root, folder))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.csproj", SearchOption.AllDirectories))
            .ToDictionary(path => Path.GetFileNameWithoutExtension(path), path => path, StringComparer.Ordinal);
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "RetroComputer.slnx")))
                return folder.FullName;
        }

        throw new DirectoryNotFoundException($"RetroComputer.slnx not found above {AppContext.BaseDirectory}.");
    }
}
