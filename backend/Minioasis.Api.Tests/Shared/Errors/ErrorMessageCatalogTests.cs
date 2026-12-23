using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Shared.Errors;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace Minioasis.Api.Tests.Shared.Errors;

public sealed class ErrorMessageCatalogTests
{
    /// <summary>
    /// The one check of ER-011: every error code is defined once, every client-visible error has a message with a
    /// title and a detail, and the file holds no message for an unknown code or for a server failure, which is masked.
    /// </summary>
    [Fact]
    public void The_message_file_holds_one_complete_message_for_each_client_visible_error_and_no_other()
    {
        var applicationErrors = DeclaredIn<ApplicationErrorDefinition>(typeof(ApplicationErrorDefinition).Assembly.GetTypes());
        var httpErrors = DeclaredIn<HttpErrorDefinition>([typeof(HttpErrorDefinitions)]);
        var codes = applicationErrors.Select(error => error.Code).Concat(httpErrors.Select(error => error.Code)).ToList();
        var clientVisible = applicationErrors.Where(error => error.IsClientVisible).Select(error => error.Code)
            .Concat(httpErrors.Select(error => error.Code));

        var messages = ErrorMessageCatalog.LoadEmbedded().Messages;

        Assert.Empty(codes.GroupBy(code => code).Where(group => group.Count() > 1).Select(group => group.Key));
        Assert.Equal(clientVisible.Order(StringComparer.Ordinal), messages.Keys.Order(StringComparer.Ordinal));
        Assert.Empty(messages
            .Where(message => string.IsNullOrWhiteSpace(message.Value.Title) || string.IsNullOrWhiteSpace(message.Value.Detail))
            .Select(message => message.Key));
    }

    [Fact]
    public void The_shipped_message_file_holds_the_messages_of_briefs_001_and_002()
    {
        var catalog = ErrorMessageCatalog.LoadEmbedded();

        Assert.Equal(
            ("Invalid item identifier", "The item identifier must be a valid positive identifier."),
            TextOf(catalog.Get("items.invalid_identifier")));
        Assert.Equal(("Item not found", "No item was found with identifier {id}."), TextOf(catalog.Get("items.not_found")));
        Assert.Equal(("Not found", "The requested resource does not exist."), TextOf(catalog.Get("not_found")));
        Assert.Equal(
            ("Method not allowed", "This resource does not support the request method."),
            TextOf(catalog.Get("method_not_allowed")));
        Assert.Equal(("Sign-in required", "Your sign-in could not be confirmed."), TextOf(catalog.Get("unauthenticated")));
        Assert.Equal(("Access denied", "This account may not use Minioasis."), TextOf(catalog.Get("access_denied")));
        Assert.Equal(
            ("Request refused", "This request did not come from Minioasis."),
            TextOf(catalog.Get("request_refused")));
        Assert.Equal(
            ("Invalid request", "The request is not in the form that Minioasis expects."),
            TextOf(catalog.Get("invalid_request")));
    }

    /// <summary>The titles and details of brief 003, part 3, as brief 028, part 3, changes them, word for word.</summary>
    public static TheoryData<string, string, string> PatronMessages => new()
    {
        { "patrons.invalid_first_name", "Invalid first name", "The first name must have from 1 to 255 characters." },
        { "patrons.invalid_last_name", "Invalid last name", "The last name must have from 1 to 255 characters." },
        { "patrons.invalid_chinese_name", "Invalid Chinese name", "The Chinese name must have at most 255 characters." },
        { "patrons.invalid_patron_type", "Invalid patron type", "Choose a patron type from the list." },
        { "patrons.unusable_membership_length", "No usable membership length", "This patron type has no usable membership length. Tell the maintainer." },
        { "patrons.invalid_gender", "Invalid gender", "Choose Male or Female." },
        { "patrons.invalid_id_number", "Invalid ID", "The ID must have from 1 to 32 letters and digits." },
        { "patrons.invalid_mobile", "Invalid mobile number", "The mobile number must have from 1 to 32 characters." },
        { "patrons.invalid_email", "Invalid email", "The email must be a valid email address." },
        { "patrons.invalid_address", "Invalid address", "Each part of the address must have at most 255 characters, and the postcode at most 32." },
        { "patrons.invalid_note", "Invalid note", "The note must have at most 1000 characters and must not contain < or >." },
        { "patrons.id_number_already_registered", "ID already registered", "Another patron already has this ID." },
        { "patrons.invalid_identifier", "Invalid patron identifier", "The patron identifier must be a valid positive identifier." },
        { "patrons.not_found", "Patron not found", "No patron was found with identifier {id}." },
    };

