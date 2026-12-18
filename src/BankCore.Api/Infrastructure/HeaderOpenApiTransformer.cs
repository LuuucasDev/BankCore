using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace BankCore.Api.Infrastructure;

/// <summary>Documents the multi-tenant and idempotency headers on every operation.</summary>
public sealed class HeaderOpenApiTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = RequestHeaders.TenantId,
            In = ParameterLocation.Header,
            Required = false,
            Description = "Tenant GUID (required by tenant-scoped endpoints).",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" },
        });
        if (context.Description.HttpMethod is "POST" or "PUT")
        {
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = RequestHeaders.IdempotencyKey,
                In = ParameterLocation.Header,
                Required = false,
                Description = "Idempotency key (min 8 chars) for operations that move money.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            });
        }
        return Task.CompletedTask;
    }
}
