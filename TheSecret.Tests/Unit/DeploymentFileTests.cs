using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace TheSecret.Tests;

public sealed class DeploymentFileTests
{
    private static XDocument Profile() => XDocument.Load(Path.Combine(TestPaths.ApiRoot, "Properties", "PublishProfiles", "dilshandunith1g-002-site1 - Web Deploy1.pubxml"));

    [Fact]
    public void WebDeployPreservesHostConfigurationPrivateFilesAndPublicUploads()
    {
        var profile = Profile();
        Assert.Equal("dilshandunith1g-002-site1", profile.Descendants("DeployIisAppPath").Single().Value);
        Assert.Equal("true", profile.Descendants("SkipExtraFilesOnServer").Single().Value);
        Assert.Equal("true", profile.Descendants("ExcludeApp_Data").Single().Value);
        Assert.Equal("false", profile.Descendants("_SavePWD").Single().Value);
        Assert.DoesNotContain(profile.Descendants(), e => e.Name.LocalName.Contains("Database", StringComparison.OrdinalIgnoreCase)
            || e.Name.LocalName.Contains("Migration", StringComparison.OrdinalIgnoreCase));
        var rules = profile.Descendants("MsDeploySkipRules").ToArray();
        bool Skipped(string kind, string path) => rules.Any(r => r.Element("ObjectName")?.Value == kind
            && Regex.IsMatch(path, r.Element("AbsolutePath")!.Value));
        foreach (var path in new[] { @"C:\site1\web.config", @"C:\site1\App_Data\keys\key.xml", @"C:\site1\App_Data\uploads\images\image.jpg",
            @"C:\site1\wwwroot\uploads\requests\image.jpg", @"C:\site1\wwwroot\uploads\variants\image.jpg", @"C:\site1\wwwroot\uploads\product-videos\video.mp4",
            "/site1/web.config", "/site1/App_Data/keys/key.xml", "/site1/wwwroot/uploads/requests/image.jpg" })
            Assert.True(Skipped("filePath", path), $"Host file is not protected: {path}");
        foreach (var path in new[] { @"C:\site1\App_Data", @"C:\site1\App_Data\keys", @"C:\site1\wwwroot\uploads", @"C:\site1\wwwroot\uploads\variants" })
            Assert.True(Skipped("dirPath", path), $"Host directory is not protected: {path}");
        Assert.False(Skipped("filePath", @"C:\site1\TheSecret.API.dll"));
    }

    [Fact]
    public void ProductionTemplateContainsOnlyPlaceholderEnvironmentValues()
    {
        var template = XDocument.Load(Path.Combine(TestPaths.Root, "deployment", "web.config.template"));
        var variables = template.Descendants("environmentVariable").ToArray();
        Assert.Equal(5, variables.Length);
        foreach (var variable in variables) Assert.StartsWith("REPLACE_WITH_", variable.Attribute("value")!.Value);
        Assert.Equal(".\\TheSecret.API.dll", template.Descendants("aspNetCore").Single().Attribute("arguments")!.Value);
        var project = XDocument.Load(Path.Combine(TestPaths.ApiRoot, "TheSecret.API.csproj"));
        var exclusions = string.Join(";", project.Descendants("Content").Select(c => c.Attribute("Remove")?.Value));
        foreach (var pattern in new[] { @"App_Data\uploads\**", @"App_Data\keys\**", @"wwwroot\uploads\**", "appsettings.Production.json" }) Assert.Contains(pattern, exclusions);
    }
}
