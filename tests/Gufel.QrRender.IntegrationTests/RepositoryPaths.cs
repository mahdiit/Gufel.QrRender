namespace Gufel.QrRender.IntegrationTests;

internal static class RepositoryPaths
{
    public static string Root { get; } = FindRoot();

    public static string Configuration { get; } = new DirectoryInfo(
        AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)).Parent!.Name;

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Gufel.QrRender.slnx")))
                return directory.FullName;
        }

        throw new InvalidOperationException("Could not locate the repository root from the test output directory.");
    }
}
