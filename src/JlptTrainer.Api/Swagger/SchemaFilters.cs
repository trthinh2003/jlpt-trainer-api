using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace JlptTrainer.Api.Swagger;

// FE sinh kiểu TypeScript từ Swagger, nên cần thêm tên của từng giá trị enum và phần tử null trong mảng.
public sealed class SchemaDetailsFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type.IsEnum && schema.Enum.Count > 0)
        {
            var names = new OpenApiArray();
            names.AddRange(Enum.GetNames(context.Type).Select(name => new OpenApiString(name)));
            schema.Extensions["x-enum-varnames"] = names;
        }

        if (context.Type.GetElementType() is { } item && Nullable.GetUnderlyingType(item) is not null)
            schema.Items.Nullable = true;
    }
}

// API luôn trả đủ mọi trường, kể cả khi giá trị là null. Trong request, trường nhận null có thể bỏ qua.
public sealed class RequiredPropertiesFilter : IDocumentFilter
{
    public void Apply(OpenApiDocument document, DocumentFilterContext context)
    {
        var requests = document.Paths.Values
            .SelectMany(path => path.Operations.Values)
            .SelectMany(operation => operation.RequestBody?.Content.Values ?? [])
            .SelectMany(content => content.Schema.AllOf.Prepend(content.Schema))
            .Select(schema => schema.Reference?.Id)
            .ToHashSet();

        foreach (var (name, schema) in document.Components.Schemas)
            foreach (var (property, value) in schema.Properties)
                if (!value.Nullable || !requests.Contains(name)) schema.Required.Add(property);
    }
}
