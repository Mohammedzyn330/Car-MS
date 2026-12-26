namespace Fems.Api.ErrorHandling;

/// <summary>Stable codes the frontend translates into Arabic and English messages.</summary>
public static class ErrorCodes
{
    public const string Unexpected = "unexpected_error";
    public const string BadRequest = "bad_request";
    public const string NotFound = "not_found";
    public const string Forbidden = "forbidden";
    public const string InvalidCredentials = "invalid_credentials";
    public const string WrongPassword = "wrong_password";
    public const string AccountLocked = "account_locked";
    public const string AccountDeactivated = "account_deactivated";
    public const string TooManyRequests = "too_many_requests";
}
