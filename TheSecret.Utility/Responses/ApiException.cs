namespace TheSecret.Utility.Responses;

public sealed class ApiException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public static ApiException Missing(string message) => new(404, message);
    public static ApiException Invalid(string message) => new(400, message);
    public static ApiException Conflict(string message) => new(409, message);
}

