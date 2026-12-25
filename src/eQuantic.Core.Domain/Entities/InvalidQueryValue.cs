using Microsoft.AspNetCore.Http;

namespace eQuantic.Core.Domain.Entities;

/// <summary>
/// The refusal of a query string value a collection cannot read. A value that is dropped instead would leave
/// the request with fewer filters than its caller asked for, or with none.
/// </summary>
internal static class InvalidQueryValue
{
    /// <summary>The bad request that names the parameter and the value it was given.</summary>
    /// <param name="key">Key of the query string.</param>
    /// <param name="value">Value that is not valid.</param>
    public static BadHttpRequestException Refuse(string key, string value) =>
        new($"The query string parameter \"{key}\" has a value that is not valid: \"{value}\".",
            StatusCodes.Status400BadRequest);
}
