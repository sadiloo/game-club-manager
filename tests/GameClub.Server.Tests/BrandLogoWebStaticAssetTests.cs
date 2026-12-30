using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GameClub.Server.Tests;

[Collection("server")]
public sealed class BrandLogoWebStaticAssetTests(GameClubWebApplicationFactory factory)
{
    public const string LockupSha256 = "0655ce81ab18aa10d75e071a2085a9cd4f741388a4c11a7ac73169f89fc99302";
    public const string LockupDarkSha256 = "56cc6bb8f6eb2eedd0863e8734f9f50a50827379be1b09a1abf511088508daee";
    public const string MarkLightSha256 = "0c365c3aef8c5ae4fdb5ab9cb0ae4f0a9fe7cf0969488618d6256cf316725a9d";
    public const string MarkDarkSha256 = "499cf6bc4355ba0933520d105c8e24bd62f4ab982179b35f62f5d26878d02002";
    public const string MarkSmallSha256 = "fe615bb4417cb5de43ed6b2d93b6ade213b5a8e83eb4e67f98a6c9cd47385d7d";
    public const string FaviconSha256 = "e1a48a93152422c63b93ad4d017d98c697216e6904aa3e5d6b83c965d96847a5";

    [Fact]
    public async Task anonymous_get_stacked_lockup_returns_inventory_bytes()
        => await AssertBrandFileAsync(
            "/operator/brand/checkpoint-lockup-stacked-light.svg",
            "image/svg+xml",
            LockupSha256);

    [Fact]
    public async Task anonymous_get_light_mark_returns_inventory_bytes()
        => await AssertBrandFileAsync(
            "/operator/brand/checkpoint-mark-light.svg",
            "image/svg+xml",
            MarkLightSha256);

    [Fact]
    public async Task anonymous_get_dark_stacked_lockup_returns_inventory_bytes()
        => await AssertBrandFileAsync(
            "/operator/brand/checkpoint-lockup-stacked-dark.svg",
            "image/svg+xml",
            LockupDarkSha256);

    [Fact]
    public async Task anonymous_get_dark_mark_returns_inventory_bytes()
        => await AssertBrandFileAsync(
            "/operator/brand/checkpoint-mark-dark.svg",
            "image/svg+xml",
            MarkDarkSha256);

    [Fact]
    public async Task anonymous_get_small_mark_returns_inventory_bytes()
        => await AssertBrandFileAsync(
            "/operator/brand/checkpoint-mark-small.svg",
            "image/svg+xml",
            MarkSmallSha256);

    [Fact]
    public async Task anonymous_get_favicon_ico_returns_inventory_bytes()
        => await AssertBrandFileAsync(
            "/operator/brand/favicon.ico",
            expectedMediaPrefix: "image/",
            FaviconSha256);

    [Fact]
    public async Task anonymous_root_favicon_stays_401()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/favicon.ico");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task anonymous_brand_path_outside_operator_stays_401()
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/brand/checkpoint-lockup-stacked-light.svg");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/operator/brand/checkpoint-lockup-horizontal-light.svg")]
    [InlineData("/operator/brand/checkpoint-appicon-light.svg")]
    public async Task operator_brand_does_not_serve_out_of_inventory_files(string path)
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task AssertBrandFileAsync(string path, string expectedMediaPrefix, string expectedSha256)
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        var media = response.Content.Headers.ContentType?.MediaType ?? "";
        Assert.StartsWith(expectedMediaPrefix, media, StringComparison.OrdinalIgnoreCase);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.NotEmpty(bytes);
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        Assert.Equal(expectedSha256, sha);
    }
}
