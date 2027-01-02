using Minioasis.Koha.Tests.History.TestDoubles;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Tests.Money.TestDoubles;

/// <summary>
/// Rows of the module <c>FINES</c> and the action <c>CREATE</c>, shaped as the test Koha (26.11) returned them to
/// <c>listActionLogs</c> on 2027-01-01.
/// </summary>
internal static class KohaMoneyLog
{
    public const string At = "2027-01-01T18:17:30+08:00";

    /// <summary>A charge; <paramref name="amount"/> and <paramref name="note"/> are as <c>Data::Dumper</c> writes them.</summary>
    public static JsonObject Charge(int actionId, string type, string amount = "50", string note = "''", int patron = 5523) =>
        Row(actionId, $$"""
            $VAR1 = {
              'debit_type_code' => '{{type}}',
              'note' => {{note}},
              'description' => '',
              'itemnumber' => undef,
              'manager_id' => 1,
              'amountoutstanding' => {{amount}},
              'action' => 'create_{{type}}',
              'amount' => {{amount}},
              'borrowernumber' => {{patron}}
            };

            """, patron);

    /// <summary>A credit, whose amount Koha writes as a negative number.</summary>
    public static JsonObject Credit(int actionId, string type, string amount = "-50", string note = "''", int patron = 5523) =>
        Row(actionId, $$"""
            $VAR1 = {
              'amountoutstanding' => {{amount}},
              'amount' => {{amount}},
              'borrowernumber' => {{patron}},
              'note' => {{note}},
              'action' => 'create_{{type}}',
              'credit_type_code' => '{{type}}',
              'manager_id' => 1
            };

            """, patron);

    public static JsonObject Row(int actionId, string? info, int? patron = 5523, string timestamp = At)
    {
        var row = KohaActionLogs.Row("FINES", "CREATE", patron, info, "{}", timestamp);
        row["action_id"] = actionId;
        return row;
    }
}
