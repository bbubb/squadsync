using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using SquadSync.Domain;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SquadSync.Api.Memberships;

public sealed class CreateMembershipRequestSchemaFilter : ISchemaFilter
{
    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type != typeof(CreateMembershipRequest) || schema is not OpenApiSchema request ||
            request.Properties?["teamRoles"] is not OpenApiSchema roles) return;

        roles.Description = "Supply distinct canonical role names. An empty array creates a membership with zero roles.";
        roles.UniqueItems = true;
        roles.Items = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            Enum = Enum.GetNames<TeamRole>().Select(name => (JsonNode)JsonValue.Create(name)!).ToList()
        };
    }
}
