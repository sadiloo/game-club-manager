using GameClub.Server.Services;

namespace GameClub.Server.Operator;

/// <summary>Endpoint-scoped CSRF for POST /api/operator/auth/change-password only (065).</summary>
internal static class OperatorChangePasswordCsrf
{
    /// <summary>
    /// Same-origin uses <see cref="HttpRequest.Scheme"/>, <see cref="HttpRequest.Host"/> only (no X-Forwarded-* trust on this host).
    /// </summary>
    internal static void EnsureAllowed(HttpRequest request)
    {
        var origin = request.Headers.Origin.ToString();
        var fetchSite = request.Headers["Sec-Fetch-Site"].ToString();

        if (!string.IsNullOrEmpty(origin) && !IsSameOrigin(request, origin))
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Cross-site request rejected.");
        }

        if (string.Equals(fetchSite, "cross-site", StringComparison.OrdinalIgnoreCase))
        {
            throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Cross-site request rejected.");
        }

        if (string.Equals(fetchSite, "same-site", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(origin) || !IsSameOrigin(request, origin))
            {
                throw new ApiException(StatusCodes.Status403Forbidden, "forbidden", "Cross-site request rejected.");
            }
        }
    }

    private static bool IsSameOrigin(HttpRequest request, string originHeader)
    {
        if (!Uri.TryCreate(originHeader, UriKind.Absolute, out var origin))
        {
            return false;
        }

        if (!string.Equals(origin.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var requestHost = request.Host;
        if (!string.Equals(origin.Host, requestHost.Host, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var originPort = origin.IsDefaultPort ? -1 : origin.Port;
        var requestPort = requestHost.Port ?? (request.Scheme == "https" ? 443 : 80);
        if (origin.IsDefaultPort)
        {
            originPort = origin.Scheme == "https" ? 443 : 80;
        }

        return originPort == requestPort;
    }
}
