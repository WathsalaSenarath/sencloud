using System.Text.RegularExpressions;
using SenCloud.Api.Endpoints;

namespace SenCloud.Api.Validation;

/// <summary>
/// Input rules for apps. Names become Kubernetes object names and hostnames,
/// so they must be valid DNS labels (RFC 1123).
/// </summary>
public static partial class AppValidation
{
    public const int MaxNameLength = 63;
    public const int MaxImageLength = 255;
    public const int MaxGitUrlLength = 500;

    [GeneratedRegex("^[a-z0-9]([-a-z0-9]*[a-z0-9])?$")]
    private static partial Regex DnsLabel();

    public static bool IsValidName(string? name) =>
        !string.IsNullOrEmpty(name)
        && name.Length <= MaxNameLength
        && DnsLabel().IsMatch(name);

    // Restricting to https blocks local paths (file://) and other protocols git would accept
    public static bool IsValidGitUrl(string? url) =>
        !string.IsNullOrEmpty(url)
        && url.Length <= MaxGitUrlLength
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps;

    public static Dictionary<string, string[]> Validate(CreateAppRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (!IsValidName(request.Name))
            errors["name"] = ["Use 1-63 lowercase letters, digits or '-', starting and ending with a letter or digit."];

        var hasImage = !string.IsNullOrWhiteSpace(request.Image);
        var hasGitUrl = !string.IsNullOrWhiteSpace(request.GitUrl);

        if (hasImage == hasGitUrl)
            errors["source"] = ["Send either 'image' or 'gitUrl' (exactly one)."];

        if (hasImage && request.Image!.Length > MaxImageLength)
            errors["image"] = ["Image can be at most 255 characters, e.g. 'nginx' or 'nginx:1.27'."];

        if (hasGitUrl && !IsValidGitUrl(request.GitUrl))
            errors["gitUrl"] = ["Use a public https URL, e.g. 'https://github.com/user/repo' (max 500 characters)."];

        if (request.Port is < 1 or > 65535)
            errors["port"] = ["Port must be between 1 and 65535."];

        return errors;
    }
}