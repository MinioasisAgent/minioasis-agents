using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Shared.Errors;
using System.Text.Json;
using Xunit;

namespace Minioasis.Api.Tests.Shared.Errors;

public sealed class ErrorMessageCatalogTests
{
    private static readonly ApplicationErrorDefinition Visible = new("things.not_found", ApplicationErrorCategory.NotFound);
    private static readonly ApplicationErrorDefinition Internal = new("things.down", ApplicationErrorCategory.DependencyUnavailable);
    private static readonly ApplicationErrorDefinition Conflicting = new("things.taken", ApplicationErrorCategory.Conflict);
    private static readonly HttpErrorDefinition Teapot = new("teapot", 418);

    private const string ValidJson = """
        {
          "things.not_found": { "title": "Thing not found", "detail": "No thing {id}." },
          "teapot": { "title": "Teapot", "detail": "I am a teapot." }
        }
        """;

    /// <summary>The messages of the errors of HTTP alone, for a registry that defines nothing.</summary>
    private const string TeapotOnlyJson = """{ "teapot": { "title": "Teapot", "detail": "I am a teapot." } }""";

    [Fact]
    public void Loads_the_messages_of_a_consistent_registry_errors_of_http_and_file()
    {
        var catalog = ErrorMessageCatalog.Load(Registry(Visible, Internal), [Teapot], ValidJson);

        Assert.Equal(new ErrorMessage("Thing not found", "No thing {id}."), catalog.Get("things.not_found"));
        Assert.Equal(new ErrorMessage("Teapot", "I am a teapot."), catalog.Get("teapot"));
    }

    [Fact]
    public void The_shipped_message_file_matches_the_default_registry_and_the_errors_of_http()
    {
        var catalog = ErrorMessageCatalog.Load(
            ApplicationErrorRegistry.Default,
            HttpErrorDefinitions.All,
            ErrorMessageCatalog.ReadEmbeddedMessages());

        Assert.Equal(
            new ErrorMessage("Invalid item identifier", "The item identifier must be a valid positive identifier."),
            catalog.Get("items.invalid_identifier"));
        Assert.Equal(new ErrorMessage("Item not found", "No item was found with identifier {id}."), catalog.Get("items.not_found"));
        Assert.Equal(new ErrorMessage("Not found", "The requested resource does not exist."), catalog.Get("not_found"));
        Assert.Equal(
            new ErrorMessage("Method not allowed", "This resource does not support the request method."),
            catalog.Get("method_not_allowed"));
        Assert.Equal(new ErrorMessage("Sign-in required", "Your sign-in could not be confirmed."), catalog.Get("unauthenticated"));
        Assert.Equal(new ErrorMessage("Access denied", "This account may not use Minioasis."), catalog.Get("access_denied"));
        Assert.Equal(
            new ErrorMessage("Request refused", "This request did not come from Minioasis."),
            catalog.Get("request_refused"));
    }

    /// <summary>The titles and details of brief 003, part 3, as brief 028, part 3, changes them, word for word.</summary>
    public static TheoryData<string, string, string> PatronMessages => new()
    {
        { "patrons.invalid_request", "Invalid request", "The request must be a JSON object." },
        { "patrons.invalid_first_name", "Invalid first name", "The first name must have from 1 to 255 characters." },
        { "patrons.invalid_last_name", "Invalid last name", "The last name must have from 1 to 255 characters." },
        { "patrons.invalid_chinese_name", "Invalid Chinese name", "The Chinese name must have at most 255 characters." },
        { "patrons.invalid_patron_type", "Invalid patron type", "Choose a patron type from the list." },
        { "patrons.unusable_membership_length", "No usable membership length", "This patron type has no usable membership length. Tell the maintainer." },
        { "patrons.invalid_gender", "Invalid gender", "Choose Male or Female." },
        { "patrons.invalid_ic", "Invalid IC", "The IC must have from 1 to 32 letters and digits." },
        { "patrons.invalid_mobile", "Invalid mobile number", "The mobile number must have from 1 to 32 characters." },
        { "patrons.invalid_email", "Invalid email", "The email must be a valid email address." },
        { "patrons.invalid_address", "Invalid address", "Each part of the address must have at most 255 characters, and the postcode at most 32." },
        { "patrons.invalid_note", "Invalid note", "The note must have at most 1000 characters and must not contain < or >." },
        { "patrons.ic_already_registered", "IC already registered", "Another patron already has this IC." },
        { "patrons.invalid_identifier", "Invalid patron identifier", "The patron identifier must be a valid positive identifier." },
        { "patrons.not_found", "Patron not found", "No patron was found with identifier {id}." },
    };

