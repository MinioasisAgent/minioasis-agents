using Minioasis.Application.Shared.Errors;
using Xunit;

namespace Minioasis.Application.Tests.Shared.Errors;

public sealed class ApplicationErrorDefinitionTests
{
    [Theory]
    [InlineData(ApplicationErrorCategory.Validation, true)]
    [InlineData(ApplicationErrorCategory.NotFound, true)]
    [InlineData(ApplicationErrorCategory.Conflict, true)]
    [InlineData(ApplicationErrorCategory.DependencyInvalidResponse, false)]
    [InlineData(ApplicationErrorCategory.DependencyUnavailable, false)]
    [InlineData(ApplicationErrorCategory.DependencyAuthenticationFailed, false)]
    [InlineData(ApplicationErrorCategory.Unexpected, false)]
    public void Only_errors_the_client_can_act_on_are_client_visible(ApplicationErrorCategory category, bool visible)
    {
        Assert.Equal(visible, new ApplicationErrorDefinition("x", category).IsClientVisible);
    }

    [Fact]
    public void The_categories_are_those_of_er_004_and_none_belongs_to_http_itself()
    {
        Assert.Equal(
            [
                nameof(ApplicationErrorCategory.Validation),
                nameof(ApplicationErrorCategory.NotFound),
                nameof(ApplicationErrorCategory.Conflict),
                nameof(ApplicationErrorCategory.DependencyInvalidResponse),
                nameof(ApplicationErrorCategory.DependencyUnavailable),
                nameof(ApplicationErrorCategory.DependencyAuthenticationFailed),
                nameof(ApplicationErrorCategory.Unexpected),
            ],
            Enum.GetNames<ApplicationErrorCategory>());
    }
}
