using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace GameClub.Server.Tests;

/// <summary>
/// Bidirectional OpenAPI drift guard for /api/operator/* (Issue #16 / 051).
/// Discovery uses compiled MVC metadata (DB-free reflection) — never source-text regex.
/// Loads committed source src/GameClub.Server/openapi.json (ADJ-4), not a bin/ copy.
/// </summary>
public sealed class OpenApiOperatorRoutesDriftTests
{
    // Explicit commented exclusion list (Q1=B) — hourly package tombstones still live as 404 stubs
    // but MUST NOT appear in openapi.json:
    //   GET  /api/operator/members/packages
    //   PUT  /api/operator/members/packages/{productId}
    //   POST /api/operator/members/customers/{customerId}/packages/sell
    private static readonly (string Method, string Path)[] PackageTombstones =
    [
        ("GET", "/api/operator/members/packages"),
        ("PUT", "/api/operator/members/packages/{productId}"),
        ("POST", "/api/operator/members/customers/{customerId}/packages/sell"),
    ];

    private static readonly HashSet<(string Method, string Path)> TombstoneSet =
        PackageTombstones.ToHashSet();

    // ADJ-5: SHA-256 of canonical non-operator paths JSON (C# CanonicalJsonObject) at base 37b87112
    private const string NonOperatorPathsSha256 =
        "7b0566e7c585e6748f8913dcc837d335c23665abfdb06403a401a227afde0aed";

    private const string InfoOpenApiSha256 =
        "7078dfa04b923403077d9b18ad4ccc0f42e235d615def2be22230b0fc4df3d84";

    // Inventoried query parameters that must be declared (ADJ-6)
    private static readonly Dictionary<string, string[]> RequiredQueryByPath = new(StringComparer.Ordinal)
    {
        ["/api/operator/customers/search"] = ["q"],
        ["/api/operator/game-titles/selectable"] = ["mode", "playerCount"],
        ["/api/operator/reports/income/monthly-days"] = ["year", "month"],
        ["/api/operator/members/wallet/corrections"] = ["from", "to"],
        ["/api/operator/reports/income/daily"] = ["year", "month", "day"],
        ["/api/operator/reports/income/monthly"] = ["year", "month"],
        ["/api/operator/reports/income/yearly"] = ["year"],
        ["/api/operator/reports/history"] = ["fromUtc", "toUtc", "stationId", "customerId", "operatorId", "method"],
        ["/api/operator/reports/history/export"] = ["fromUtc", "toUtc", "stationId", "customerId", "operatorId", "method"],
        ["/api/operator/reports/usage"] = ["fromUtc", "toUtc"],
        ["/api/operator/reports/free-use"] = ["fromUtc", "toUtc"],
        ["/api/operator/sessions/{sessionId}/transfer-preview"] = ["targetStationId"],
        ["/api/operator/stations/{stationId}/start-quote"] = ["playerCount", "mode", "isOnline"],
    };

    private static readonly Dictionary<(string Method, string Path), string> PrimarySuccessByOp = BuildPrimarySuccessMap();

    [Fact]
    public void openapi_operator_routes_match_live_bidirectional_with_security_and_structure()
    {
        var openapiPath = ResolveCommittedOpenApiPath();
        Assert.True(File.Exists(openapiPath), $"openapi source missing at resolved path: {openapiPath}");

        var raw = File.ReadAllText(openapiPath);
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(raw);
        }
        catch (JsonException ex)
        {
            Assert.Fail($"openapi.json JSON parse failed at {openapiPath}: {ex.Message}");
            return;
        }

