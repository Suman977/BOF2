using BOF2.Application.Common;

namespace BOF2.Api.Infrastructure;

public static class FormFileExtensions
{
    /// <summary>Runs <paramref name="action"/> with the upload (or null), keeping the stream open for its duration.</summary>
    public static async Task<T> WithUploadAsync<T>(this IFormFile? file, Func<FileUpload?, Task<T>> action)
    {
        if (file is null) return await action(null);

        await using var stream = file.OpenReadStream();
        return await action(new FileUpload(stream, file.FileName, file.ContentType, file.Length));
    }

    /// <summary>Opens every file as an upload for the duration of <paramref name="action"/>.</summary>
    public static async Task<T> WithUploadsAsync<T>(this IReadOnlyList<IFormFile>? files, Func<IReadOnlyList<FileUpload>, Task<T>> action)
    {
        var streams = new List<Stream>();
        try
        {
            var uploads = new List<FileUpload>();
            foreach (var file in files ?? [])
            {
                var stream = file.OpenReadStream();
                streams.Add(stream);
                uploads.Add(new FileUpload(stream, file.FileName, file.ContentType, file.Length));
            }
            return await action(uploads);
        }
        finally
        {
            foreach (var stream in streams) await stream.DisposeAsync();
        }
    }
}
