using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.Patrons;
using Minioasis.Koha.Generated.Patrons.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Security.Cryptography;
using System.Text.Json;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Creates a patron in Koha (<c>addPatron</c>) and records the payment of its enrolment fee
/// (<c>addPatronCredit</c>), and translates Koha's answers (brief 003, part 3; ER-010). Each request is sent one
/// time and is never repeated (EX-010).
/// </summary>
internal sealed partial class KohaAddMemberAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaAddMemberAdapter> logger) : IAddMemberGateway
{
    /// <summary>The value of <c>x-confirm-not-duplicate</c>: the patron is not a duplicate (brief 003, part 4).</summary>
    private const int ConfirmedNotDuplicate = 1;

    private const string UseridPrefix = "mo-";
    private const int UseridRandomDigits = 32;
    private const string PaymentCreditType = "PAYMENT";
    private const string IcNotUnique = "attribute_not_unique";

    public async Task<AddMemberGatewayResult> AddMemberAsync(NewMember member, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(member);

        try
        {
            var answer = await CreateClient().AddPatronAsync(ConfirmedNotDuplicate, ToPatron(member), cancellationToken);
            return ToResult(answer);
        }
        catch (KohaServiceException<Error> exception) when (exception.StatusCode == 400 && exception.Result?.Error_code == IcNotUnique)
        {
            return AddMemberGatewayResult.Failed(AddMemberOutcome.IcAlreadyRegistered);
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
        MemberId memberId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(memberId);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var credit = new Patron_account_credit
            {
                Amount = (double)amount,
                Credit_type = PaymentCreditType,
                Library_id = options.Value.LibraryId,
            };
            await CreateClient().AddPatronCreditAsync(memberId.Value, credit, cancellationToken);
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
            return PaymentNotConfirmed(memberId, KohaStatusFailureMapper.ToFailure(exception.StatusCode), exception.StatusCode, ErrorCodeOf(exception));
        }
        catch (KohaAuthenticationException)
        {
            return PaymentNotConfirmed(memberId, KohaFailure.AuthenticationFailed, statusCode: null, errorCode: null);
        }
        catch (HttpRequestException)
        {
            return PaymentNotConfirmed(memberId, KohaFailure.Unavailable, statusCode: null, errorCode: null);
        }
        catch (TimeoutException)
        {
            return PaymentNotConfirmed(memberId, KohaFailure.Unavailable, statusCode: null, errorCode: null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The work stops (ER-009), and the member exists without a confirmed payment, so the maintainer must be
            // able to find it (brief 003, part 8).
            LogStoppedAfterCreate(memberId.Value);
            throw;
        }
    }

    private GeneratedKohaPatronClient CreateClient() =>
        new(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

    /// <summary>The fields of the mapping of brief 003, part 3, and no other: a property left <c>null</c> is not sent.</summary>
    private Patron ToPatron(NewMember member) => new()
    {
        Firstname = member.FirstName,
        Surname = member.LastName,
        Other_name = member.ChineseName,
        Date_enrolled = member.DateEnrolled,
        Expiry_date = member.ExpiryDate,
        Category_id = member.MemberTypeId,
        Statistics_1 = member.GroupId,
        Gender = member.Gender == MemberGender.Male ? "M" : "F",
        Extended_attributes = [new Patron_extended_attribute { Type = KohaPatronAttributeTypes.Ic, Value = member.Ic }],
        Phone = member.Mobile,
        Email = member.Email,
        Address = member.AddressLine1,
        Address2 = member.AddressLine2,
        City = member.City,
        State = member.State,
        Postal_code = member.Postcode,
        Country = member.Country,
        Staff_notes = member.Note,
        Library_id = options.Value.LibraryId,
        Userid = UseridPrefix + RandomNumberGenerator.GetHexString(UseridRandomDigits, lowercase: true),
    };

    /// <summary>
    /// A JSON object with a positive <c>patron_id</c>, a <c>cardnumber</c> that is not empty, and <c>firstname</c>
    /// and <c>surname</c> as strings is the new member. Only these fields are read. Any other answer, including one
    /// whose property name or string value cannot be read, is an invalid response (brief 003, parts 3 and 8).
    /// </summary>
    private AddMemberGatewayResult ToResult(object? answer) =>
        ReadMember(answer) is { } member
            ? AddMemberGatewayResult.Added(member)
            : CreateFailed(KohaFailure.InvalidResponse, statusCode: 201, errorCode: null);

    private static AddedMember? ReadMember(object? answer)
    {
        if (answer is not JsonElement { ValueKind: JsonValueKind.Object } patron)
        {
            return null;
        }

        try
        {
            return patron.TryGetProperty("patron_id", out var patronId)
                && patronId.ValueKind == JsonValueKind.Number
                && patronId.TryGetInt32(out var number)
                && MemberId.TryCreate(number, out var memberId)
                && String(patron, "cardnumber") is { Length: > 0 } cardNumber
                && String(patron, "firstname") is { } firstName
                && String(patron, "surname") is { } lastName
                    ? new AddedMember(memberId, cardNumber, firstName, lastName)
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

    private AddMemberGatewayResult CreateFailed(KohaFailure failure, int? statusCode, string? errorCode)
    {
        LogCreateFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode, errorCode);
        return AddMemberGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => AddMemberOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => AddMemberOutcome.Unavailable,
            _ => AddMemberOutcome.InvalidResponse,
        });
    }

    private EnrolmentFeePayment PaymentNotConfirmed(MemberId memberId, KohaFailure failure, int? statusCode, string? errorCode)
    {
        LogPaymentNotConfirmed(memberId.Value, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode, errorCode);
        return EnrolmentFeePayment.NotConfirmed;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha addPatron failed in members.add: {ErrorCode}, Koha status {KohaStatus}, Koha error_code {KohaErrorCode}.")]
    private partial void LogCreateFailure(string errorCode, int? kohaStatus, string? kohaErrorCode);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha addPatronCredit failed in members.add for patron {PatronId}: {ErrorCode}, Koha status {KohaStatus}, " +
            "Koha error_code {KohaErrorCode}. The payment of the enrolment fee is not confirmed.")]
    private partial void LogPaymentNotConfirmed(int patronId, string errorCode, int? kohaStatus, string? kohaErrorCode);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "members.add stopped after Koha created patron {PatronId}, because the caller cancelled. " +
            "The payment of the enrolment fee is not confirmed.")]
    private partial void LogStoppedAfterCreate(int patronId);
}
