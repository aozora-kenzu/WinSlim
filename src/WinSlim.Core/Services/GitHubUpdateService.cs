using System.Text.Json;
using WinSlim.Core.Models;

namespace WinSlim.Core.Services;

// Layanan pemeriksaan versi rilis terbaru melalui GitHub Releases API
public sealed class GitHubUpdateService
{
    private readonly HttpClient _httpClient;
    private readonly LogService _log;

    public GitHubUpdateService(HttpClient httpClient, LogService log)
    {
        _httpClient = httpClient;
        _log = log;
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        var apiUrl = $"https://api.github.com/repos/{AppMetadata.GitHubOwner}/{AppMetadata.RepositoryName}/releases/latest";

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, apiUrl);
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            if (_httpClient.DefaultRequestHeaders.UserAgent.Count == 0)
            {
                req.Headers.UserAgent.ParseAdd($"{AppMetadata.AppName}/{AppMetadata.Version}");
            }

            using var resp = await _httpClient.SendAsync(req, ct).ConfigureAwait(false);
            if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return new UpdateCheckResult
                {
                    Succeeded = true,
                    HasUpdate = false,
                    CurrentVersion = AppMetadata.Version,
                    LatestVersion = AppMetadata.Version,
                    ReleaseUrl = AppMetadata.RepositoryUrl,
                    ReleaseNotes = "No published GitHub release found yet."
                };
            }

            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var tagName = root.TryGetProperty("tag_name", out var tag) ? tag.GetString() ?? AppMetadata.Version : AppMetadata.Version;
            var htmlUrl = root.TryGetProperty("html_url", out var url) ? url.GetString() ?? AppMetadata.RepositoryUrl : AppMetadata.RepositoryUrl;
            var body = root.TryGetProperty("body", out var notes) ? notes.GetString() ?? string.Empty : string.Empty;

            var cleanLatest = tagName.TrimStart('v', 'V');
            var hasUpdate = IsNewerVersion(AppMetadata.Version, cleanLatest);

            _log.Info("Updater", hasUpdate
                ? $"Update available: v{cleanLatest} (current v{AppMetadata.Version})."
                : $"WinSlim v{AppMetadata.Version} is up to date.");

            return new UpdateCheckResult
            {
                Succeeded = true,
                HasUpdate = hasUpdate,
                CurrentVersion = AppMetadata.Version,
                LatestVersion = cleanLatest,
                ReleaseUrl = htmlUrl,
                ReleaseNotes = body
            };
        }
        catch (Exception ex)
        {
            _log.Warning("Updater", $"Update check failed: {ex.Message}");
            return new UpdateCheckResult
            {
                Succeeded = false,
                HasUpdate = false,
                CurrentVersion = AppMetadata.Version,
                LatestVersion = AppMetadata.Version,
                ErrorMessage = ex.Message
            };
        }
    }

    public static bool IsNewerVersion(string currentVersion, string candidateVersion)
    {
        if (!Version.TryParse(Normalize(currentVersion), out var current))
        {
            return false;
        }

        if (!Version.TryParse(Normalize(candidateVersion), out var candidate))
        {
            return false;
        }

        if (candidate != current)
        {
            return candidate > current;
        }

        // Anggap rilis stabil lebih baru daripada build pra-rilis dengan nomor versi sama
        var currentIsPre = currentVersion.Contains('-');
        var candidateIsPre = candidateVersion.Contains('-');
        return currentIsPre && !candidateIsPre;
    }

    private static string Normalize(string v)
    {
        var clean = v.Trim().TrimStart('v', 'V');
        var dash = clean.IndexOf('-');
        if (dash >= 0)
        {
            clean = clean[..dash];
        }
        return clean;
    }
}