    [Theory]
    [MemberData(nameof(PatronMessages))]
    public void The_shipped_message_file_holds_each_message_of_brief_003(string code, string title, string detail)
    {
        var catalog = ErrorMessageCatalog.LoadEmbedded();

        Assert.Equal((title, detail), TextOf(catalog.Get(code)));
    }

    /// <summary>The titles and details of brief 004, part 3, as brief 028, part 3, changes them, word for word.</summary>
    public static TheoryData<string, string, string> PatronTypeMessages => new()
    {
        { "patron_types.invalid_name", "Invalid name", "The name must have from 1 to 50 characters." },
        { "patron_types.invalid_book_limit", "Invalid book limit", "The book limit must be a whole number from 0 to 99." },
        { "patron_types.invalid_enrolment_fee", "Invalid enrolment fee", "The enrolment fee must be an amount from 0 to 9999.99, with at most two decimal places." },
        { "patron_types.invalid_membership_months", "Invalid membership length", "The membership length must be 1 month or 1 year." },
        { "patron_types.invalid_loan_days", "Invalid loan days", "The loan days must be a whole number from 0 to 365." },
        { "patron_types.invalid_renewals", "Invalid renewals", "The renewals must be a whole number from 0 to 99." },
        { "patron_types.invalid_renewal_days", "Invalid renewal days", "The renewal days must be a whole number from 0 to 365." },
        { "patron_types.invalid_fine_per_day", "Invalid fine per day", "The fine per day must be an amount from 0 to 999.99, with at most two decimal places." },
        { "patron_types.name_taken", "Name already used", "Another patron type already has this name." },
        { "patron_types.fine_fixed", "Fine per day cannot be changed", "The fine per day of a patron type cannot be changed once it is set." },
        { "patron_types.not_found", "Patron type not found", "No patron type was found with this identifier." },
    };

    [Theory]
    [MemberData(nameof(PatronTypeMessages))]
    public void The_shipped_message_file_holds_each_message_of_brief_004(string code, string title, string detail)
    {
        var catalog = ErrorMessageCatalog.LoadEmbedded();

        Assert.Equal((title, detail), TextOf(catalog.Get(code)));
    }


    /// <summary>The titles and details of brief 007, part 3, as brief 046, part 2, changes them, word for word.</summary>
    public static TheoryData<string, string, string> LoanMessages => new()
    {
        { "loans.invalid_barcode", "Invalid barcode", "Scan or type a barcode of 1 to 32 characters." },
        { "loans.item_not_found", "Book not found", "No book has the barcode {barcode}." },
        { "loans.already_on_loan", "Already on loan", "This book is already on loan to this patron." },
        { "loans.patron_expired", "Membership expired", "This patron's membership has expired, so the patron cannot check out books." },
        { "loans.patron_blocked", "Patron cannot check out", "This patron cannot check out books now, for example because of overdue books or a restriction." },
        { "loans.patron_owes", "Patron owes money", "This patron owes more than the library allows for checking out books." },
        { "loans.too_many", "Book limit reached", "This patron already has as many books as the patron type allows." },
        { "loans.on_loan_to_another", "On loan to another patron", "This book is on loan to another patron. Check it in first." },
        { "loans.reserved", "Reserved", "This book is reserved for another patron." },
        { "loans.not_for_loan", "Not for loan", "This book cannot be checked out, because it is marked as not for loan, withdrawn, or lost." },
        { "loans.refused", "Loan refused", "This loan is not allowed ({reasons}). Tell the maintainer." },
    };

    [Theory]
    [MemberData(nameof(LoanMessages))]
    public void The_shipped_message_file_holds_each_message_of_brief_007(string code, string title, string detail)
    {
        var catalog = ErrorMessageCatalog.LoadEmbedded();

        var message = catalog.Get(code);
        Assert.Equal((title, detail), (message.Title, message.Detail));
    }

    [Fact]
    public void Rule_007_6_the_shipped_message_file_holds_no_reason_given_for_a_refusal_without_reasons()
    {
        var catalog = ErrorMessageCatalog.LoadEmbedded();

        Assert.Equal(new Dictionary<string, string> { ["reasons"] = "no reason given" }, catalog.Get("loans.refused").Placeholders);
    }

