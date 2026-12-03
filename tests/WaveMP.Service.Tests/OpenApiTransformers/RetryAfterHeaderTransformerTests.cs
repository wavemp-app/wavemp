using AwesomeAssertions;
using Microsoft.OpenApi;
using WaveMP.Service.OpenApiTransformers;

namespace WaveMP.Service.Tests.OpenApiTransformers;

[TestFixture]
public class RetryAfterHeaderTransformerTests
{
    [Test]
    public void Describe_NamedResponse_DescribesAnOptionalHeaderInWholeSeconds()
    {
        OpenApiOperation operation = new()
        {
            Responses = new OpenApiResponses
            {
                ["200"] = new OpenApiResponse { Description = "Found." },
                ["503"] = new OpenApiResponse { Description = "Limited." },
            },
        };

        RetryAfterHeaderTransformer.Describe(operation, [new RetryAfterHeaderAttribute(503, "Seconds to wait.")]);

        IOpenApiHeader retryAfter = operation.Responses["503"].Headers!["Retry-After"];
        retryAfter.Required.Should().BeFalse();
        retryAfter.Description.Should().Be("Seconds to wait.");
        retryAfter.Schema!.Type.Should().Be(JsonSchemaType.Integer);
        retryAfter.Schema.Minimum.Should().Be("1");
        operation.Responses["200"].Headers.Should().BeNullOrEmpty();
    }

    [Test]
    public void Describe_ResponseTheOperationDoesNotHave_AddsNothing()
    {
        OpenApiOperation operation = new()
        {
            Responses = new OpenApiResponses { ["200"] = new OpenApiResponse { Description = "Found." } },
        };

        RetryAfterHeaderTransformer.Describe(operation, [new RetryAfterHeaderAttribute(429, "Seconds to wait.")]);

        operation.Responses.Should().ContainSingle();
        operation.Responses["200"].Headers.Should().BeNullOrEmpty();
    }

    [Test]
    public void Describe_WithoutResponses_DoesNothing()
    {
        OpenApiOperation operation = new();

        Action describe = () =>
            RetryAfterHeaderTransformer.Describe(operation, [new RetryAfterHeaderAttribute(503, "Seconds.")]);

        describe.Should().NotThrow();
    }
}
