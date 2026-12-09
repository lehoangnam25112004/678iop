using System.Text.Json;

namespace _678iop.Services;

public sealed class AppBaseUrlResolver(
    IConfiguration configuration,
    IWebHostEnvironment environment,
    ILogger<AppBaseUrlResolver> logger)
{
    public string Resolve(HttpRequest request)
    {
        var configuredBaseUrl = Normalize(configuration["App:BaseUrl"]);
        if (!environment.IsDevelopment())
        {
            return configuredBaseUrl ?? GetRequestBaseUrl(request);
        }

        var launchProfileBaseUrl = ReadHttpLaunchProfileUrl();

        if (launchProfileBaseUrl is not null)
        {
            if (configuredBaseUrl is not null &&
                Uri.Equals(new Uri(configuredBaseUrl), new Uri(launchProfileBaseUrl)))
            {
                return configuredBaseUrl;
            }

            logger.LogWarning(
                "App:BaseUrl is missing or differs from the HTTP launch profile; using {BaseUrl}.",
                launchProfileBaseUrl);
            return launchProfileBaseUrl;
        }

        if (configuredBaseUrl is not null)
        {
            return configuredBaseUrl;
        }

        return GetRequestBaseUrl(request);
    }

    private static string GetRequestBaseUrl(HttpRequest request)
    {
        if (request.Scheme is not ("http" or "https") || !request.Host.HasValue)
        {
            throw new InvalidOperationException(
                "No App:BaseUrl, HTTP launch profile, or valid request host is available.");
        }

        return $"{request.Scheme}://{request.Host}";
    }

    private string? ReadHttpLaunchProfileUrl()
    {
        var path = Path.Combine(environment.ContentRootPath, "Properties", "launchSettings.json");
        if (!File.Exists(path))
        {
            return null;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        if (!document.RootElement.TryGetProperty("profiles", out var profiles) ||
            !profiles.TryGetProperty("http", out var httpProfile) ||
            !httpProfile.TryGetProperty("applicationUrl", out var applicationUrl) ||
            applicationUrl.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var candidates = applicationUrl.GetString()!.Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (var candidate in candidates)
        {
            if (Uri.TryCreate(candidate.Trim(), UriKind.Absolute, out var uri) &&
                uri.Scheme == Uri.UriSchemeHttp)
            {
                return uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
            }
        }

        return null;
    }

    private static string? Normalize(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        return uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
    }
}