    [Theory]
    [MemberData(nameof(PatronMessages))]
    public void The_shipped_message_file_holds_each_message_of_brief_003(string code, string title, string detail)
    {
        var catalog = ErrorMessageCatalog.Load(
            ApplicationErrorRegistry.Default,
            HttpErrorDefinitions.All,
            ErrorMessageCatalog.ReadEmbeddedMessages());

        Assert.Equal(new ErrorMessage(title, detail), catalog.Get(code));
    }

    /// <summary>The titles and details of brief 004, part 3, as brief 028, part 3, changes them, word for word.</summary>
    public static TheoryData<string, string, string> PatronTypeMessages => new()
    {
        { "patron_types.invalid_request", "Invalid request", "The request must be a JSON object." },
        { "patron_types.invalid_name", "Invalid name", "The name must have from 1 to 50 characters." },
        { "patron_types.invalid_book_limit", "Invalid book limit", "The book limit must be a whole number from 1 to 99." },
        { "patron_types.invalid_enrolment_fee", "Invalid enrolment fee", "The enrolment fee must be an amount from 0 to 9999.99, with at most two decimal places." },
        { "patron_types.invalid_membership_months", "Invalid membership length", "The membership length must be 1 month or 1 year." },
        { "patron_types.invalid_loan_days", "Invalid loan days", "The loan days must be a whole number from 1 to 365." },
        { "patron_types.invalid_renewals", "Invalid renewals", "The renewals must be a whole number from 0 to 99." },
        { "patron_types.invalid_renewal_days", "Invalid renewal days", "The renewal days must be a whole number from 1 to 365." },
        { "patron_types.invalid_fine_per_day", "Invalid fine per day", "The fine per day must be an amount from 0 to 999.99, with at most two decimal places." },
        { "patron_types.name_taken", "Name already used", "Another patron type already has this name." },
        { "patron_types.fine_fixed", "Fine per day cannot be changed", "The fine per day of a patron type cannot be changed once it is set." },
        { "patron_types.not_found", "Patron type not found", "No patron type was found with this identifier." },
    };

    [Theory]
    [MemberData(nameof(PatronTypeMessages))]
    public void The_shipped_message_file_holds_each_message_of_brief_004(string code, string title, string detail)
    {
        var catalog = ErrorMessageCatalog.Load(
            ApplicationErrorRegistry.Default,
            HttpErrorDefinitions.All,
            ErrorMessageCatalog.ReadEmbeddedMessages());

        Assert.Equal(new ErrorMessage(title, detail), catalog.Get(code));
    }

    /// <summary>
    /// Each case breaks one check and names the problem that check reports, so that a case cannot pass on a problem
    /// that another check reports first.
    /// </summary>
    public static TheoryData<string, ApplicationErrorDefinition?[], string> InconsistentRegistries => new()
    {
        { "empty registry", [], "The registry is empty." },
        { "null definition", [Visible, null], "The registry holds a null definition." },
        {
            "blank code",
            [Visible, new ApplicationErrorDefinition(" ", ApplicationErrorCategory.DependencyUnavailable)],
            "The registry holds a definition with a blank code."
        },
        {
            "empty code",
            [Visible, new ApplicationErrorDefinition("", ApplicationErrorCategory.DependencyUnavailable)],
            "The registry holds a definition with a blank code."
        },
        {
            "duplicate code",
            [Visible, Internal, new ApplicationErrorDefinition("things.down", ApplicationErrorCategory.Unexpected)],
            "The code things.down is defined more than once."
        },
        {
            "invalid category",
            [Visible, new ApplicationErrorDefinition("things.odd", (ApplicationErrorCategory)99)],
            "The definition things.odd has an invalid category."
        },
        {
            "zero category",
            [Visible, new ApplicationErrorDefinition("things.odd", default)],
            "The definition things.odd has an invalid category."
        },
    };

