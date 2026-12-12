using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.Patrons;
using Minioasis.Koha.Generated.Patrons.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Security.Cryptography;
using System.Text.Json;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Creates a patron in Koha (<c>addPatron</c>) and records the payment of its enrolment fee
/// (<c>addPatronCredit</c>), and translates Koha's answers (brief 003, part 3; ER-010). Each request is sent one
/// time and is never repeated (EX-010).
/// </summary>
internal sealed partial class KohaAddPatronAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaAddPatronAdapter> logger) : IAddPatronGateway
{
    /// <summary>The value of <c>x-confirm-not-duplicate</c>: the patron is not a duplicate (brief 003, part 4).</summary>
    private const int ConfirmedNotDuplicate = 1;

    private const string UseridPrefix = "mo-";
    private const int UseridRandomDigits = 32;
    private const string PaymentCreditType = "PAYMENT";
    private const string IcNotUnique = "attribute_not_unique";

    public async Task<AddPatronGatewayResult> AddPatronAsync(
        NewPatron patron,
        PatronMembership membership,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patron);
        ArgumentNullException.ThrowIfNull(membership);

        try
        {
            var answer = await CreateClient().AddPatronAsync(ConfirmedNotDuplicate, ToPatron(patron, membership), cancellationToken);
            return ToResult(answer);
        }
        catch (KohaServiceException<Error> exception) when (exception.StatusCode == 400 && exception.Result?.Error_code == IcNotUnique)
        {
            return AddPatronGatewayResult.Failed(AddPatronOutcome.IcAlreadyRegistered);
        }
        catch (KohaServiceException exception)
        {
            return CreateFailed(KohaStatusFailureMapper.ToFailure(exception.StatusCode), exception.StatusCode, ErrorCodeOf(exception));
        }
        catch (KohaAuthenticationException)
        {
            return CreateFailed(KohaFailure.AuthenticationFailed, statusCode: null, errorCode: null);
        }
        catch (HttpRequestException)
        {
            return CreateFailed(KohaFailure.Unavailable, statusCode: null, errorCode: null);
        }
        catch (TimeoutException)
        {
            return CreateFailed(KohaFailure.Unavailable, statusCode: null, errorCode: null);
        }
    }

    public async Task<EnrolmentFeePayment> RecordEnrolmentFeePaymentAsync(
        PatronId patronId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var credit = new Patron_account_credit
            {
                Amount = (double)amount,
                Credit_type = PaymentCreditType,
                Library_id = options.Value.LibraryId,
            };
            await CreateClient().AddPatronCreditAsync(patronId.Value, credit, cancellationToken);
            return EnrolmentFeePayment.Recorded;
        }
        catch (KohaServiceException exception) when (exception.StatusCode == 201)
        {
            // Only the status of the answer counts (brief 003, part 7): a 201 whose body the generated type cannot
            // read is still a recorded payment.
            return EnrolmentFeePayment.Recorded;
        }
        catch (KohaServiceException exception)
        {
            return PaymentNotConfirmed(patronId, KohaStatusFailureMapper.ToFailure(exception.StatusCode), exception.StatusCode, ErrorCodeOf(exception));
        }
        catch (KohaAuthenticationException)
        {
            return PaymentNotConfirmed(patronId, KohaFailure.AuthenticationFailed, statusCode: null, errorCode: null);
        }
        catch (HttpRequestException)
        {
            return PaymentNotConfirmed(patronId, KohaFailure.Unavailable, statusCode: null, errorCode: null);
        }
        catch (TimeoutException)
        {
            return PaymentNotConfirmed(patronId, KohaFailure.Unavailable, statusCode: null, errorCode: null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The work stops (ER-009), and the patron exists without a confirmed payment, so the maintainer must be
            // able to find it (brief 003, part 8).
            LogStoppedAfterCreate(patronId.Value);
            throw;
        }
    }

    private GeneratedKohaPatronClient CreateClient() =>
        new(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

    /// <summary>
    /// The fields of the mapping of brief 003, part 3, and no other: a property left <c>null</c> is not sent. The dates
    /// come from <paramref name="membership"/>, and no <c>statistics_1</c> is sent (brief 028, rules 1 and 3).
    /// </summary>
    private Patron ToPatron(NewPatron patron, PatronMembership membership) => new()
    {
        Firstname = patron.Details.FirstName,
        Surname = patron.Details.LastName,
        Other_name = patron.Details.ChineseName,
        Date_enrolled = membership.DateEnrolled,
        Expiry_date = membership.ExpiryDate,
        Category_id = patron.PatronTypeId,
        Gender = patron.Details.Gender == PatronGender.Male ? "M" : "F",
        Extended_attributes = [new Patron_extended_attribute { Type = KohaPatronAttributeTypes.Ic, Value = patron.Details.Ic }],
        Phone = patron.Details.Mobile,
        Email = patron.Details.Email,
        Address = patron.Details.AddressLine1,
        Address2 = patron.Details.AddressLine2,
        City = patron.Details.City,
        State = patron.Details.State,
        Postal_code = patron.Details.Postcode,
        Country = patron.Details.Country,
        Staff_notes = patron.Details.Note,
        Library_id = options.Value.LibraryId,
        Userid = UseridPrefix + RandomNumberGenerator.GetHexString(UseridRandomDigits, lowercase: true),
    };

    /// <summary>
    /// A JSON object with a positive <c>patron_id</c>, a <c>cardnumber</c> that is not empty, and <c>firstname</c>
    /// and <c>surname</c> as strings is the new patron. Only these fields are read. Any other answer, including one
    /// whose property name or string value cannot be read, is an invalid response (brief 003, parts 3 and 8).
    /// </summary>
    private AddPatronGatewayResult ToResult(object? answer) =>
        ReadPatron(answer) is { } patron
            ? AddPatronGatewayResult.Added(patron)
            : CreateFailed(KohaFailure.InvalidResponse, statusCode: 201, errorCode: null);

    private static AddedPatron? ReadPatron(object? answer)
    {
        if (answer is not JsonElement { ValueKind: JsonValueKind.Object } patron)
        {
            return null;
        }

        try
        {
            return patron.TryGetProperty("patron_id", out var idProperty)
                && idProperty.ValueKind == JsonValueKind.Number
                && idProperty.TryGetInt32(out var number)
                && PatronId.TryCreate(number, out var patronId)
                && String(patron, "cardnumber") is { Length: > 0 } cardNumber
                && String(patron, "firstname") is { } firstName
                && String(patron, "surname") is { } lastName
                    ? new AddedPatron(patronId, cardNumber, firstName, lastName)
                    : null;
        }
        catch (InvalidOperationException)
        {
            // System.Text.Json throws InvalidOperationException when a property name or a string value holds an
            // unpaired surrogate escape such as \ud800, or bytes that are not valid UTF-8. Koha's answer then cannot
            // be used. The catch covers only the reads of the parsed answer.
            return null;
        }
    }

    private static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? ErrorCodeOf(KohaServiceException exception) =>
        exception is KohaServiceException<Error> { Result.Error_code: var errorCode }
            ? KohaErrorCodeLogFilter.Filter(errorCode)
            : null;

    private AddPatronGatewayResult CreateFailed(KohaFailure failure, int? statusCode, string? errorCode)
    {
        LogCreateFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode, errorCode);
        return AddPatronGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => AddPatronOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => AddPatronOutcome.Unavailable,
            _ => AddPatronOutcome.InvalidResponse,
        });
    }

    private EnrolmentFeePayment PaymentNotConfirmed(PatronId patronId, KohaFailure failure, int? statusCode, string? errorCode)
    {
        LogPaymentNotConfirmed(patronId.Value, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode, errorCode);
        return EnrolmentFeePayment.NotConfirmed;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha addPatron failed in patrons.add: {ErrorCode}, Koha status {KohaStatus}, Koha error_code {KohaErrorCode}.")]
    private partial void LogCreateFailure(string errorCode, int? kohaStatus, string? kohaErrorCode);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha addPatronCredit failed in patrons.add for patron {PatronId}: {ErrorCode}, Koha status {KohaStatus}, " +
            "Koha error_code {KohaErrorCode}. The payment of the enrolment fee is not confirmed.")]
    private partial void LogPaymentNotConfirmed(int patronId, string errorCode, int? kohaStatus, string? kohaErrorCode);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "patrons.add stopped after Koha created patron {PatronId}, because the caller cancelled. " +
            "The payment of the enrolment fee is not confirmed.")]
    private partial void LogStoppedAfterCreate(int patronId);
}
