using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Models;

namespace Minioasis.Application.Tests.Loans.TestDoubles;

/// <summary>
/// The gateway of "check out anyway" (brief 045), which records each call in order, as a short text, and answers the
/// availability requests with the answers it was given, one after the other. The call of a step that is a key of
/// <see cref="Failures"/>, with the step's name and the how-many-th call of it, throws that exception.
/// </summary>
internal sealed class FakeCheckOutAnywayGateway : ICheckOutAnywayGateway
{
    public static readonly LoanCopy DefaultCopy = new(LoanRecords.Item(232), 1232, "MO-0001", "The Little Prince", null);

    private readonly Queue<CheckOutAvailabilityGatewayResult> availabilities;

    public FakeCheckOutAnywayGateway(params CheckOutAvailabilityGatewayResult[] availabilities)
    {
        this.availabilities = new Queue<CheckOutAvailabilityGatewayResult>(availabilities);
    }

    public LoanCopy? Copy { get; init; } = DefaultCopy;

    /// <summary>Whether the reservation that is put back first in the queue still exists.</summary>
    public bool ReservationExists { get; init; } = true;

    public CheckOutBookGatewayResult CheckOut
    {
        get; init;
    } = CheckOutBookGatewayResult.CheckedOut(
        LoanRecords.Loan(232, "2026-12-09T00:21:46+08:00", "2026-12-23T23:59:00+08:00"));

    public Dictionary<(string Step, int Occurrence), Exception> Failures { get; } = [];

    public List<string> Calls { get; } = [];

    public Task<LoanCopy?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Record("find", barcode.Value);
        return Task.FromResult(Copy);
    }

    public Task<CheckOutAvailabilityGatewayResult> CheckAvailabilityAsync(PatronId patronId, LoanCopy copy, CancellationToken cancellationToken)
    {
        Record("availability", $"{patronId} {copy.ItemId}");
        return Task.FromResult(availabilities.Dequeue());
    }

    public Task<bool> PutReservationFirstInQueueAsync(ReservationId reservationId, CancellationToken cancellationToken)
    {
        Record("put back", reservationId.ToString());
        return Task.FromResult(ReservationExists);
    }

    public Task<CheckOutBookGatewayResult> CheckOutAsync(
        PatronId patronId,
        LoanCopy copy,
        string? confirmationToken,
        CancellationToken cancellationToken)
    {
        Record("check out", $"{patronId} {copy.ItemId} {confirmationToken ?? "without a token"}");
        return Task.FromResult(CheckOut);
    }

    private void Record(string step, string details)
    {
        Calls.Add($"{step} {details}");
        var occurrence = Calls.Count(call => call.StartsWith(step + " ", StringComparison.Ordinal));
        if (Failures.TryGetValue((step, occurrence), out var failure))
        {
            throw failure;
        }
    }
}
