using System.Diagnostics;

namespace TheSecret.Tests;

internal static class TestPaths
{
    public static string Root
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "TheSecret.API.sln"))) return directory.FullName;
                directory = directory.Parent;
            }
            throw new DirectoryNotFoundException("TheSecret.API.sln was not found.");
        }
    }

    public static string Configuration => new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
    public static string ApiRoot => Path.Combine(Root, "TheSecret.API");
    public static string ApiAssembly => Path.Combine(ApiRoot, "bin", Configuration, "net8.0", "TheSecret.API.dll");

    public static ProcessStartInfo StartDotnet(string assembly)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(assembly);
        return start;
    }
}
