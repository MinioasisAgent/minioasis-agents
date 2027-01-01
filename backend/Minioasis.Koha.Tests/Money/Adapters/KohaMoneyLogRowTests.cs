using Minioasis.Application.Money.Models;
using Minioasis.Koha.Money.Adapters;
using Minioasis.Koha.Tests.Money.TestDoubles;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Money.Adapters;

/// <summary>The text of a log row as Perl's <c>Data::Dumper</c> writes it (brief 061, rule 7).</summary>
public sealed class KohaMoneyLogRowTests
{
    public static TheoryData<string> Types => [.. MoneyEntryTypes.All];

    [Theory]
    [MemberData(nameof(Types))]
    public void Rule_7_reads_the_time_the_type_the_amount_and_the_patron_of_every_type(string type)
    {
        var row = MoneyEntryTypes.Charges.Contains(type) ? KohaMoneyLog.Charge(1, type) : KohaMoneyLog.Credit(1, type);

        Assert.Equal(
            new LoggedMoneyEntry(DateTimeOffset.Parse(KohaMoneyLog.At, CultureInfo.InvariantCulture), type, 50m, 5523),
            Read(row));
    }

    /// <summary>A whole number of up to nine digits is bare, and any other amount is quoted.</summary>
    [Theory]
    [InlineData("50", "50")]
    [InlineData("-50", "50")]
    [InlineData("'50.000000'", "50")]
    [InlineData("'-12.5'", "12.5")]
    [InlineData("'1.25'", "1.25")]
    [InlineData("\"0.01\"", "0.01")]
    [InlineData("'-.5'", "0.5")]
    public void Rule_7_an_amount_is_bare_or_quoted(string written, string amount)
    {
        Assert.Equal(decimal.Parse(amount, CultureInfo.InvariantCulture), Read(KohaMoneyLog.Charge(1, "DEPOSIT", written))!.Amount);
    }

    public static TheoryData<string> Notes =>
    [
        "''",
        "undef",
        """'it\'s \'quoted\' \\ $x @y'""",
        """'end\\'""",
        """'\\\''""",
        "'a\nb ASCII'",
        "'\\'amount\\' => 999,\n  \\'debit_type_code\\' => \\'PAYMENT\\',\n  \\'credit_type_code\\' => \\'PAYMENT\\''",
        "'}; $VAR1 = { amount => 999 };'",
        "'\"amount\" => 999, \"debit_type_code\" => \"PAYMENT\"'",
        "\"\\x{6ca1}\\x{6709}\\x{8fd8}\\x{94b1}\"",
        "\"\\x{e9} only\"",
        "\"\\x{5199}\nb\tc\r\nd\"",
        "\"\\x{5199} 'amount' => 999, 'debit_type_code' => 'PAYMENT'\"",
        "\"\\x{5199} \\\"amount\\\" => 999,\n\\\"credit_type_code\\\" => \\\"PAYMENT\\\"\"",
        "\"\\x{5199} '\\$VAR1' => { \\\\x{41} #{x} %h \\@y\"",
        "\"\\x{5199}\\\\\"",
        "\"ctl \u0001\u001b \\x{5199}\"",
    ];

    [Theory]
    [MemberData(nameof(Notes))]
    public void Rule_7_no_word_in_a_note_is_read_as_a_key_a_type_or_an_amount(string note)
    {
        Assert.Equal(("DEPOSIT_OUT", 20m), (Read(KohaMoneyLog.Charge(1, "DEPOSIT_OUT", "20", note))!.Type, Read(KohaMoneyLog.Charge(1, "DEPOSIT_OUT", "20", note))!.Amount));
        Assert.Equal("FROM_DEPOSIT", Read(KohaMoneyLog.Credit(1, "FROM_DEPOSIT", "-20", note))!.Type);
    }

    [Fact]
    public void Rule_7_the_keys_come_in_any_order()
    {
        string[] fields = ["'amount' => '-5.5'", "'credit_type_code' => 'PAYMENT'", "'note' => 'DEPOSIT'", "'amountoutstanding' => 0"];
        for (var first = 0; first < fields.Length; first++)
        {
            string[] order = [.. fields[first..], .. fields[..first]];

            var entry = Read(KohaMoneyLog.Row(1, $"$VAR1 = {{\n          {string.Join(",\n          ", order)}\n        }};\n"));

            Assert.Equal(("PAYMENT", 5.5m), (entry!.Type, entry.Amount));
        }
    }

    [Theory]
    [InlineData("OVERDUE")]
    [InlineData("DEPOSIT_OTHER")]
    [InlineData("deposit")]
    public void Rule_7_a_row_of_another_type_is_read_and_is_no_money_entry(string type)
    {
        Assert.Null(Read(KohaMoneyLog.Charge(1, type, note: "'DEPOSIT'")));
    }

    public static TheoryData<string> Unreadable =>
    [
        "",
        "biblio",
        "$VAR1 = {};",
        "$VAR1 = { 'amount' => 5 };",
        "$VAR1 = { 'debit_type_code' => undef, 'amount' => 5 };",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT' };",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT', 'amount' => undef };",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT', 'amount' => 'five' };",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT', 'amount' => '1e3' };",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT', 'amount' => '1,000' };",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT', 'amount' => 1.2.3 };",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT', 'amount' => 5, 'note' => 'it's' };",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT', 'amount' => 5, 'note' => 'cut",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT', 'amount' => 5",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT', 'amount' => 5 }; 'more'",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT' 'amount' => 5 };",
        "$VAR1 = { 'debit_type_code' => 'DEPOSIT', 'amount' => 5, 'more' => { 'a' => 1 } };",
        "x $VAR1 = { 'debit_type_code' => 'DEPOSIT', 'amount' => 5 };",
    ];

    [Theory]
    [MemberData(nameof(Unreadable))]
    public void Rule_7_a_text_that_cannot_be_read_is_reported_and_not_passed_over(string info)
    {
        Assert.False(KohaMoneyLogRow.TryRead(Json(KohaMoneyLog.Row(1, info)), out var entry));
        Assert.Null(entry);
    }

    [Theory]
    [InlineData("timestamp", null)]
    [InlineData("timestamp", "\"yesterday\"")]
    [InlineData("object", null)]
    [InlineData("object", "0")]
    [InlineData("object", "\"5523\"")]
    [InlineData("info", "5")]
    [InlineData("info", null)]
    public void Rule_7_a_row_without_a_time_a_patron_number_or_a_text_cannot_be_read(string field, string? json)
    {
        var row = KohaMoneyLog.Charge(1, "DEPOSIT");
        row[field] = json is null ? null : JsonNode.Parse(json);
        Assert.False(KohaMoneyLogRow.TryRead(Json(row), out _));

        row.Remove(field);
        Assert.False(KohaMoneyLogRow.TryRead(Json(row), out _));
    }

    /// <summary>A note of 100,000 characters without its closing quotation mark is refused at once, without backtracking.</summary>
    [Fact]
    public void A_long_note_that_does_not_end_is_refused_quickly()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();

        Assert.False(KohaMoneyLogRow.TryRead(Json(KohaMoneyLog.Row(1, $"$VAR1 = {{ 'note' => '{string.Concat(Enumerable.Repeat("a\\'", 50_000))}")), out _));

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5));
    }

    private static LoggedMoneyEntry? Read(JsonObject row)
    {
        Assert.True(KohaMoneyLogRow.TryRead(Json(row), out var entry), row.ToJsonString());
        return entry;
    }

    private static JsonElement Json(JsonObject row) => JsonSerializer.SerializeToElement(row);
}
