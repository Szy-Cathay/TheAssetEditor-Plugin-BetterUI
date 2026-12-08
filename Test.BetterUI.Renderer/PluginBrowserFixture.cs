using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using AssetEditor.Services.Plugins;

namespace Test.Appearance.Renderer;

internal sealed class PluginBrowserFixture : IDisposable
{
    public const string PendingId = "fixture-pending";
    public const string AvailableId = "fixture-available";
    private readonly DirectoryResponse _response = new();
    private readonly HttpClient _client;
    private readonly string _cacheFile;

    public PluginInstaller Installer { get; }
    public PluginListService DirectoryService { get; }

    public PluginBrowserFixture(string output)
    {
        var root = Path.Combine(output, "plugin-fixture-" + Guid.NewGuid().ToString("N"));
        _cacheFile = Path.Combine(root, "cache", "plugins.json");
        Installer = new PluginInstaller(Path.Combine(root, "installed"), Path.Combine(root, "changes"));
        _client = new HttpClient(_response);
        DirectoryService = new PluginListService(Installer, _client, _cacheFile);
        Installer.StageRemoval(PendingId);
    }

    public void FailWithoutCache()
    {
        File.Delete(_cacheFile);
        _response.Available = false;
    }

    public void RestoreDirectory() => _response.Available = true;

    public void Dispose() => _client.Dispose();

    private sealed class DirectoryResponse : HttpMessageHandler
    {
        public bool Available { get; set; } = true;
        private static readonly string Catalog = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            plugins = new[]
            {
                Plugin(AvailableId, "Archive Tools", "Tools for inspecting AssetEditor archives."),
                Plugin(PendingId, "Texture Notes", "Displays notes for the selected texture."),
            },
        });

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsoluteUri != PluginListService.ListUrl)
                throw new InvalidOperationException($"Unexpected fixture request: {request.RequestUri}");

            var result = new HttpResponseMessage(Available ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable);
            if (Available)
                result.Content = new StringContent(Catalog);
            return Task.FromResult(result);
        }

        private static object Plugin(string id, string name, string description) => new
        {
            id,
            name,
            description,
            author = "Test fixture",
            repo = "https://example.invalid/asseteditor/" + id,
            releases = new[]
            {
                new
                {
                    version = "1.2.0",
                    assetEditorVersion = "0.79.0",
                    published = "2026-12-08",
                    size = 4096,
                    sha256 = new string('0', 64),
                    downloadUrl = "https://example.invalid/asseteditor/" + id + ".zip",
                    dependsOn = Array.Empty<string>(),
                },
            },
        };
    }
}
