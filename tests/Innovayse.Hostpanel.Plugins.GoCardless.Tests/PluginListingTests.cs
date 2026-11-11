using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the images in the
/// <c>screenshots</c> folder that ships in the package. The marketplace refuses a package whose tags or images break
/// its rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>The most tags a manifest may list.</summary>
    private const int MaxTags = 10;

    /// <summary>The most screenshots the folder may hold, the cover included.</summary>
    private const int MaxScreenshots = 10;

    /// <summary>The largest screenshot the marketplace accepts, in bytes (2 MiB).</summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>The width every listing image has, in pixels.</summary>
    private const int ListingWidth = 1600;

    /// <summary>The height every listing image has, in pixels.</summary>
    private const int ListingHeight = 1000;

    /// <summary>The cover file name.</summary>
    private const string CoverFile = "gocardless-cover.webp";

    /// <summary>A tag: 2 to 30 lowercase letters, digits or hyphens.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    /// <summary>The manifest lists one to ten tags, each well formed, none twice.</summary>
    [Fact]
    public void Manifest_Tags_AreWellFormed()
    {
        using var manifest = RepositoryFiles.ReadManifest();
        var tags = manifest.RootElement.GetProperty("tags").EnumerateArray()
            .Select(tag => tag.GetString() ?? string.Empty)
            .ToList();

        Assert.NotEmpty(tags);
        Assert.True(tags.Count <= MaxTags, "A manifest lists at most 10 tags.");
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(tags, tag => Assert.Matches(TagPattern(), tag));
    }

    /// <summary>
    /// The screenshots folder holds the cover and at most ten images in all, each a real 1600 by 1000 WebP inside the
    /// marketplace size limit, and each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_AllImages_AreWebpOf1600By1000WithSources()
    {
        var files = Directory.GetFiles(Path.Combine(RepositoryFiles.Root(), "screenshots"), "*.webp");

        Assert.Contains(CoverFile, files.Select(Path.GetFileName));
        Assert.InRange(files.Length, 2, MaxScreenshots);
        foreach (var file in files)
        {
            var bytes = File.ReadAllBytes(file);
            var source = Path.Combine(
                RepositoryFiles.Root(), "design", Path.GetFileNameWithoutExtension(file) + ".svg");

            Assert.InRange(bytes.Length, 1, MaxImageBytes);
            Assert.Equal((ListingWidth, ListingHeight), RepositoryFiles.ReadWebpSize(bytes));
            Assert.Contains("<svg", File.ReadAllText(source), StringComparison.Ordinal);
        }
    }
}
