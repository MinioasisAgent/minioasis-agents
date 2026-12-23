using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.Models;

/// <summary>
/// The fields of an edit, <c>PatronUpdate</c> (brief 028, part 3): those of an add without the patron type, checked
/// by the same rules, which <see cref="NewPatronTests"/> covers field by field.
/// </summary>
public sealed class PatronDetailsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("AAAAAAAAAAA")]
    public void Ignores_the_patron_type_whatever_it_holds(string? value)
    {
        Assert.True(PatronDetails.TryCreate(
            PatronRequests.With(nameof(AddPatronRequest.PatronTypeId), value),
            out var details,
            out _));
        Assert.Equal("Mei Ling", details.FirstName);
        Assert.Equal("900101011234", details.IdNumber);
    }

    [Fact]
    public void Checks_the_gender_right_after_the_chinese_name()
    {
        var request = PatronRequests.Valid() with
        {
            PatronTypeId = new string('A', 11),
            Gender = "x",
        };

        Assert.False(PatronDetails.TryCreate(request, out _, out var error));
        Assert.Same(PatronErrorDefinitions.InvalidGender, error);
    }
}