    [Theory]
    [MemberData(nameof(InconsistentRegistries))]
    public void Refuses_an_inconsistent_registry(string name, ApplicationErrorDefinition?[] definitions, string problem)
    {
        var json = definitions.Length == 0 ? TeapotOnlyJson : ValidJson;

        var exception = Assert.Throws<InvalidOperationException>(
            () => ErrorMessageCatalog.Load(Registry(definitions), [Teapot], json));
        Assert.True(exception.Message.Contains(problem, StringComparison.Ordinal), $"{name}: {exception.Message}");
    }

    /// <summary>Keyed by case name, because a test method cannot take Api's internal type as a parameter.</summary>
    private static readonly Dictionary<string, (HttpErrorDefinition?[] Errors, string Problem)> BadErrorsOfHttp =
        new()
        {
            ["null definition"] = ([Teapot, null], "The errors of HTTP itself hold a null definition."),
            ["blank code"] = ([Teapot, new HttpErrorDefinition(" ", 404)], HttpBlankCode),
            ["empty code"] = ([Teapot, new HttpErrorDefinition("", 404)], HttpBlankCode),
            ["duplicate code"] =
                ([Teapot, new HttpErrorDefinition("teapot", 404)], Duplicate("teapot")),
            ["code of an Application definition"] =
                ([Teapot, new HttpErrorDefinition("things.not_found", 404)], Duplicate("things.not_found")),
            ["server status"] = ([Teapot with { Status = 503 }], NotAClientError(503)),
            ["success status"] = ([Teapot with { Status = 200 }], NotAClientError(200)),
            ["status below 400"] = ([Teapot with { Status = 399 }], NotAClientError(399)),
            ["status above 499"] = ([Teapot with { Status = 500 }], NotAClientError(500)),
            ["without a message"] =
                ([Teapot, new HttpErrorDefinition("gone", 410)], "The client-visible error gone has no message."),
        };

    public static TheoryData<string> InconsistentErrorsOfHttpCases => [.. BadErrorsOfHttp.Keys];

    [Theory]
    [MemberData(nameof(InconsistentErrorsOfHttpCases))]
    public void Refuses_an_inconsistent_error_of_http(string name)
    {
        var (errors, problem) = BadErrorsOfHttp[name];

        var exception = Assert.Throws<InvalidOperationException>(
            () => ErrorMessageCatalog.Load(Registry(Visible, Internal), errors, ValidJson));
        Assert.True(exception.Message.Contains(problem, StringComparison.Ordinal), $"{name}: {exception.Message}");
    }

    /// <summary>
    /// A case that breaks one message keeps a valid <c>things.not_found</c> and puts the bad entry under a second key,
    /// so that the required message is never missing and the case's own check is the one that reports.
    /// </summary>
    public static TheoryData<string, string, string> InconsistentMessageFiles => new()
    {
        {
            "client-visible definition without a message",
            "{}",
            "The client-visible error things.not_found has no message."
        },
        {
            "message for an internal error",
            WithSecondMessage(ValidMessage, key: "things.down"),
            "The message things.down belongs to a server failure, which is never shown to a client."
        },
        {
            "unknown message",
            WithSecondMessage(ValidMessage, key: "things.unknown"),
            "The message things.unknown belongs to no defined error."
        },
        {
            "duplicate message",
            WithSecondMessage(ValidMessage, key: "things.not_found"),
            "The message things.not_found appears more than once."
        },
        { "null message", WithSecondMessage("null"), "The message things.other is null." },
        { "malformed file", $$"""{ "things.not_found": {{ValidMessage}}""", "The message file is not valid JSON." },
        { "empty file", "", "The message file is not valid JSON." },
        { "file that is not an object", $"[ {ValidMessage} ]", "The message file is not a JSON object." },
        { "message that is not an object", WithSecondMessage("\"Thing not found\""), Malformed },
        { "message that is an array", WithSecondMessage("""[ "T", "D" ]"""), Malformed },
        { "message with an unknown field", WithSecondMessage("""{ "title": "T", "detail": "D", "x": 1 }"""), Malformed },
        { "title that is not a string", WithSecondMessage("""{ "title": 1, "detail": "D" }"""), Incomplete },
        { "detail that is not a string", WithSecondMessage("""{ "title": "T", "detail": ["D"] }"""), Incomplete },
        { "missing title", WithSecondMessage("""{ "detail": "D" }"""), Incomplete },
        { "missing detail", WithSecondMessage("""{ "title": "T" }"""), Incomplete },
        { "blank title", WithSecondMessage("""{ "title": " ", "detail": "D" }"""), Incomplete },
        { "blank detail", WithSecondMessage("""{ "title": "T", "detail": "" }"""), Incomplete },
        { "null title", WithSecondMessage("""{ "title": null, "detail": "D" }"""), Incomplete },
        { "defaults that are not an object", WithSecondMessage("""{ "title": "T", "detail": "D {x}", "defaults": "v" }"""), MalformedDefaults },
        { "default of no placeholder", WithSecondMessage("""{ "title": "T", "detail": "D {x}", "defaults": { "y": "v" } }"""), MalformedDefaults },
        { "default that is not a string", WithSecondMessage("""{ "title": "T", "detail": "D {x}", "defaults": { "x": 1 } }"""), MalformedDefaults },
        { "null default", WithSecondMessage("""{ "title": "T", "detail": "D {x}", "defaults": { "x": null } }"""), MalformedDefaults },
        { "blank default", WithSecondMessage("""{ "title": "T", "detail": "D {x}", "defaults": { "x": " " } }"""), MalformedDefaults },
        { "duplicate default", WithSecondMessage("""{ "title": "T", "detail": "D {x}", "defaults": { "x": "a", "x": "b" } }"""), MalformedDefaults },
    };

