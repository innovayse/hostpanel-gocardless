using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

/// <summary>
/// The files of the repository the tests read: where it is, its manifest and the images of its listing.
/// </summary>
internal static class RepositoryFiles
{
    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    /// <exception cref="InvalidOperationException">No solution file was found above the test output.</exception>
    public static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>Reads the manifest as written in the repository.</summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ReadManifest()
    {
        var path = Path.Combine(Root(), "src", "Innovayse.Hostpanel.Plugins.GoCardless", "plugin.json");
        return JsonDocument.Parse(File.ReadAllText(path));
    }

    /// <summary>Reads the pixel size of a WebP image from its header.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy, lossless or extended WebP
    /// image, so no size can be read.
    /// </returns>
    public static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < 30 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        var chunk = Encoding.ASCII.GetString(bytes, 12, 4);
        switch (chunk)
        {
            case "VP8 ":
                return (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF);
            case "VP8L":
                var bits = BitConverter.ToUInt32(bytes, 21);
                return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
            case "VP8X":
                var width = (bytes[24] | (bytes[25] << 8) | (bytes[26] << 16)) + 1;
                var height = (bytes[27] | (bytes[28] << 8) | (bytes[29] << 16)) + 1;
                return (width, height);
            default:
                return null;
        }
    }
}
