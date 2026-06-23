namespace GameFrameworkManager.Core.Services;

public interface IDownloadService
{
    Task DownloadAsync(string sourceUrl, string destinationPath, CancellationToken cancellationToken = default);
}

public sealed class DownloadService : IDownloadService
{
    private readonly HttpClient _httpClient = new();

    public async Task DownloadAsync(string sourceUrl, string destinationPath, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);

        if (Uri.TryCreate(sourceUrl, UriKind.Absolute, out var uri) && uri.IsFile)
        {
            File.Copy(uri.LocalPath, destinationPath, overwrite: true);
            return;
        }

        await using var source = await _httpClient.GetStreamAsync(sourceUrl, cancellationToken);
        await using var destination = File.Create(destinationPath);
        await source.CopyToAsync(destination, cancellationToken);
    }
}