    [Fact]
    public void Loads_the_defaults_of_a_messages_placeholders()
    {
        const string json = """
            {
              "things.not_found": { "title": "Thing not found", "detail": "No thing {id} ({why}).", "defaults": { "why": "no reason" } },
              "teapot": { "title": "Teapot", "detail": "I am a teapot." }
            }
            """;

        var catalog = ErrorMessageCatalog.Load(Registry(Visible), [Teapot], json);

        var message = catalog.Get("things.not_found");
        Assert.Equal("No thing {id} ({why}).", message.Detail);
        Assert.Equal(new Dictionary<string, string> { ["why"] = "no reason" }, message.Defaults);
        Assert.Empty(catalog.Get("teapot").Defaults);
    }

    /// <summary>The titles and details of brief 007, part 3, word for word.</summary>
    public static TheoryData<string, string, string> LoanMessages => new()
    {
        { "loans.invalid_request", "Invalid request", "The request must be a JSON object." },
        { "loans.invalid_barcode", "Invalid barcode", "Scan or type a barcode of 1 to 32 characters." },
        { "loans.item_not_found", "Book not found", "No book has the barcode {barcode}." },
        { "loans.already_on_loan", "Already on loan", "This book is already on loan to this patron." },
        { "loans.patron_expired", "Membership expired", "This patron's membership has expired, so the patron cannot borrow." },
        { "loans.patron_blocked", "Patron cannot borrow", "This patron cannot borrow now, for example because of overdue books or a restriction." },
        { "loans.patron_owes", "Patron owes money", "This patron owes more than the library allows for borrowing." },
        { "loans.too_many", "Book limit reached", "This patron already has as many books as the patron type allows." },
        { "loans.on_loan_to_another", "On loan to another patron", "This book is on loan to another patron. Record its return first." },
        { "loans.reserved", "Reserved", "This book is reserved for another patron." },
        { "loans.not_for_loan", "Not for loan", "This book cannot be checked out, because it is marked as not for loan, withdrawn, or lost." },
        { "loans.refused", "Loan refused", "This loan is not allowed ({reasons}). Tell the maintainer." },
    };

    [Theory]
    [MemberData(nameof(LoanMessages))]
    public void The_shipped_message_file_holds_each_message_of_brief_007(string code, string title, string detail)
    {
        var catalog = ErrorMessageCatalog.Load(
            ApplicationErrorRegistry.Default,
            HttpErrorDefinitions.All,
            ErrorMessageCatalog.ReadEmbeddedMessages());

        var message = catalog.Get(code);
        Assert.Equal((title, detail), (message.Title, message.Detail));
    }

