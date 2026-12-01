global using TheSecret.Utility.Responses;

internal static class TestPaths
{
    public static string RepositoryRoot
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "TheSecret.API.sln")))
                    return directory.FullName;
                directory = directory.Parent;
            }
            throw new DirectoryNotFoundException("TheSecret.API.sln was not found.");
        }
    }

    public static string ApiRoot => Path.Combine(RepositoryRoot, "TheSecret.API");
    public static string IntegrationRoot => Path.Combine(RepositoryRoot, "TheSecret.Tests", "Integration");
    public static string Configuration => new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
    public static string ApiAssembly => Path.Combine(ApiRoot, "bin", Configuration, "net8.0", "TheSecret.API.dll");
}
