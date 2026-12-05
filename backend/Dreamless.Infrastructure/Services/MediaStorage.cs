using Microsoft.Extensions.Hosting;

namespace Dreamless.Infrastructure.Services;

internal static class MediaStorage
{
    private static readonly HashSet<string> DefaultImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".gif", ".svg"
    };

    public static async Task<string> SaveImageAsync(
        IHostEnvironment environment,
        ILocalizationService l10n,
        string folder,
        Stream stream,
        string fileName,
        string? contentType,
        bool allowIco = false,
        string sizeErrorKey = "error.avatar.size",
        string sizeErrorFallback = "图片不能超过 2MB")
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var allowed = allowIco
            ? new HashSet<string>(DefaultImageExtensions, StringComparer.OrdinalIgnoreCase) { ".ico" }
            : DefaultImageExtensions;
        if (!allowed.Contains(extension)
            || (contentType is not null
                && !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                && contentType != "application/octet-stream"))
        {
            throw new BusinessException(await l10n.T("error.avatar.type", "请上传图片文件"));
        }

        var directory = Path.Combine(environment.ContentRootPath, "App_Data", folder);
        Directory.CreateDirectory(directory);
        var stored = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(directory, stored);
        await using var output = File.Create(path);
        await stream.CopyToAsync(output);
        if (output.Length > 2 * 1024 * 1024)
        {
            output.Close();
            File.Delete(path);
            throw new BusinessException(await l10n.T(sizeErrorKey, sizeErrorFallback));
        }

        return $"/api/files/{folder}/{stored}";
    }
}