    [Fact]
    public void Rule_007_6_the_shipped_message_file_holds_no_reason_given_for_a_refusal_without_reasons()
    {
        var catalog = ErrorMessageCatalog.Load(
            ApplicationErrorRegistry.Default,
            HttpErrorDefinitions.All,
            ErrorMessageCatalog.ReadEmbeddedMessages());

        Assert.Equal(new Dictionary<string, string> { ["reasons"] = "no reason given" }, catalog.Get("loans.refused").Defaults);
    }

    /// <summary>The titles and details of brief 008, part 3, word for word.</summary>
    public static TheoryData<string, string, string> ReturnMessages => new()
    {
        { "returns.invalid_request", "Invalid request", "The request must be a JSON object." },
        { "returns.invalid_barcode", "Invalid barcode", "The barcode must have from 1 to 32 characters." },
        { "returns.book_not_found", "Book not found", "No book has the barcode {barcode}." },
        { "returns.not_on_loan", "Not on loan", "The book with barcode {barcode} is not on loan." },
        { "returns.refused", "Return refused", "The book with barcode {barcode} was not returned. Tell the maintainer." },
    };

    [Theory]
    [MemberData(nameof(ReturnMessages))]
    public void The_shipped_message_file_holds_each_message_of_brief_008(string code, string title, string detail)
    {
        var catalog = ErrorMessageCatalog.Load(
            ApplicationErrorRegistry.Default,
            HttpErrorDefinitions.All,
            ErrorMessageCatalog.ReadEmbeddedMessages());

        var message = catalog.Get(code);
        Assert.Equal((title, detail), (message.Title, message.Detail));
    }

    /// <summary>The titles and details of brief 026, part 3, word for word.</summary>
    public static TheoryData<string, string, string> CatalogueListMessages => new()
    {
        { "catalogue_lists.invalid_request", "Invalid request", "The request must be a JSON object." },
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
        var catalog = ErrorMessageCatalog.Load(
            ApplicationErrorRegistry.Default,
            HttpErrorDefinitions.All,
            ErrorMessageCatalog.ReadEmbeddedMessages());

        var message = catalog.Get(code);
        Assert.Equal((title, detail), (message.Title, message.Detail));
    }

    /// <summary>
    /// The titles and details of briefs 013 and 014, part 3, word for word, with the changes of brief 026, part 3.
    /// </summary>
    public static TheoryData<string, string, string> TitleMessages => new()
    {
        { "titles.invalid_request", "Invalid request", "The request must be a JSON object." },
        { "titles.invalid_title", "Invalid title", "The title must have from 1 to 255 characters." },
        { "titles.invalid_material_type", "Invalid material type", "Choose a material type from the list." },
        { "titles.invalid_isbn", "Invalid ISBN", "The ISBN must have 13 digits, or 10 characters of which the last may be X." },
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
        { "titles.copy_on_loan", "Copy on loan", "This copy is on loan. Return it first." },
        { "titles.copy_reserved", "Copy reserved", "This copy has a reservation. Remove it after the reservation is collected or cancelled." },
        { "titles.copy_not_removed", "Copy not removed", "This copy could not be removed. Tell the maintainer." },
    };

    [Theory]
    [MemberData(nameof(TitleMessages))]
    public void The_shipped_message_file_holds_each_message_of_briefs_013_and_014(string code, string title, string detail)
    {
        var catalog = ErrorMessageCatalog.Load(
            ApplicationErrorRegistry.Default,
            HttpErrorDefinitions.All,
            ErrorMessageCatalog.ReadEmbeddedMessages());

        var message = catalog.Get(code);
        Assert.Equal((title, detail), (message.Title, message.Detail));
    }

    /// <summary>The new details of brief 035, step 2, word for word; each title stays.</summary>
    public static TheoryData<string, string> StaffWordingMessages => new()
    {
        { "patrons.unusable_membership_length", "This patron type has no usable membership length. Tell the maintainer." },
        { "loans.patron_blocked", "This patron cannot borrow now, for example because of overdue books or a restriction." },
        { "loans.patron_owes", "This patron owes more than the library allows for borrowing." },
        { "loans.not_for_loan", "This book cannot be checked out, because it is marked as not for loan, withdrawn, or lost." },
        { "loans.refused", "This loan is not allowed ({reasons}). Tell the maintainer." },
        { "renewals.patron_blocked", "This patron cannot renew now because of a restriction." },
        { "renewals.patron_owes", "This patron owes more than the library allows for renewing." },
        { "renewals.too_soon", "This book cannot be renewed yet." },
        { "renewals.refused", "This renewal is not allowed ({reason}). Tell the maintainer." },
        { "returns.refused", "The book with barcode {barcode} was not returned. Tell the maintainer." },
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
        var catalog = ErrorMessageCatalog.Load(
            ApplicationErrorRegistry.Default,
            HttpErrorDefinitions.All,
            ErrorMessageCatalog.ReadEmbeddedMessages());

        Assert.Equal(detail, catalog.Get(code).Detail);
    }