        using (doc)
        {
            var root = doc.RootElement;
            Assert.True(root.TryGetProperty("openapi", out var verEl), "missing openapi version");
            var ver = verEl.GetString() ?? "";
            Assert.StartsWith("3.", ver, StringComparison.Ordinal);

            Assert.True(root.TryGetProperty("paths", out var pathsEl) && pathsEl.ValueKind == JsonValueKind.Object,
                "paths must be object");

            AssertAllRefsResolve(root);

            var live = DiscoverLiveOperatorRoutes();
            Assert.Equal(145, live.Count);

            foreach (var tomb in PackageTombstones)
            {
                Assert.Contains(tomb, live);
            }

            Assert.Equal(3, PackageTombstones.Length);

            var expected = live.Where(op => !TombstoneSet.Contains(op)).ToHashSet();
            Assert.Equal(142, expected.Count);
            Assert.Equal(live.Count, expected.Count + PackageTombstones.Length);

            var openapiOps = ExtractOperatorOps(pathsEl);

            var missing = expected.Except(openapiOps).OrderBy(x => x.Path).ThenBy(x => x.Method).ToList();
            Assert.True(missing.Count == 0,
                $"openapi missing {missing.Count} live in-scope operator ops (loaded from {openapiPath}): "
                + string.Join(", ", missing.Select(m => $"{m.Method} {m.Path}")));

            var stale = openapiOps.Except(live).OrderBy(x => x.Path).ThenBy(x => x.Method).ToList();
            Assert.True(stale.Count == 0,
                $"openapi has {stale.Count} stale/extra /api/operator ops not live (loaded from {openapiPath}): "
                + string.Join(", ", stale.Select(m => $"{m.Method} {m.Path}")));

            foreach (var tomb in PackageTombstones)
            {
                Assert.DoesNotContain(tomb, openapiOps);
            }

            Assert.Equal(142, openapiOps.Count);

            AssertSecurity(root, pathsEl);
            AssertNonOperatorSnapshot(root, pathsEl);
            AssertParametersAndSuccess(pathsEl, expected);
            AssertErrorContracts(pathsEl);

            Assert.DoesNotMatch(@"[\u0600-\u06FF]", raw);
        }
    }

    [Fact]
    public void exclusion_list_cannot_silently_grow_beyond_three_tombstones()
    {
        // RED-8 / ADJ-3: identity lock — exclusion list length is part of the contract.
        Assert.Equal(3, PackageTombstones.Length);
        var live = DiscoverLiveOperatorRoutes();
        Assert.Equal(145, live.Count);
        Assert.Equal(142, live.Count - PackageTombstones.Length);
    }

    /// <summary>B1: error responses must list live codes (not bare "Error"); login/correct/#404 coverage.</summary>
    private static void AssertErrorContracts(JsonElement pathsEl)
    {
        var bare = new List<string>();
        var saw404 = false;
        var operatorErrorDescs = new List<(string Method, string Path, string Status, string Desc)>();
        var noBillWrong = new List<string>();
        var prepaidExistsWrong = new List<string>();
        var noBillUnder409 = false;
        var prepaidExistsUnder409StartGuest = false;
        var prepaidExistsUnder409Duration = false;
        var prepaidExistsUnder409Amount = false;

        foreach (var pathProp in pathsEl.EnumerateObject())
        {
            if (!pathProp.Name.StartsWith("/api/operator", StringComparison.OrdinalIgnoreCase))
                continue;
            foreach (var methodProp in pathProp.Value.EnumerateObject())
            {
                if (!IsHttpVerb(methodProp.Name)) continue;
                if (!methodProp.Value.TryGetProperty("responses", out var responses))
                    continue;
                foreach (var resp in responses.EnumerateObject())
                {
                    if (resp.Name is "200" or "201" or "204") continue;
                    if (resp.Name == "404")
                        saw404 = true;
                    var desc = resp.Value.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "";
                    operatorErrorDescs.Add((methodProp.Name.ToUpperInvariant(), pathProp.Name, resp.Name, desc));
                    if (string.Equals(desc, "Error", StringComparison.Ordinal)
                        || string.IsNullOrWhiteSpace(desc)
                        || !desc.Contains('`'))
                    {
                        bare.Add($"{methodProp.Name.ToUpperInvariant()} {pathProp.Name} {resp.Name}: '{desc}'");
                    }

                    var hasNoBill = DescriptionHasCode(desc, "no_bill");
                    var hasPrepaidExists = DescriptionHasCode(desc, "prepaid_exists");
                    if (hasNoBill && resp.Name is "400" or "404")
                        noBillWrong.Add($"{methodProp.Name.ToUpperInvariant()} {pathProp.Name} {resp.Name}");
                    if (hasNoBill && resp.Name == "409")
                        noBillUnder409 = true;
                    if (hasPrepaidExists && resp.Name is "400" or "404")
                        prepaidExistsWrong.Add($"{methodProp.Name.ToUpperInvariant()} {pathProp.Name} {resp.Name}");
                    if (hasPrepaidExists && resp.Name == "409")
                    {
                        if (pathProp.Name == "/api/operator/stations/{stationId}/start-guest"
                            && methodProp.Name.Equals("post", StringComparison.OrdinalIgnoreCase))
                            prepaidExistsUnder409StartGuest = true;
                        if (pathProp.Name == "/api/operator/sessions/{sessionId}/prepaid/duration"
                            && methodProp.Name.Equals("post", StringComparison.OrdinalIgnoreCase))
                            prepaidExistsUnder409Duration = true;
                        if (pathProp.Name == "/api/operator/sessions/{sessionId}/prepaid/amount"
                            && methodProp.Name.Equals("post", StringComparison.OrdinalIgnoreCase))
                            prepaidExistsUnder409Amount = true;
                    }
                }
            }
        }

        Assert.True(bare.Count == 0,
            "Operator error responses must document live codes (not bare 'Error'): " + string.Join("; ", bare.Take(12)));
        Assert.True(saw404, "At least one /api/operator/* operation must document HTTP 404");

        Assert.True(noBillWrong.Count == 0,
            "`no_bill` must not appear under 400/404 (live is 409): " + string.Join("; ", noBillWrong.Take(12)));
        Assert.True(noBillUnder409, "`no_bill` must appear under 409 on at least one operator operation");
        Assert.True(prepaidExistsWrong.Count == 0,
            "`prepaid_exists` must not appear under 400/404 (live is 409): " + string.Join("; ", prepaidExistsWrong.Take(12)));
        Assert.True(prepaidExistsUnder409StartGuest,
            "POST /api/operator/stations/{stationId}/start-guest must document 409 prepaid_exists");
        Assert.True(prepaidExistsUnder409Duration,
            "POST /api/operator/sessions/{sessionId}/prepaid/duration must document 409 prepaid_exists");
        Assert.True(prepaidExistsUnder409Amount,
            "POST /api/operator/sessions/{sessionId}/prepaid/amount must document 409 prepaid_exists");

        // bill/confirm, bill/cancel, bill/open, bill/surcharge must list no_bill under 409
        foreach (var billPath in new[]
                 {
                     "/api/operator/sessions/{sessionId}/bill/confirm",
                     "/api/operator/sessions/{sessionId}/bill/cancel",
                     "/api/operator/sessions/{sessionId}/bill/open",
                     "/api/operator/sessions/{sessionId}/bill/surcharge",
                 })
        {
            Assert.True(pathsEl.TryGetProperty(billPath, out var billItem));
            Assert.True(billItem.TryGetProperty("post", out var billOp));
            Assert.True(billOp.TryGetProperty("responses", out var billResp));
            Assert.True(billResp.TryGetProperty("409", out var bill409),
                $"POST {billPath} must document 409");
            Assert.True(DescriptionHasCode(bill409.GetProperty("description").GetString(), "no_bill"),
                $"POST {billPath} must document 409 no_bill");
        }

        Assert.True(pathsEl.TryGetProperty("/api/operator/stations/{stationId}/defaults", out var defaultsPath));
        Assert.True(defaultsPath.TryGetProperty("patch", out var defaultsOp));
        var defaultsDesc = defaultsOp.TryGetProperty("description", out var defaultsDescEl)
            ? defaultsDescEl.GetString() ?? ""
            : "";
        Assert.Contains("Manager or Owner", defaultsDesc, StringComparison.Ordinal);
        Assert.True(defaultsOp.TryGetProperty("responses", out var defaultsResp));
        Assert.True(defaultsResp.TryGetProperty("403", out var defaults403),
            "PATCH /api/operator/stations/{stationId}/defaults must document 403 (RequireManager after PR #140)");
        Assert.True(DescriptionHasCode(defaults403.GetProperty("description").GetString(), "forbidden"),
            "PATCH /api/operator/stations/{stationId}/defaults must document 403 forbidden");
        if (defaultsResp.TryGetProperty("400", out var defaults400))
        {
            var d400 = defaults400.GetProperty("description").GetString() ?? "";
            Assert.False(DescriptionHasCode(d400, "invalid_mode"),
                "PATCH /api/operator/stations/{stationId}/defaults must NOT document 400 invalid_mode");
            Assert.False(DescriptionHasCode(d400, "invalid_players"),
                "PATCH /api/operator/stations/{stationId}/defaults must NOT document 400 invalid_players");
        }

        Assert.True(pathsEl.TryGetProperty("/api/operator/sessions/{sessionId}/player-count", out var playerPath));
        Assert.True(playerPath.TryGetProperty("patch", out var playerOp));
        Assert.True(playerOp.TryGetProperty("responses", out var playerResp));
        Assert.True(playerResp.TryGetProperty("400", out var player400),
            "PATCH /api/operator/sessions/{sessionId}/player-count must document 400");
        Assert.True(DescriptionHasCode(player400.GetProperty("description").GetString(), "invalid_players"),
            "PATCH /api/operator/sessions/{sessionId}/player-count must document 400 invalid_players");

        Assert.True(pathsEl.TryGetProperty("/api/operator/stations/{stationId}/start-guest", out var startGuestPath));
        Assert.True(startGuestPath.TryGetProperty("post", out var startGuestOp));
        Assert.True(startGuestOp.TryGetProperty("responses", out var startGuestResp));
        Assert.True(startGuestResp.TryGetProperty("409", out var startGuest409));
        Assert.True(DescriptionHasCode(startGuest409.GetProperty("description").GetString(), "test_mode"),
            "POST /api/operator/stations/{stationId}/start-guest must document 409 test_mode");
        Assert.True(startGuestResp.TryGetProperty("400", out var startGuest400));
        Assert.True(DescriptionHasCode(startGuest400.GetProperty("description").GetString(), "not_pc"),
            "POST /api/operator/stations/{stationId}/start-guest must document 400 not_pc");

        Assert.True(pathsEl.TryGetProperty("/api/operator/auth/login", out var loginPath));
        Assert.True(loginPath.TryGetProperty("post", out var loginOp));
        Assert.True(loginOp.TryGetProperty("responses", out var loginResp));
        Assert.True(loginResp.TryGetProperty("401", out var login401),
            "POST /api/operator/auth/login must document 401");
        Assert.True(DescriptionHasCode(login401.GetProperty("description").GetString(), "invalid_login"),
            "POST /api/operator/auth/login must document 401 invalid_login");
        Assert.True(loginResp.TryGetProperty("429", out var login429),
            "POST /api/operator/auth/login must document 429 login_locked");
        Assert.True(DescriptionHasCode(login429.GetProperty("description").GetString(), "login_locked"),
            "POST /api/operator/auth/login must document 429 login_locked");

        const string correctPath = "/api/operator/members/wallet/top-ups/{topUpGroupId}/correct";
        Assert.True(pathsEl.TryGetProperty(correctPath, out var correctItem));
        Assert.True(correctItem.TryGetProperty("post", out var correctOp));
        Assert.True(correctOp.TryGetProperty("responses", out var correctResp));
        Assert.False(correctResp.TryGetProperty("403", out _),
            "POST .../wallet/top-ups/{topUpGroupId}/correct must NOT declare 403 (live path uses 409 correction_window_closed)");
        Assert.True(correctResp.TryGetProperty("409", out var correct409));
        Assert.True(DescriptionHasCode(correct409.GetProperty("description").GetString(), "correction_window_closed"),
            "POST .../wallet/top-ups/{topUpGroupId}/correct must document 409 correction_window_closed");

        // Spot-check plan example codes in operator response descriptions only (not components.schemas).
        foreach (var code in new[]
                 {
                     "target_required", "command_required", "not_found", "station_busy", "already_paused",
                     "invalid_rate", "not_pc_group", "invalid_login", "login_locked",
                     "destination_card_required", "destination_card_invalid", "correction_window_closed",
                     "free_idle_forbidden",
                 })
        {
            Assert.True(
                operatorErrorDescs.Any(e => DescriptionHasCode(e.Desc, code)),
                $"Operator paths.*.responses.* must document `{code}` (schema-only mention is not enough)");
        }
    }

    private static bool DescriptionHasCode(string? description, string code)
    {
        if (string.IsNullOrEmpty(description)) return false;
        // Match backtick-wrapped code tokens only (structural, not whole-file substring).
        return description.Contains($"`{code}`", StringComparison.Ordinal);
    }

    private static void AssertSecurity(JsonElement root, JsonElement pathsEl)
    {
        Assert.True(root.TryGetProperty("components", out var components));
        Assert.True(components.TryGetProperty("securitySchemes", out var schemes));

        Assert.True(schemes.TryGetProperty("OperatorSession", out var opSession), "OperatorSession scheme missing");
        Assert.Equal("apiKey", opSession.GetProperty("type").GetString());
        Assert.Equal("cookie", opSession.GetProperty("in").GetString());
        Assert.Equal("gameclub_operator", opSession.GetProperty("name").GetString());

        Assert.True(schemes.TryGetProperty("ApiKey", out var apiKey), "ApiKey scheme missing");
        Assert.Equal("apiKey", apiKey.GetProperty("type").GetString());
        Assert.Equal("header", apiKey.GetProperty("in").GetString());
        Assert.Equal("X-Api-Key", apiKey.GetProperty("name").GetString());

        Assert.True(root.TryGetProperty("security", out var docSec));
        Assert.True(IsExactSecurity(docSec, "ApiKey"), "document-level security must be [{ApiKey:[]}]");

        foreach (var pathProp in pathsEl.EnumerateObject())
        {
            var path = pathProp.Name;
            foreach (var methodProp in pathProp.Value.EnumerateObject())
            {
                if (!IsHttpVerb(methodProp.Name)) continue;
                var op = methodProp.Value;
                var effective = op.TryGetProperty("security", out var opSec) ? opSec : docSec;

                if (path.StartsWith("/api/operator", StringComparison.OrdinalIgnoreCase))
                {
                    var isAnonymousSetup =
                        (string.Equals(path, "/api/operator/setup/status", StringComparison.OrdinalIgnoreCase)
                            && string.Equals(methodProp.Name, "get", StringComparison.OrdinalIgnoreCase))
                        || (string.Equals(path, "/api/operator/setup", StringComparison.OrdinalIgnoreCase)
                            && string.Equals(methodProp.Name, "post", StringComparison.OrdinalIgnoreCase));
                    if (((string.Equals(path, "/api/operator/auth/login", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(path, "/api/operator/auth/logout", StringComparison.OrdinalIgnoreCase))
                        && string.Equals(methodProp.Name, "post", StringComparison.OrdinalIgnoreCase))
                        || isAnonymousSetup)
                    {
                        Assert.True(IsEmptySecurity(effective),
                            $"{methodProp.Name.ToUpperInvariant()} {path} must have security: []");
                    }
                    else
                    {
                        Assert.True(IsExactSecurity(effective, "OperatorSession"),
                            $"{methodProp.Name.ToUpperInvariant()} {path} effective security must be [{{OperatorSession:[]}}]");
                    }
                }
                else
                {
                    Assert.True(IsExactSecurity(effective, "ApiKey"),
                        $"non-operator {methodProp.Name.ToUpperInvariant()} {path} must keep ApiKey security");
                    Assert.False(SecurityReferences(effective, "OperatorSession"),
                        $"non-operator {path} must not reference OperatorSession");
                }
            }
        }
    }

    private static void AssertNonOperatorSnapshot(JsonElement root, JsonElement pathsEl)
    {
        using var nonOpDoc = JsonDocument.Parse("{}");
        var nonOp = new Dictionary<string, JsonElement>();
        foreach (var p in pathsEl.EnumerateObject())
        {
            if (!p.Name.StartsWith("/api/operator", StringComparison.OrdinalIgnoreCase))
                nonOp[p.Name] = p.Value.Clone();
        }

        Assert.Equal(22, nonOp.Count);

        var canon = CanonicalJsonObject(nonOp);
        var hash = Sha256Hex(canon);
        Assert.Equal(NonOperatorPathsSha256, hash);

        var infoObj = new Dictionary<string, JsonElement>
        {
            ["openapi"] = root.GetProperty("openapi").Clone(),
            ["info"] = root.GetProperty("info").Clone(),
        };
        Assert.Equal(InfoOpenApiSha256, Sha256Hex(CanonicalJsonObject(infoObj)));

        // Existing base schemas must remain (additions allowed). Locked names from 37b87112:
        string[] locked =
        [
            "CheckpointRequest", "ManualSettleRequest", "PlayerCountRequest", "RateConfigUpdateRequest",
            "RateLineUpdate", "RegisterRequest", "StartRequest", "UpdateGroupRequest", "UpdateStationRequest",
        ];
        var schemas = root.GetProperty("components").GetProperty("schemas");
        foreach (var name in locked)
        {
            Assert.True(schemas.TryGetProperty(name, out _), $"locked schema missing: {name}");
        }
    }

    private static void AssertParametersAndSuccess(JsonElement pathsEl, HashSet<(string Method, string Path)> expected)
    {
        foreach (var (method, path) in expected)
        {
            Assert.True(pathsEl.TryGetProperty(path, out var pathItem), $"missing path item {path}");
            var verb = method.ToLowerInvariant();
            Assert.True(pathItem.TryGetProperty(verb, out var op), $"missing {method} on {path}");

            var declaredParams = CollectParameters(pathItem, op);

            foreach (Match m in Regex.Matches(path, @"\{([^}]+)\}"))
            {
                var name = m.Groups[1].Value;
                Assert.True(
                    declaredParams.Any(p => p.In == "path" && p.Name == name && p.Required),
                    $"{method} {path} missing required path param '{name}'");
            }

            if (RequiredQueryByPath.TryGetValue(path, out var queries))
            {
                foreach (var q in queries)
                {
                    Assert.True(
                        declaredParams.Any(p => p.In == "query" && p.Name == q),
                        $"{method} {path} missing query param '{q}'");
                }
            }

            Assert.True(PrimarySuccessByOp.TryGetValue((method, path), out var success),
                $"no primary success mapped for {method} {path}");
            Assert.True(
                op.TryGetProperty("responses", out var responses)
                && responses.TryGetProperty(success, out _),
                $"{method} {path} must declare primary success status {success}");
        }
    }

    private static List<(string Name, string In, bool Required)> CollectParameters(JsonElement pathItem, JsonElement op)
    {
        var list = new List<(string, string, bool)>();
        void AddFrom(JsonElement container)
        {
            if (!container.TryGetProperty("parameters", out var arr) || arr.ValueKind != JsonValueKind.Array)
                return;
            foreach (var p in arr.EnumerateArray())
            {
                var name = p.GetProperty("name").GetString() ?? "";
                var inn = p.GetProperty("in").GetString() ?? "";
                var req = p.TryGetProperty("required", out var r) && r.ValueKind == JsonValueKind.True;
                if (inn == "path") req = true;
                list.Add((name, inn, req));
            }
        }

        AddFrom(pathItem);
        AddFrom(op);
        return list;
    }

    private static HashSet<(string Method, string Path)> ExtractOperatorOps(JsonElement pathsEl)
    {
        var set = new HashSet<(string Method, string Path)>();
        foreach (var pathProp in pathsEl.EnumerateObject())
        {
            if (!pathProp.Name.StartsWith("/api/operator", StringComparison.OrdinalIgnoreCase))
                continue;
            foreach (var methodProp in pathProp.Value.EnumerateObject())
            {
                if (!IsHttpVerb(methodProp.Name)) continue;
                set.Add((methodProp.Name.ToUpperInvariant(), pathProp.Name));
            }
        }

        return set;
    }

    private static HashSet<(string Method, string Path)> DiscoverLiveOperatorRoutes()
    {
        var asm = typeof(Program).Assembly;
        var routes = new HashSet<(string Method, string Path)>();
        foreach (var type in asm.GetTypes())
        {
            if (!typeof(ControllerBase).IsAssignableFrom(type) || type.IsAbstract)
                continue;
            var routeAttr = type.GetCustomAttributes(true).OfType<RouteAttribute>().FirstOrDefault();
            if (routeAttr?.Template is null)
                continue;
            var baseRoute = routeAttr.Template.Trim('/');
            if (!baseRoute.StartsWith("api/operator", StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                foreach (var attr in method.GetCustomAttributes(true).OfType<HttpMethodAttribute>())
                {
                    var template = attr.Template?.Trim('/') ?? "";
                    var full = "/" + baseRoute + (string.IsNullOrEmpty(template) ? "" : "/" + template);
                    full = Regex.Replace(full, @":[^}/]+", "");
                    foreach (var httpMethod in attr.HttpMethods)
                        routes.Add((httpMethod.ToUpperInvariant(), full));
                }
            }
        }

        return routes;
    }

    internal static string ResolveCommittedOpenApiPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var sln = dir.GetFiles("GameClub.sln*").FirstOrDefault();
            if (sln is not null)
            {
                var candidate = Path.Combine(dir.FullName, "src", "GameClub.Server", "openapi.json");
                if (File.Exists(candidate))
                    return candidate;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException(
            $"Could not locate repo root (GameClub.sln*) from AppContext.BaseDirectory={AppContext.BaseDirectory}");
    }

    private static void AssertAllRefsResolve(JsonElement root)
    {
        var unresolved = new List<string>();
        Walk(root, "#", (el, path) =>
        {
            if (el.ValueKind == JsonValueKind.Object
                && el.TryGetProperty("$ref", out var refEl)
                && refEl.ValueKind == JsonValueKind.String)
            {
                var r = refEl.GetString() ?? "";
                if (!r.StartsWith("#/", StringComparison.Ordinal))
                {
                    unresolved.Add($"{path} -> {r} (external)");
                    return;
                }

                if (!TryResolvePointer(root, r, out _))
                    unresolved.Add($"{path} -> {r}");
            }
        });

        Assert.True(unresolved.Count == 0, "Unresolved $ref: " + string.Join("; ", unresolved));
    }

    private static bool TryResolvePointer(JsonElement root, string pointer, out JsonElement value)
    {
        value = default;
        if (!pointer.StartsWith("#/", StringComparison.Ordinal))
            return false;
        var parts = pointer[2..].Split('/', StringSplitOptions.RemoveEmptyEntries);
        var cur = root;
        foreach (var raw in parts)
        {
            var part = raw.Replace("~1", "/").Replace("~0", "~");
            if (cur.ValueKind != JsonValueKind.Object || !cur.TryGetProperty(part, out cur))
                return false;
        }

        value = cur;
        return true;
    }

    private static void Walk(JsonElement el, string path, Action<JsonElement, string> visit)
    {
        visit(el, path);
        switch (el.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in el.EnumerateObject())
                    Walk(p.Value, path + "/" + p.Name, visit);
                break;
            case JsonValueKind.Array:
                var i = 0;
                foreach (var item in el.EnumerateArray())
                    Walk(item, path + "/" + i++, visit);
                break;
        }
    }

    private static bool IsHttpVerb(string name) =>
        name is "get" or "post" or "put" or "patch" or "delete" or "head" or "options" or "trace";

    private static bool IsEmptySecurity(JsonElement security) =>
        security.ValueKind == JsonValueKind.Array && security.GetArrayLength() == 0;

    private static bool IsExactSecurity(JsonElement security, string scheme)
    {
        if (security.ValueKind != JsonValueKind.Array || security.GetArrayLength() != 1)
            return false;
        var item = security[0];
        if (item.ValueKind != JsonValueKind.Object)
            return false;
        var props = item.EnumerateObject().ToList();
        if (props.Count != 1 || props[0].Name != scheme)
            return false;
        return props[0].Value.ValueKind == JsonValueKind.Array && props[0].Value.GetArrayLength() == 0;
    }

    private static bool SecurityReferences(JsonElement security, string scheme)
    {
        if (security.ValueKind != JsonValueKind.Array) return false;
        foreach (var item in security.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty(scheme, out _))
                return true;
        }

        return false;
    }

    private static string CanonicalJsonObject(Dictionary<string, JsonElement> obj)
    {
        var sb = new StringBuilder();
        sb.Append('{');
        var first = true;
        foreach (var key in obj.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append(JsonSerializer.Serialize(key));
            sb.Append(':');
            sb.Append(CanonicalElement(obj[key]));
        }

        sb.Append('}');
        return sb.ToString();
    }

    private static string CanonicalElement(JsonElement el)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Object:
            {
                var dict = el.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
                return CanonicalJsonObject(dict);
            }
            case JsonValueKind.Array:
            {
                var sb = new StringBuilder();
                sb.Append('[');
                var first = true;
                foreach (var item in el.EnumerateArray())
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(CanonicalElement(item));
                }

                sb.Append(']');
                return sb.ToString();
            }
            case JsonValueKind.String:
                return JsonSerializer.Serialize(el.GetString());
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
                return el.GetRawText();
            default:
                return el.GetRawText();
        }
    }

    private static string Sha256Hex(string s)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(s));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static Dictionary<(string Method, string Path), string> BuildPrimarySuccessMap()
    {
        var map = new Dictionary<(string Method, string Path), string>();
        foreach (var op in DiscoverLiveOperatorRoutes())
        {
            if (TombstoneSet.Contains(op)) continue;
            map[op] = "200";
        }

        void Set(string method, string path, string status) => map[(method, path)] = status;

        Set("POST", "/api/operator/customers", "201");
        Set("POST", "/api/operator/stations/{stationId}/start", "201");
        Set("POST", "/api/operator/stations/{stationId}/start-guest", "201");
        Set("POST", "/api/operator/games", "201");
        Set("POST", "/api/operator/game-titles", "201");
        Set("POST", "/api/operator/users", "201");
        Set("POST", "/api/operator/stations/admin", "201");
        Set("POST", "/api/operator/catalog/items/{id}/deactivate", "204");
        Set("POST", "/api/operator/users/{id}/deactivate", "204");
        Set("POST", "/api/operator/users/{id}/activate", "204");
        Set("PATCH", "/api/operator/users/{id}/pin", "204");
        Set("POST", "/api/operator/sessions/{sessionId}/pause", "204");
        Set("POST", "/api/operator/sessions/{sessionId}/resume", "204");
        Set("PATCH", "/api/operator/sessions/{sessionId}/player-count", "204");
        Set("POST", "/api/operator/sessions/{sessionId}/bill/cancel", "204");
        Set("POST", "/api/operator/sessions/{sessionId}/prepaid/dismiss-alert", "204");
        Set("POST", "/api/operator/sessions/{sessionId}/force-logout", "204");
        Set("PUT", "/api/operator/customers/{customerId}/credential", "204");
        Set("POST", "/api/operator/invoices/{number}/void", "204");
        Set("PUT", "/api/operator/invoices/{number}/note", "204");
        Set("POST", "/api/operator/payments/{paymentLineId}/confirm", "204");
        Set("POST", "/api/operator/payments/{paymentLineId}/reject", "204");
        Set("POST", "/api/operator/catalog/items/{id}/stock-adjust", "204");
        Set("POST", "/api/operator/users/{id}/unlock", "204");
        Set("POST", "/api/operator/auth/logout", "204");
        Set("POST", "/api/operator/panel-login-lock/client-ips/unlock", "204");
        Set("DELETE", "/api/operator/game-titles/{id}", "204");
        Set("PUT", "/api/operator/members/settings/operator-gift-cap", "204");
        Set("GET", "/api/operator/members/settings/debt-floor", "200");
        Set("PUT", "/api/operator/members/settings/debt-floor", "204");
        Set("PUT", "/api/operator/members/settings/level-ladder", "204");
        Set("PUT", "/api/operator/members/settings/birthday", "204");
        Set("PUT", "/api/operator/members/settings/discount-cap", "204");
        Set("PUT", "/api/operator/members/settings/pc-writeoff-cap", "204");
        Set("PUT", "/api/operator/members/customers/{customerId}/birthday", "204");
        Set("POST", "/api/operator/members/wallet/pending/{pendingId}/confirm", "204");
        Set("POST", "/api/operator/members/wallet/pending/{pendingId}/reject", "204");
        Set("PUT", "/api/operator/kiosk-credentials/{role}", "204");
        Set("PUT", "/api/operator/customers/{customerId}", "403");
        return map;
    }
}