    /// <summary>The titles and details of brief 008, part 3, as brief 046, part 2, changes them, word for word.</summary>
    public static TheoryData<string, string, string> ReturnMessages => new()
    {
        { "returns.invalid_barcode", "Invalid barcode", "The barcode must have from 1 to 32 characters." },
        { "returns.book_not_found", "Book not found", "No book has the barcode {barcode}." },
        { "returns.not_on_loan", "Not on loan", "The book with barcode {barcode} is not on loan." },
        { "returns.withdrawn", "Copy withdrawn", "The copy with barcode {barcode} is withdrawn. On the title's page, choose Put back under Action first, then check it in if it is on loan." },
        { "returns.refused", "Check-in refused", "The book with barcode {barcode} was not checked in. Tell the maintainer." },
    };

    [Theory]
    [MemberData(nameof(ReturnMessages))]
    public void The_shipped_message_file_holds_each_message_of_brief_008(string code, string title, string detail)
    {
        var catalog = ErrorMessageCatalog.LoadEmbedded();

        var message = catalog.Get(code);
        Assert.Equal((title, detail), (message.Title, message.Detail));
    }

    /// <summary>The titles and details of brief 026, part 3, word for word.</summary>
    public static TheoryData<string, string, string> CatalogueListMessages => new()
    {
        { "catalogue_lists.invalid_search", "Invalid search", "Type at most 100 characters." },
        { "catalogue_lists.invalid_page", "Invalid page", "The page must be at least 1, and the page size from 1 to 100." },
        { "catalogue_lists.invalid_name", "Invalid name", "The name must have from 1 to 255 characters." },
        { "catalogue_lists.name_in_use", "Name already in the list", "{name} is already in the list." },
        { "catalogue_lists.invalid_identifier", "Invalid identifier", "The identifier must be a valid positive identifier." },
        { "catalogue_lists.not_found", "Entry not found", "This entry was already removed." },
    };

    [Theory]
    [MemberData(nameof(CatalogueListMessages))]
    public void The_shipped_message_file_holds_each_message_of_brief_026(string code, string title, string detail)
    {
        var catalog = ErrorMessageCatalog.LoadEmbedded();

        var message = catalog.Get(code);
        Assert.Equal((title, detail), (message.Title, message.Detail));
    }

    /// <summary>
    /// The titles and details of briefs 013 and 014, part 3, word for word, with the changes of brief 026, part 3, and
    /// brief 046, part 2.
    /// </summary>
    public static TheoryData<string, string, string> TitleMessages => new()
    {
        { "titles.invalid_title", "Invalid title", "The title must have from 1 to 255 characters." },
        { "titles.invalid_material_type", "Invalid material type", "Choose a material type from the list." },
        { "titles.invalid_isbn", "Invalid ISBN", "The ISBN must have 13 digits, or 10 characters of which the last may be X." },
        { "titles.invalid_issn", "Invalid ISSN", "Type the ISSN as 8 digits, such as 0376-4583. The last may be X." },
        { "titles.invalid_class_mark", "Invalid class mark", "The class mark must be three digits, optionally followed by a point and up to 8 digits." },
        { "titles.invalid_author", "Invalid author", "The author must have at most 255 characters." },
        { "titles.invalid_publisher", "Invalid publisher", "Choose a publisher from the list." },
        { "titles.invalid_subject", "Invalid subject", "The subject must have at most 255 characters." },
        { "titles.invalid_language", "Invalid language", "Choose a language from the list." },
        { "titles.invalid_binding", "Invalid binding", "Choose a binding from the list." },
        { "titles.invalid_barcode", "Invalid barcode", "The barcode must have from 1 to 32 characters." },
        { "titles.invalid_shelf_mark", "Invalid shelf mark", "The shelf mark must have at most 255 characters." },
        { "titles.invalid_source", "Invalid source", "Choose a source from the list." },
        { "titles.invalid_identifier", "Invalid title identifier", "The title identifier must be a valid positive identifier." },
        { "titles.not_found", "Title not found", "No title was found with identifier {id}." },
        { "titles.barcode_in_use", "Barcode already in use", "Another copy already has the barcode {barcode}." },
        { "titles.invalid_copy_identifier", "Invalid copy identifier", "The copy identifier must be a valid positive identifier." },
        { "titles.copy_not_found", "Copy not found", "No copy was found with identifier {copyId}." },
        { "titles.has_copies", "Title has copies", "Remove its copies first." },
        { "titles.copy_set_aside", "Copy reserved", "This copy is reserved for a patron. Withdraw it after the reservation is collected or cancelled." },
        { "titles.copy_on_loan", "Copy on loan", "This copy is on loan. Check it in first." },
        { "titles.copy_reserved", "Copy reserved", "This copy has a reservation. Remove it after the reservation is collected or cancelled." },
        { "titles.copy_not_removed", "Copy not removed", "This copy could not be removed. Tell the maintainer." },
    };