    [Fact]
    public void Rule_035_3_no_title_or_detail_in_the_shipped_message_file_names_koha()
    {
        using var messages = JsonDocument.Parse(ErrorMessageCatalog.ReadEmbeddedMessages());

        var naming = messages.RootElement.EnumerateObject()
            .SelectMany(entry => new[] { "title", "detail" }.Select(field => (entry.Name, Text: entry.Value.GetProperty(field).GetString()!)))
            .Where(message => message.Text.Contains("Koha", StringComparison.OrdinalIgnoreCase))
            .Select(message => $"{message.Name}: {message.Text}");

        Assert.Empty(naming);
    }

    [Theory]
    [InlineData("patrons.invalid_date_range")]
    [InlineData("titles.invalid_date_range")]
    public void The_shipped_message_file_holds_the_message_of_each_date_range_code_of_brief_025(string code)
    {
        var catalog = ErrorMessageCatalog.Load(
            ApplicationErrorRegistry.Default,
            HttpErrorDefinitions.All,
            ErrorMessageCatalog.ReadEmbeddedMessages());

        Assert.Equal(new ErrorMessage("Invalid search", "The first date must not be after the second."), catalog.Get(code));
    }

    [Fact]
    public void Behavior_003_17_refuses_a_conflict_definition_without_a_message()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => ErrorMessageCatalog.Load(Registry(Visible, Conflicting), [Teapot], ValidJson));

        Assert.Contains("The client-visible error things.taken has no message.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Behavior_003_17_loads_a_conflict_definition_with_its_message()
    {
        const string json = """
            {
              "things.not_found": { "title": "Thing not found", "detail": "No thing {id}." },
              "things.taken": { "title": "Thing taken", "detail": "Another thing has this name." },
              "teapot": { "title": "Teapot", "detail": "I am a teapot." }
            }
            """;

        var catalog = ErrorMessageCatalog.Load(Registry(Visible, Conflicting), [Teapot], json);

        Assert.Equal(new ErrorMessage("Thing taken", "Another thing has this name."), catalog.Get("things.taken"));
    }

    [Theory]
    [MemberData(nameof(InconsistentMessageFiles))]
    public void Refuses_an_inconsistent_message_file(string name, string json, string problem)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => ErrorMessageCatalog.Load(Registry(Visible, Internal), [], json));
        Assert.True(exception.Message.Contains(problem, StringComparison.Ordinal), $"{name}: {exception.Message}");
    }

    private const string ValidMessage = """{ "title": "T", "detail": "D" }""";

    private const string HttpBlankCode = "The errors of HTTP itself hold a definition with a blank code.";

    private const string Malformed =
        "The message things.other is malformed: it must be an object with only a title, a detail, and optionally the " +
        "defaults of its placeholders.";

    private const string MalformedDefaults =
        "The message things.other has malformed defaults: they must be an object whose every name is a placeholder of " +
        "the detail and whose every value is text that is not blank.";

    private const string Incomplete =
        "The message things.other is incomplete: it needs a title and a detail that are not blank.";

    private static string Duplicate(string code) => $"The code {code} is defined more than once.";

    private static string NotAClientError(int status) =>
        $"The error of HTTP itself teapot has the status {status}, which is not a client error.";

    /// <summary>A valid <c>things.not_found</c>, and the given value under a second key.</summary>
    private static string WithSecondMessage(string value, string key = "things.other") =>
        $$"""{ "things.not_found": {{ValidMessage}}, "{{key}}": {{value}} }""";

    private static ApplicationErrorRegistry Registry(params ApplicationErrorDefinition?[] definitions) => new(definitions);
}
