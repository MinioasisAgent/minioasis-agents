using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

public sealed class GetTitleUseCaseTests
{
    private static readonly DateTimeOffset Modified = new(2026, 12, 10, 14, 5, 31, TimeSpan.FromHours(8));

    /// <summary>11 December 2026, 10:00 in Koha's time zone (+08:00).</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.FromHours(8));

    private static readonly StoredTitle Stored = new()
    {
        Title = "光之書",
        MaterialTypeId = "BK",
        Isbn = "9789570812343",
        Issn = "0376-4583",
        ClassMark = "851.486",
        Author = "羅智成",
        Publisher = "6",
        Series = "31",
        Subject = "現代詩",
        LanguageIds = ["chi", "eng"],
        Tags = ["41", "40"],
        Binding = "paperback",
    };

    [Fact]
    public async Task Returns_every_field_with_the_names_of_the_material_type_the_languages_and_the_entries()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = new TitleWithCopies(
                Stored,
                Modified,
                [Copy(new StoredCopy(17, "B000123", "851.486 8563:2", "9", null)), Copy(new StoredCopy(18, "B2", null, "9", null))]),
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(42, koha.RequestedTitleId!.Value);
        Assert.Equal(
            ("42", "光之書", new MaterialTypeResponse("BK", "Book"), "9789570812343", "0376-4583", "851.486", "羅智成", "現代詩", "paperback"),
            (title.Id, title.Title, title.MaterialType, title.Isbn, title.Issn, title.ClassMark, title.Author, title.Subject, title.Binding));
        Assert.Equal(new ListValueResponse("6", "聯經", InList: true), title.Publisher);
        Assert.Equal(new ListValueResponse("31", "現代詩叢", InList: true), title.Series);
        Assert.Equal([new LanguageResponse("chi", "Chinese"), new LanguageResponse("eng", "English")], title.Languages);
        Assert.Equal([new ListValueResponse("41", "Poetry", InList: true), new ListValueResponse("40", "拼音", InList: true)], title.Tags);
        var copy = title.Copies[0];
        Assert.Equal(("17", "B000123", "851.486 8563:2", new ListValueResponse("9", "誠品書店", InList: true)), (copy.Id, copy.Barcode, copy.ShelfMark, copy.Source));
        Assert.Equal(["getTitle", "listMaterialTypes", "readEntries 6,31,41,40,9"], koha.Calls);
    }

    [Fact]
    public async Task Rule_032_5_a_value_that_is_not_an_entry_of_its_places_own_list_is_shown_as_not_in_the_list()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = new TitleWithCopies(
                Stored with
                {
                    Publisher = "聯經",
                    Series = "8",
                    Tags = ["Poetry", "99", "40"]
                },
                Modified,
                [Copy(new StoredCopy(17, "B1", null, "Book fair", null)), Copy(new StoredCopy(18, "B2", null, "6", null))]),
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(new ListValueResponse("聯經", "聯經", InList: false), title.Publisher);
        Assert.Equal(new ListValueResponse("8", "8", InList: false), title.Series);
        Assert.Equal(
            [new ListValueResponse("Poetry", "Poetry", InList: false), new ListValueResponse("99", "99", InList: false), new ListValueResponse("40", "拼音", InList: true)],
            title.Tags);
        Assert.Equal([new ListValueResponse("Book fair", "Book fair", InList: false), new ListValueResponse("6", "6", InList: false)], title.Copies.Select(copy => copy.Source));
        Assert.Contains("readEntries 8,99,40,6", koha.Calls);
    }

    [Fact]
    public async Task Rule_032_5_a_title_that_holds_no_entry_number_reads_no_entries()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = new TitleWithCopies(
                Stored with
                {
                    Publisher = "聯經",
                    Series = null,
                    Tags = []
                },
                Modified,
                [Copy(new StoredCopy(17, "B1", null, null, null))]),
        };

        await FoundAsync(koha, "42");

        Assert.DoesNotContain(koha.Calls, call => call.StartsWith("readEntries", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_013_8_returns_the_copies_in_the_order_of_their_number_oldest_first()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = new TitleWithCopies(
                Stored,
                Modified,
                [Copy(new StoredCopy(30, "C", null, null, null)), Copy(new StoredCopy(4, "A", null, null, null)), Copy(new StoredCopy(17, null, "S", null, null))]),
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(["4", "17", "30"], title.Copies.Select(copy => copy.Id));
        Assert.Equal(("17", null, "S", (ListValueResponse?)null), (title.Copies[1].Id, title.Copies[1].Barcode, title.Copies[1].ShelfMark, title.Copies[1].Source));
    }

    [Fact]
    public async Task Rule_013_8_a_field_that_the_record_does_not_hold_is_null()
    {
        var koha = new FakeTitleKoha { GetTitleResult = new TitleWithCopies(new StoredTitle(), null, []) };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(
            new TitleResponse { Id = "42", Copies = title.Copies, Languages = title.Languages, Tags = title.Tags },
            title);
        Assert.Empty(title.Copies);
        Assert.Empty(title.Languages);
        Assert.Empty(title.Tags);
        Assert.Equal((null, 0, null), (title.LastModified, title.CheckoutCount, title.LastCheckout));
    }

    [Fact]
    public async Task A_material_type_that_the_list_does_not_hold_has_the_code_as_its_name()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = new TitleWithCopies(Stored with { MaterialTypeId = "OLD" }, Modified, []),
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(new MaterialTypeResponse("OLD", "OLD"), title.MaterialType);
    }

    [Fact]
    public async Task Rule_050_3_names_the_three_languages_and_a_code_outside_them_keeps_its_code_as_its_name()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = new TitleWithCopies(Stored with { LanguageIds = ["may", "tib", "CHI", "eng", "chi"] }, Modified, []),
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(
            [new("may", "Malay"), new("tib", "tib"), new("CHI", "CHI"), new("eng", "English"), new LanguageResponse("chi", "Chinese")],
            title.Languages);
    }

    [Fact]
    public async Task Rule_027_1_and_2_each_copy_has_its_status_codes_in_kohas_order_and_its_checkouts()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = new TitleWithCopies(
                Stored,
                Modified,
                [
                    new(new StoredCopy(30, "B", null, null, null), ["on_hold", "checked_out", "unknown_code"], new CheckoutSummary(0, null), null, null, null),
                    new(new StoredCopy(17, "A", null, null, null), ["available"], new CheckoutSummary(7, new DateOnly(2026, 12, 11)), null, null, null),
                ]),
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(["available"], title.Copies[0].Status);
        Assert.Equal((7, new DateOnly(2026, 12, 11)), (title.Copies[0].CheckoutCount, title.Copies[0].LastCheckout));
        Assert.Equal(["on_hold", "checked_out", "unknown_code"], title.Copies[1].Status);
        Assert.Equal((0, (DateOnly?)null), (title.Copies[1].CheckoutCount, title.Copies[1].LastCheckout));
    }

    [Fact]
    public async Task Rule_027_5_a_copy_on_loan_has_its_borrower_named_as_in_a_return_and_any_other_copy_has_none()
    {
        var koha = OnLoan(
            new LoanedCopy(17, null, 7, "2026-12-11T23:59:00+08:00", Borrower: Borrower(7, "123", "Ali", "bin Ahmad")),
            new LoanedCopy(18, null, 8, "2026-12-11T23:59:00+08:00", Borrower: Borrower(8, null, null, "Tan")),
            new LoanedCopy(19, null, 9, "2026-12-11T23:59:00+08:00"));
        koha.GetTitleResult = koha.GetTitleResult! with
        {
            Copies = [.. koha.GetTitleResult.Copies, Copy(new StoredCopy(20, null, null, null, null))],
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(
            [new ReturnPersonResponse("7", "123", "Ali bin Ahmad"), new ReturnPersonResponse("8", null, "Tan"), null, null],
            title.Copies.Select(copy => copy.Borrower));
    }

    [Fact]
    public async Task Rule_027_3_the_title_has_the_sum_of_its_copies_checkouts_and_their_latest_last_checkout()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = new TitleWithCopies(
                Stored,
                Modified,
                [
                    Copy(new StoredCopy(1, "A", null, null, null), new CheckoutSummary(3, new DateOnly(2026, 11, 2))),
                    Copy(new StoredCopy(2, "B", null, null, null), new CheckoutSummary(0, null)),
                    Copy(new StoredCopy(3, "C", null, null, null), new CheckoutSummary(4, new DateOnly(2026, 12, 11))),
                    Copy(new StoredCopy(4, "D", null, null, null), new CheckoutSummary(1, new DateOnly(2025, 1, 5))),
                ]),
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal((8, new DateOnly(2026, 12, 11)), (title.CheckoutCount, title.LastCheckout));
    }

    [Fact]
    public async Task Rule_027_3_a_title_whose_copies_were_never_checked_out_has_no_last_checkout()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = new TitleWithCopies(
                Stored,
                Modified,
                [Copy(new StoredCopy(1, "A", null, null, null)), Copy(new StoredCopy(2, "B", null, null, null))]),
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal((0, (DateOnly?)null), (title.CheckoutCount, title.LastCheckout));
    }

    [Fact]
    public async Task Rule_027_4_the_last_modified_time_keeps_its_offset()
    {
        var koha = new FakeTitleKoha { GetTitleResult = new TitleWithCopies(Stored, Modified, []) };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(Modified, title.LastModified);
        Assert.Equal(TimeSpan.FromHours(8), title.LastModified!.Value.Offset);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("042")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    [InlineData(" 42")]
    public async Task Rule_013_1_an_invalid_number_is_refused_without_calling_koha(string id)
    {
        var koha = new FakeTitleKoha();

        var result = await GetAsync(koha, id);

        Assert.Equal("titles.invalid_identifier", result.Error?.Definition.Code);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task A_title_that_koha_does_not_have_is_not_found_with_its_number()
    {
        var koha = new FakeTitleKoha { GetTitleResult = null };

        var result = await GetAsync(koha, "42");

        Assert.Equal("titles.not_found", result.Error?.Definition.Code);
        Assert.Equal(new Dictionary<string, string> { ["id"] = "42" }, result.Error?.Metadata);
        Assert.Equal(["getTitle"], koha.Calls);
    }

    [Fact]
    public async Task Rule_031_1_each_copy_has_its_price_or_none()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = new TitleWithCopies(
                Stored,
                Modified,
                [Copy(new StoredCopy(1, "A", null, null, 45.9m)), Copy(new StoredCopy(2, "B", null, null, null))]),
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal([45.9m, null], title.Copies.Select(copy => copy.Price));
    }

    /// <remarks>The loan of copy 17 has the number 917.</remarks>
    [Theory]
    [InlineData("4.99", "checked_out", "checked_out,lost")]
    [InlineData("5.00", "checked_out", "checked_out,lost")]
    [InlineData("5.00", "checked_out,lost", "checked_out,lost")]
    [InlineData("5.00", "lost,checked_out", "lost,checked_out")]
    [InlineData("5.01", "checked_out", "checked_out")]
    public async Task Rule_051_4_without_a_cap_a_late_copy_whose_unreturned_fine_reaches_its_price_has_lost_at_the_end_of_its_status(
        string price,
        string status,
        string expected)
    {
        var accounts = new FakePatronAccountGateway { UnreturnedFines = Fines(FakePatronAccountGateway.GrowingFineOf(5m, 0m, id: 153, checkoutId: 917)) };
        var koha = OnLoan(new LoanedCopy(17, decimal.Parse(price, CultureInfo.InvariantCulture), 7, "2026-12-01T23:59:00+08:00", status));

        var title = await FoundAsync(koha, accounts);

        Assert.Equal(expected.Split(','), Assert.Single(title.Copies).Status);
        Assert.Equal(7, Assert.Single(accounts.UnreturnedFinesPatrons).Value);
    }

    [Fact]
    public async Task Rule_051_4_without_a_cap_only_an_overdue_copy_with_a_price_can_count_and_no_fines_are_read_for_the_others()
    {
        var accounts = new FakePatronAccountGateway { UnreturnedFines = Fines(FakePatronAccountGateway.GrowingFineOf(9m, 9m, id: 153, checkoutId: 903)) };
        var koha = OnLoan(
            new LoanedCopy(1, null, 7, "2026-12-01T23:59:00+08:00"),
            new LoanedCopy(2, 0m, 7, "2026-12-01T23:59:00+08:00"),
            new LoanedCopy(3, 0.01m, 7, "2026-12-11T23:59:00+08:00"));

        var title = await FoundAsync(koha, accounts);

        Assert.All(title.Copies, copy => Assert.Equal(["checked_out"], copy.Status));
        Assert.Empty(accounts.Calls);
    }

    [Fact]
    public async Task Rule_051_4_the_fines_of_each_borrower_are_read_once_and_only_the_fine_of_each_loan_counts()
    {
        var accounts = new FakePatronAccountGateway
        {
            UnreturnedFines = Fines(
                FakePatronAccountGateway.GrowingFineOf(5m, 5m, id: 153, checkoutId: 901),
                FakePatronAccountGateway.GrowingFineOf(1m, 1m, id: 155, checkoutId: 903)),
        };
        var koha = OnLoan(
            new LoanedCopy(1, 5m, 7, "2026-12-01T23:59:00+08:00"),
            new LoanedCopy(2, 5m, 7, "2026-12-05T23:59:00+08:00"),
            new LoanedCopy(3, 1m, 8, "2026-12-09T23:59:00+08:00"));

        var title = await FoundAsync(koha, accounts);

        Assert.Equal(
            [["checked_out", "lost"], ["checked_out"], ["checked_out", "lost"]],
            title.Copies.Select(copy => copy.Status));
        Assert.Equal([7, 8], accounts.UnreturnedFinesPatrons.Select(patron => patron.Value).Order());
    }

    /// <summary>
    /// The limit is the fine cap of the borrower's type (M3, 16.67), whatever the copy costs: a copy priced below the cap
    /// does not count as lost when its fine equals its price.
    /// </summary>
    [Theory]
    [InlineData("20", "16.67", true)]
    [InlineData("20", "16.66", false)]
    [InlineData(null, "16.67", true)]
    [InlineData(null, "16.66", false)]
    [InlineData("10", "10", false)]
    [InlineData("10", "16.66", false)]
    [InlineData("10", "16.67", true)]
    public async Task Rule_051_4_a_late_copy_counts_as_lost_when_its_fine_reaches_the_cap_whatever_its_price(
        string? price,
        string fine,
        bool lost)
    {
        var accounts = new FakePatronAccountGateway
        {
            UnreturnedFines = Fines(FakePatronAccountGateway.GrowingFineOf(Amount(fine)!.Value, 0m, id: 153, checkoutId: 917)),
        };
        var koha = OnLoan(new LoanedCopy(17, Amount(price), 7, "2026-12-01T23:59:00+08:00"));
        var patrons = new FakeGetPatronGateway(LoanRecords.Patron());
        var rules = RulesWithCap("M3", 16.67m);

        var title = await FoundAsync(koha, accounts, patrons, rules);

        Assert.Equal(lost ? ["checked_out", "lost"] : ["checked_out"], Assert.Single(title.Copies).Status);
        Assert.Equal([7], patrons.PatronIds.Select(patron => patron.Value));
        Assert.Equal(["rules"], rules.Calls);
    }

    [Fact]
    public async Task Rule_051_4_each_borrower_is_read_once_the_rules_once_and_each_borrowers_own_cap_counts()
    {
        var accounts = new FakePatronAccountGateway
        {
            UnreturnedFines = Fines(
                FakePatronAccountGateway.GrowingFineOf(5m, 5m, id: 153, checkoutId: 901),
                FakePatronAccountGateway.GrowingFineOf(5m, 5m, id: 154, checkoutId: 902),
                FakePatronAccountGateway.GrowingFineOf(5m, 5m, id: 155, checkoutId: 903),
                FakePatronAccountGateway.GrowingFineOf(5m, 5m, id: 156, checkoutId: 904)),
        };
        var koha = OnLoan(
            new LoanedCopy(1, null, 7, "2026-12-01T23:59:00+08:00"),
            new LoanedCopy(2, null, 8, "2026-12-01T23:59:00+08:00"),
            new LoanedCopy(3, null, 7, "2026-12-05T23:59:00+08:00"),
            new LoanedCopy(4, null, 9, "2026-12-05T23:59:00+08:00"));
        var patrons = new FakeGetPatronGateway(
            LoanRecords.Patron(patronTypeId: "M3"),
            LoanRecords.Patron(patronTypeId: "M5"),
            LoanRecords.Patron(patronTypeId: null));
        var rules = new FakePatronTypeKoha
        {
            Rules =
            [
                new PatronTypeRuleEntry("M3", new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3, FineCap: 5m)),
                new PatronTypeRuleEntry("M5", new StoredPatronTypeLimits(5, 21, 2, 14, 0.5m, 5, 3, FineCap: 6m)),
            ],
        };

        var title = await FoundAsync(koha, accounts, patrons, rules);

        Assert.Equal(
            [["checked_out", "lost"], ["checked_out"], ["checked_out", "lost"], ["checked_out"]],
            title.Copies.Select(copy => copy.Status));
        Assert.Equal([7, 8, 9], patrons.PatronIds.Select(patron => patron.Value));
        Assert.Equal(["rules"], rules.Calls);
        Assert.Equal([7, 8], accounts.UnreturnedFinesPatrons.Select(patron => patron.Value).Order());
    }

    [Fact]
    public async Task Rule_051_4_a_borrower_that_koha_does_not_have_has_no_cap_and_no_rule_is_read()
    {
        var accounts = new FakePatronAccountGateway { UnreturnedFines = Fines(FakePatronAccountGateway.GrowingFineOf(5m, 5m, id: 153, checkoutId: 917)) };
        var koha = OnLoan(new LoanedCopy(17, 5m, 7, "2026-12-01T23:59:00+08:00"));
        var rules = RulesWithCap("M3", 1m);

        var title = await FoundAsync(koha, accounts, new FakeGetPatronGateway((Minioasis.Application.Patrons.Responses.GetPatronResponse?)null), rules);

        Assert.Equal(["checked_out", "lost"], Assert.Single(title.Copies).Status);
        Assert.Empty(rules.Calls);
    }

    [Fact]
    public async Task Rule_051_4_no_patron_and_no_rule_is_read_when_no_copy_is_overdue()
    {
        var koha = OnLoan(new LoanedCopy(17, 5m, 7, "2026-12-11T23:59:00+08:00"));
        var patrons = new FakeGetPatronGateway(LoanRecords.Patron());
        var rules = RulesWithCap("M3", 1m);

        var title = await FoundAsync(koha, new FakePatronAccountGateway(), patrons, rules);

        Assert.Equal(["checked_out"], Assert.Single(title.Copies).Status);
        Assert.Equal(0, patrons.Calls);
        Assert.Empty(rules.Calls);
    }

    [Fact]
    public async Task Rule_051_4_a_failure_of_the_read_of_the_borrower_or_of_the_rules_reaches_the_caller()
    {
        var koha = OnLoan(new LoanedCopy(17, 5m, 7, "2026-12-01T23:59:00+08:00"));
        var patrons = new FakeGetPatronGateway(LoanRecords.Patron());
        patrons.FailingCalls[1] = KohaFailure.Unavailable();
        var rules = RulesWithCap("M3", 1m);

        await Assert.ThrowsAsync<KohaFailedException>(() => GetAsync(koha, "42", null, patrons, rules));
        Assert.Empty(rules.Calls);

        rules.RulesFailure = KohaFailure.Unavailable();
        var accounts = new FakePatronAccountGateway();
        await Assert.ThrowsAsync<KohaFailedException>(() => GetAsync(koha, "42", accounts, patrons, rules));
        Assert.Empty(accounts.Calls);
    }

    private static decimal? Amount(string? text) => text is null ? null : decimal.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>The rules of one patron type with the fine cap <paramref name="fineCap"/>.</summary>
    private static FakePatronTypeKoha RulesWithCap(string code, decimal fineCap) => new()
    {
        Rules = [new PatronTypeRuleEntry(code, new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3, FineCap: fineCap))],
    };

    private static ReturnPatron Borrower(int id, string? cardNumber, string? firstName, string? lastName) =>
        new(PatronId.TryCreate(id, out var patronId) ? patronId : throw new ArgumentOutOfRangeException(nameof(id)), cardNumber, firstName, lastName);

    private static IReadOnlyList<AccountCharge> Fines(params AccountCharge[] fines) =>
        fines;

    /// <summary>
    /// A copy on loan to <paramref name="PatronId"/>, whose status is a comma-separated list. Its loan has the number
    /// <paramref name="Id"/> + 900.
    /// </summary>
    private sealed record LoanedCopy(
        int Id,
        decimal? Price,
        int PatronId,
        string DueAt,
        string Status = "checked_out",
        ReturnPatron? Borrower = null);

    private static FakeTitleKoha OnLoan(params LoanedCopy[] copies) => new()
    {
        GetTitleResult = new TitleWithCopies(
            Stored,
            Modified,
            [
                .. copies.Select(copy => new CopyWithCirculation(
                    new StoredCopy(copy.Id, null, null, null, copy.Price),
                    copy.Status.Split(','),
                    new CheckoutSummary(1, new DateOnly(2026, 11, 20)),
                    new CopyLoan(
                        LoanId.TryCreate(copy.Id + 900, out var loanId) ? loanId : throw new ArgumentOutOfRangeException(nameof(copies)),
                        PatronId.TryCreate(copy.PatronId, out var patronId) ? patronId : throw new ArgumentOutOfRangeException(nameof(copies)),
                        DateTimeOffset.Parse(copy.DueAt, CultureInfo.InvariantCulture),
                        copy.Borrower),
                    DateAdded: null,
                    LastModified: null)),
            ]),
    };

    private static async Task<TitleResponse> FoundAsync(
        FakeTitleKoha koha,
        FakePatronAccountGateway accounts,
        FakeGetPatronGateway? patrons = null,
        FakePatronTypeKoha? rules = null)
    {
        var result = await GetAsync(koha, "42", accounts, patrons, rules);
        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        return result.Value;
    }

    private static CopyWithCirculation Copy(StoredCopy copy, CheckoutSummary? checkouts = null) =>
        new(copy, ["available"], checkouts ?? new CheckoutSummary(0, null), null, null, null);

    private static Task<ApplicationResult<TitleResponse>> GetAsync(
        FakeTitleKoha koha,
        string id,
        FakePatronAccountGateway? accounts = null,
        FakeGetPatronGateway? patrons = null,
        FakePatronTypeKoha? rules = null) =>
        new GetTitleUseCase(
                koha,
                koha,
                koha,
                patrons ?? new FakeGetPatronGateway(LoanRecords.Patron()),
                new LostLoanReader(accounts ?? new FakePatronAccountGateway(), rules ?? new FakePatronTypeKoha()),
                new FixedTimeProvider(Now))
            .ExecuteAsync(new GetTitleRequest(id), TestContext.Current.CancellationToken);

    private static async Task<TitleResponse> FoundAsync(FakeTitleKoha koha, string id)
    {
        var result = await GetAsync(koha, id);
        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        return result.Value;
    }
}
