using Minioasis.Application.Shared.Errors;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace Minioasis.Application.Tests.Shared.Errors;

public sealed class ApplicationErrorRegistryTests
{
    [Fact]
    public void Discover_collects_only_the_readonly_static_fields_of_marked_groups()
    {
        var registry = ApplicationErrorRegistry.Discover([typeof(MarkedGroup), typeof(UnmarkedGroup)]);

        Assert.Equal(
            ["marked.first", "marked.second"],
            registry.Definitions.Select(definition => definition!.Code).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_default_registry_holds_every_definition_the_application_declares_exactly_once()
    {
        const BindingFlags AnyStatic =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var declaringMembers = typeof(ApplicationErrorRegistry).Assembly
            .GetTypes()
            .Where(type => !type.IsDefined(typeof(CompilerGeneratedAttribute), false))
            .SelectMany(type => type.GetFields(AnyStatic)
                .Where(field => !field.IsDefined(typeof(CompilerGeneratedAttribute), false))
                .Where(field => field.FieldType == typeof(ApplicationErrorDefinition))
                .Cast<MemberInfo>()
                .Concat(type.GetProperties(AnyStatic)
                    .Where(property => property.PropertyType == typeof(ApplicationErrorDefinition))))
            .ToList();

        Assert.Empty(declaringMembers
            .Select(member => member.DeclaringType!)
            .Where(type => !type.IsDefined(typeof(ErrorDefinitionsAttribute), false))
            .Select(type => type.FullName)
            .Distinct());
        Assert.Empty(declaringMembers
            .Where(member => member is not FieldInfo { IsPublic: true, IsStatic: true, IsInitOnly: true })
            .Select(member => $"{member.DeclaringType!.FullName}.{member.Name}"));

        var declared = declaringMembers
            .Cast<FieldInfo>()
            .Select(field => (ApplicationErrorDefinition)field.GetValue(null)!)
            .ToList();

        Assert.NotEmpty(declared);
        Assert.Equal(declared.Count, ApplicationErrorRegistry.Default.Definitions.Count);
        Assert.All(declared, definition => Assert.Single(
            ApplicationErrorRegistry.Default.Definitions,
            registered => ReferenceEquals(registered, definition)));
    }

    [Fact]
    public void The_default_registry_holds_the_codes_and_categories_of_briefs_001_to_036()
    {
        var expected = new Dictionary<string, ApplicationErrorCategory>
        {
            ["access.keys_unavailable"] = ApplicationErrorCategory.DependencyUnavailable,
            ["covers.invalid_identifier"] = ApplicationErrorCategory.Validation,
            ["covers.invalid_photo"] = ApplicationErrorCategory.Validation,
            ["covers.invalid_request"] = ApplicationErrorCategory.Validation,
            ["covers.not_found"] = ApplicationErrorCategory.NotFound,
            ["covers.storage_authentication_failed"] = ApplicationErrorCategory.DependencyAuthenticationFailed,
            ["covers.storage_unavailable"] = ApplicationErrorCategory.DependencyUnavailable,
            ["fines.already_deferred"] = ApplicationErrorCategory.Conflict,
            ["fines.already_settled"] = ApplicationErrorCategory.Conflict,
            ["fines.not_deferred"] = ApplicationErrorCategory.Conflict,
            ["fines.amount_changed"] = ApplicationErrorCategory.Conflict,
            ["fines.charge_not_found"] = ApplicationErrorCategory.NotFound,
            ["fines.invalid_identifier"] = ApplicationErrorCategory.Validation,
            ["fines.invalid_page"] = ApplicationErrorCategory.Validation,
            ["fines.invalid_request"] = ApplicationErrorCategory.Validation,
            ["fines.nothing_owed"] = ApplicationErrorCategory.Conflict,
            ["fines.unapplied_credit"] = ApplicationErrorCategory.Conflict,
            ["history.invalid_date_range"] = ApplicationErrorCategory.Validation,
            ["history.invalid_page"] = ApplicationErrorCategory.Validation,
            ["history.invalid_request"] = ApplicationErrorCategory.Validation,
            ["items.invalid_identifier"] = ApplicationErrorCategory.Validation,
            ["items.not_found"] = ApplicationErrorCategory.NotFound,
            ["koha.authentication_failed"] = ApplicationErrorCategory.DependencyAuthenticationFailed,
            ["koha.invalid_response"] = ApplicationErrorCategory.DependencyInvalidResponse,
            ["koha.unavailable"] = ApplicationErrorCategory.DependencyUnavailable,
            ["loans.already_on_loan"] = ApplicationErrorCategory.Conflict,
            ["loans.invalid_barcode"] = ApplicationErrorCategory.Validation,
            ["loans.invalid_request"] = ApplicationErrorCategory.Validation,
            ["loans.item_not_found"] = ApplicationErrorCategory.NotFound,
            ["loans.patron_blocked"] = ApplicationErrorCategory.Conflict,
            ["loans.patron_expired"] = ApplicationErrorCategory.Conflict,
            ["loans.patron_owes"] = ApplicationErrorCategory.Conflict,
            ["loans.not_for_loan"] = ApplicationErrorCategory.Conflict,
            ["loans.on_loan_to_another"] = ApplicationErrorCategory.Conflict,
            ["loans.refused"] = ApplicationErrorCategory.Conflict,
            ["loans.reserved"] = ApplicationErrorCategory.Conflict,
            ["loans.too_many"] = ApplicationErrorCategory.Conflict,
            ["membership.changed"] = ApplicationErrorCategory.Conflict,
            ["membership.credit_exceeds_fee"] = ApplicationErrorCategory.Conflict,
            ["membership.expired"] = ApplicationErrorCategory.Conflict,
            ["membership.invalid_request"] = ApplicationErrorCategory.Validation,
            ["membership.not_an_upgrade"] = ApplicationErrorCategory.Conflict,
            ["membership.type_booked"] = ApplicationErrorCategory.Conflict,
            ["patrons.ic_already_registered"] = ApplicationErrorCategory.Conflict,
            ["patrons.loans_or_reservations"] = ApplicationErrorCategory.Conflict,
            ["patrons.owed_changed"] = ApplicationErrorCategory.Conflict,
            ["patrons.owes_deposit"] = ApplicationErrorCategory.Conflict,
            ["patrons.late_books_reach_deposit"] = ApplicationErrorCategory.Conflict,
            ["patrons.terminated"] = ApplicationErrorCategory.Conflict,
            ["patrons.invalid_address"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_chinese_name"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_email"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_first_name"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_gender"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_ic"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_identifier"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_last_name"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_patron_type"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_mobile"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_note"] = ApplicationErrorCategory.Validation,
            ["patrons.unusable_membership_length"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_request"] = ApplicationErrorCategory.Validation,
            ["patrons.not_found"] = ApplicationErrorCategory.NotFound,
            ["patrons.invalid_search"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_date_range"] = ApplicationErrorCategory.Validation,
            ["patrons.invalid_page"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_book_limit"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_enrolment_fee"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_fine_per_day"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_loan_days"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_membership_months"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_name"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_renewal_days"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_renewals"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_reservations"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_pickup_days"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_deposit"] = ApplicationErrorCategory.Validation,
            ["patron_types.invalid_request"] = ApplicationErrorCategory.Validation,
            ["patron_types.name_taken"] = ApplicationErrorCategory.Conflict,
            ["patron_types.not_found"] = ApplicationErrorCategory.NotFound,
            ["patron_types.fine_fixed"] = ApplicationErrorCategory.Conflict,
            ["portraits.invalid_identifier"] = ApplicationErrorCategory.Validation,
            ["portraits.invalid_photo"] = ApplicationErrorCategory.Validation,
            ["portraits.invalid_request"] = ApplicationErrorCategory.Validation,
            ["portraits.not_found"] = ApplicationErrorCategory.NotFound,
            ["portraits.storage_authentication_failed"] = ApplicationErrorCategory.DependencyAuthenticationFailed,
            ["portraits.storage_unavailable"] = ApplicationErrorCategory.DependencyUnavailable,
            ["renewals.book_not_found"] = ApplicationErrorCategory.NotFound,
            ["renewals.invalid_barcode"] = ApplicationErrorCategory.Validation,
            ["renewals.invalid_identifier"] = ApplicationErrorCategory.Validation,
            ["renewals.invalid_request"] = ApplicationErrorCategory.Validation,
            ["renewals.limit_reached"] = ApplicationErrorCategory.Conflict,
            ["renewals.not_on_loan"] = ApplicationErrorCategory.NotFound,
            ["renewals.overdue"] = ApplicationErrorCategory.Conflict,
            ["renewals.patron_blocked"] = ApplicationErrorCategory.Conflict,
            ["renewals.patron_expired"] = ApplicationErrorCategory.Conflict,
            ["renewals.patron_owes"] = ApplicationErrorCategory.Conflict,
            ["renewals.refused"] = ApplicationErrorCategory.Conflict,
            ["renewals.reserved"] = ApplicationErrorCategory.Conflict,
            ["renewals.too_soon"] = ApplicationErrorCategory.Conflict,
            ["reservations.invalid_identifier"] = ApplicationErrorCategory.Validation,
            ["reservations.invalid_request"] = ApplicationErrorCategory.Validation,
            ["reservations.invalid_page"] = ApplicationErrorCategory.Validation,
            ["reservations.title_not_found"] = ApplicationErrorCategory.NotFound,
            ["reservations.not_found"] = ApplicationErrorCategory.NotFound,
            ["reservations.patron_expired"] = ApplicationErrorCategory.Conflict,
            ["reservations.no_copies"] = ApplicationErrorCategory.Conflict,
            ["reservations.copy_on_shelf"] = ApplicationErrorCategory.Conflict,
            ["reservations.already_reserved"] = ApplicationErrorCategory.Conflict,
            ["reservations.limit_reached"] = ApplicationErrorCategory.Conflict,
            ["reservations.patron_owes"] = ApplicationErrorCategory.Conflict,
            ["reservations.patron_blocked"] = ApplicationErrorCategory.Conflict,
            ["reservations.refused"] = ApplicationErrorCategory.Conflict,
            ["reservations.ready_for_pickup"] = ApplicationErrorCategory.Conflict,
            ["catalogue_lists.invalid_request"] = ApplicationErrorCategory.Validation,
            ["catalogue_lists.invalid_search"] = ApplicationErrorCategory.Validation,
            ["catalogue_lists.invalid_page"] = ApplicationErrorCategory.Validation,
            ["catalogue_lists.invalid_name"] = ApplicationErrorCategory.Validation,
            ["catalogue_lists.name_in_use"] = ApplicationErrorCategory.Conflict,
            ["catalogue_lists.invalid_identifier"] = ApplicationErrorCategory.Validation,
            ["catalogue_lists.not_found"] = ApplicationErrorCategory.NotFound,
            ["catalogue_lists.in_use"] = ApplicationErrorCategory.Conflict,
            ["returns.book_not_found"] = ApplicationErrorCategory.NotFound,
            ["returns.invalid_barcode"] = ApplicationErrorCategory.Validation,
            ["returns.invalid_request"] = ApplicationErrorCategory.Validation,
            ["returns.invalid_page"] = ApplicationErrorCategory.Validation,
            ["returns.not_on_loan"] = ApplicationErrorCategory.Conflict,
            ["returns.refused"] = ApplicationErrorCategory.Conflict,
            ["returns.reservation_not_set_aside"] = ApplicationErrorCategory.Unexpected,
            ["system.unexpected"] = ApplicationErrorCategory.Unexpected,
            ["titles.barcode_in_use"] = ApplicationErrorCategory.Conflict,
            ["titles.copy_not_found"] = ApplicationErrorCategory.NotFound,
            ["titles.copy_not_removed"] = ApplicationErrorCategory.Conflict,
            ["titles.copy_on_loan"] = ApplicationErrorCategory.Conflict,
            ["titles.copy_reserved"] = ApplicationErrorCategory.Conflict,
            ["titles.has_copies"] = ApplicationErrorCategory.Conflict,
            ["titles.invalid_author"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_barcode"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_binding"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_class_mark"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_copy_identifier"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_identifier"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_isbn"] = ApplicationErrorCategory.Validation,
            ["titles.isbn_required"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_series"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_tag"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_language"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_material_type"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_page"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_publisher"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_request"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_search"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_date_range"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_shelf_mark"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_source"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_price"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_subject"] = ApplicationErrorCategory.Validation,
            ["titles.invalid_title"] = ApplicationErrorCategory.Validation,
            ["titles.not_found"] = ApplicationErrorCategory.NotFound,
        };

        Assert.Equal(
            expected.OrderBy(pair => pair.Key, StringComparer.Ordinal),
            ApplicationErrorRegistry.Default.Definitions
                .Select(definition => KeyValuePair.Create(definition!.Code, definition.Category))
                .OrderBy(pair => pair.Key, StringComparer.Ordinal));
    }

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

    [ErrorDefinitions]
    private static class MarkedGroup
    {
        public static readonly ApplicationErrorDefinition First =
            new("marked.first", ApplicationErrorCategory.Validation);

        public static readonly ApplicationErrorDefinition Second =
            new("marked.second", ApplicationErrorCategory.Unexpected);

        public static ApplicationErrorDefinition NotReadonly =
            new("marked.not_readonly", ApplicationErrorCategory.Validation);

        public static ApplicationErrorDefinition Property
        {
            get;
        } = new("marked.property", ApplicationErrorCategory.Validation);
    }

    private static class UnmarkedGroup
    {
        public static readonly ApplicationErrorDefinition Unmarked =
            new("unmarked.field", ApplicationErrorCategory.Validation);
    }
}
