using Minioasis.Application.Fines.Models;

namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// One charge as the client sees it (brief 022, step 8, and rule 8). Amounts are rounded to two decimal places.
/// <paramref name="StillOnLoan"/> says whether it is the fine of a book still on loan (brief 037, rule 2).
/// <paramref name="TitleId"/> is the title of the charge's item, or <c>null</c> exactly when <paramref name="Title"/> is (brief 052, rule 1).
/// <paramref name="Loan"/> is the loan that the charge comes from, or <c>null</c> (rule 9).
/// <paramref name="Note"/> is the calculation of an upgrade fee, the broken rule of a kept deposit, or the note of a
/// correcting charge, or <c>null</c> (brief 060, part 3; brief 061, rule 2).
/// <paramref name="Correctable"/> says whether the charge can be corrected (brief 061, rule 1).
/// </summary>
public sealed record ChargeResponse(
    string Id,
    DateTimeOffset Date,
    string Kind,
    string? ItemId,
    string? TitleId,
    string? Title,
    string? Barcode,
    decimal Amount,
    decimal Owed,
    bool StillOnLoan,
    ChargeLoan? Loan,
    string? Note,
    bool Correctable);
