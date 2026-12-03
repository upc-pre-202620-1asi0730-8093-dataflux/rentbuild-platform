using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Routing;
using RentBuild.Platform.Shared.Interfaces.Rest;
using Xunit;
namespace RentBuild.Platform.Tests.Integration;

public sealed class OpenApiContractTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    async Task<JsonNode> Document(string? forwardedProto = null)
    {
        using var client = factory.CreateClient();
        if (forwardedProto is not null)
            client.DefaultRequestHeaders.Add("X-Forwarded-Proto", forwardedProto);
        return JsonNode.Parse(await client.GetStringAsync("/openapi/v1.json"))!;
    }
    [Fact]
    public async Task ServerUsesTheSchemeForwardedByTheProxy() =>
        Assert.StartsWith("https://", (await Document("https"))["servers"]![0]!["url"]!.GetValue<string>());
    [Fact]
    public async Task DeliveryContractDeclaresItsResponses()
    {
        var responses = (await Document())["paths"]!["/api/v1/deliveries"]!["post"]!["responses"]!.AsObject();
        Assert.Equal(["201", "400", "401", "403", "404", "409"], responses.Select(r => r.Key));
    }
    [Fact]
    public void EveryControllerEndpointDeclaresItsResponses()
    {
        var missing = typeof(Program).Assembly.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any() && m.GetCustomAttribute<RespondsAttribute>() is null)
            .Select(m => m.DeclaringType!.Name + "." + m.Name);
        Assert.Empty(missing);
    }
}
