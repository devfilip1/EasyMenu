using EasyMenu.Application.Abstractions;
using EasyMenu.Application.Menu;
using EasyMenu.Domain.Common;

namespace EasyMenu.Application.Common;

/// <summary>Photo upload rules shared by menu items and spaces (research R4, 002 R6).</summary>
public static class PhotoUploads
{
    public const string ImageTooLarge = "image_too_large";
    public const string InvalidImageType = "invalid_image_type";

    /// <summary>
    /// Rejects files above the size limit (<c>image_too_large</c>) or whose magic bytes are not JPEG/PNG/WebP
    /// (<c>invalid_image_type</c>), then stores the file. The type comes from the content, never from the file
    /// name or Content-Type. Returns the stored path.
    /// </summary>
    public static async Task<string> SaveValidatedAsync(
        this IImageStorage storage, Guid establishmentId, Stream content, long length, CancellationToken cancellationToken)
    {
        if (length > storage.MaxImageBytes)
        {
            throw new DomainException(ImageTooLarge);
        }

        var format = ImageFormat.Detect(await ReadHeaderAsync(content, cancellationToken))
            ?? throw new DomainException(InvalidImageType);

        return await storage.SaveAsync(establishmentId, content, format, cancellationToken);
    }

    /// <summary>Deletes a stored photo, if any.</summary>
    public static void DeleteIfAny(this IImageStorage storage, string? photoPath)
    {
        if (photoPath is not null)
        {
            storage.Delete(photoPath);
        }
    }

    // Reads the first bytes for type detection and rewinds, so the whole file is stored.
    private static async Task<byte[]> ReadHeaderAsync(Stream content, CancellationToken cancellationToken)
    {
        if (!content.CanSeek)
        {
            throw new InvalidOperationException("The photo stream must be seekable.");
        }

        var header = new byte[ImageFormat.HeaderLength];
        var read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        content.Position = 0;
        return header[..read];
    }
}