    [Theory]
    [MemberData(nameof(TitleMessages))]
    public void The_shipped_message_file_holds_each_message_of_briefs_013_and_014(string code, string title, string detail)
    {
        var catalog = ErrorMessageCatalog.LoadEmbedded();

        var message = catalog.Get(code);
        Assert.Equal((title, detail), (message.Title, message.Detail));
    }

    /// <summary>The new details of brief 035, step 2, as brief 046, part 2, changes them, word for word.</summary>
    public static TheoryData<string, string> StaffWordingMessages => new()
    {
        { "patrons.unusable_membership_length", "This patron type has no usable membership length. Tell the maintainer." },
        { "loans.patron_blocked", "This patron cannot check out books now, for example because of overdue books or a restriction." },
        { "loans.patron_owes", "This patron owes more than the library allows for checking out books." },
        { "loans.not_for_loan", "This book cannot be checked out, because it is marked as not for loan, withdrawn, or lost." },
        { "loans.refused", "This loan is not allowed ({reasons}). Tell the maintainer." },
        { "renewals.patron_blocked", "This patron cannot renew now because of a restriction." },
        { "renewals.patron_owes", "This patron owes more than the library allows for renewing." },
        { "renewals.too_soon", "This book cannot be renewed yet." },
        { "renewals.refused", "This renewal is not allowed ({reason}). Tell the maintainer." },
        { "returns.refused", "The book with barcode {barcode} was not checked in. Tell the maintainer." },
        { "titles.copy_reserved", "This copy has a reservation. Remove it after the reservation is collected or cancelled." },
        { "titles.copy_not_removed", "This copy could not be removed. Tell the maintainer." },
        { "fines.unapplied_credit", "This patron has {amount} of credit that has not been set against the charges. Tell the maintainer." },
        { "reservations.patron_owes", "This patron owes more than the library allows for reserving." },
        { "reservations.patron_blocked", "This patron cannot reserve now because of a restriction." },
        { "reservations.refused", "This reservation is not allowed ({reason}). Tell the maintainer." },
        { "reservations.ready_for_pickup", "This book is waiting for the patron. The reservation ends after its last day." },
    };

    [Theory]
    [MemberData(nameof(StaffWordingMessages))]
    public void Step_035_2_the_shipped_message_file_holds_each_new_detail(string code, string detail)
    {
        var catalog = ErrorMessageCatalog.LoadEmbedded();

        Assert.Equal(detail, catalog.Get(code).Detail);
    }

    [Fact]
    public void Rule_035_3_no_title_or_detail_in_the_shipped_message_file_names_koha()
    {
        var naming = ErrorMessageCatalog.LoadEmbedded().Messages
            .SelectMany(entry => new[] { entry.Value.Title, entry.Value.Detail }.Select(text => (Name: entry.Key, Text: text)))
            .Where(message => message.Text.Contains("Koha", StringComparison.OrdinalIgnoreCase))
            .Select(message => $"{message.Name}: {message.Text}");

        Assert.Empty(naming);
    }

    /// <summary>
    /// Brief 046, rule 1. The pattern takes each word at the start of a word, so it also catches every form, such as
    /// "Returned", "returns", "lending", "lent", "borrowing", and "borrower".
    /// </summary>
    [Fact]
    public void Rule_046_1_no_title_or_detail_in_the_shipped_message_file_says_return_lend_lent_or_borrow()
    {
        var oldWord = new Regex(@"\b(return|lend|lent|borrow)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        var naming = ErrorMessageCatalog.LoadEmbedded().Messages
            .SelectMany(entry => new[] { entry.Value.Title, entry.Value.Detail }.Select(text => (Name: entry.Key, Text: text)))
            .Where(message => oldWord.IsMatch(message.Text))
            .Select(message => $"{message.Name}: {message.Text}");

        Assert.Empty(naming);
    }

    [Theory]
    [InlineData("patrons.invalid_date_range")]
    [InlineData("titles.invalid_date_range")]
    public void The_shipped_message_file_holds_the_message_of_each_date_range_code_of_brief_025(string code)
    {
        var catalog = ErrorMessageCatalog.LoadEmbedded();

        Assert.Equal(("Invalid search", "The first date must not be after the second."), TextOf(catalog.Get(code)));
    }

    private static (string Title, string Detail) TextOf(ErrorMessage message) => (message.Title, message.Detail);

    private static List<T> DeclaredIn<T>(IEnumerable<Type> types) =>
        types.SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(field => field.FieldType == typeof(T))
            .Select(field => (T)field.GetValue(null)!)
            .ToList();
}
