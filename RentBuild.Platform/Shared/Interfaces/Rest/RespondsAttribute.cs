using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.OpenApi;
namespace RentBuild.Platform.Shared.Interfaces.Rest;

/// <summary>Declares the HTTP status codes an endpoint returns, for the OpenAPI document.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RespondsAttribute(params int[] statusCodes) : Attribute
{
    public int[] StatusCodes { get; } = statusCodes;
}
/// <summary>Writes the declared codes and adds 401 to endpoints that require a session.</summary>
public sealed class ResponsesTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<RespondsAttribute>().LastOrDefault() is not { } declared)
            return Task.CompletedTask;
        IEnumerable<int> codes = declared.StatusCodes;
        if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
            codes = codes.Append(401);
        operation.Responses = [];
        foreach (var code in codes.Distinct().Order())
            operation.Responses[code.ToString()] = new OpenApiResponse { Description = ReasonPhrases.GetReasonPhrase(code) };
        return Task.CompletedTask;
    }
}
