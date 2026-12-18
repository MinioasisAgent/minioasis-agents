namespace Minioasis.Application.Shared.Errors;

/// <summary>
/// The one error of a request that does not have the form of the contract, whatever its feature: a body that is not
/// valid JSON, is not a JSON object, or holds a field of the wrong type, a required field that is missing, or a value
/// that the contract does not allow and that no field error names. Api answers a body that it cannot bind with the
/// same error.
/// </summary>
public static class RequestErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("invalid_request", ApplicationErrorCategory.Validation);
}
