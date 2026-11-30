using System.Text.Json;
using Ipm.Domain.Config;

namespace Ipm.Application.Features.Organization.Departments.Common;

/// <summary>Status categories as the query string and the JSON write them (<c>not-started</c>).</summary>
internal static class StatusCategories
{
    public const string Allowed = "not-started أو active أو blocked أو done أو cancelled (مفصولة بفواصل)";

    public static string Key(StatusCategory category) => JsonNamingPolicy.KebabCaseLower.ConvertName(category.ToString());

    /// <summary>The categories of a comma list (empty text: none); null when one of them is unknown.</summary>
    public static List<StatusCategory>? Parse(string? text)
    {
        var result = new List<StatusCategory>();
        foreach (var part in (text ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var found = Enum.GetValues<StatusCategory>().Cast<StatusCategory?>()
                .FirstOrDefault(c => string.Equals(Key(c!.Value), part, StringComparison.OrdinalIgnoreCase));
            if (found is not { } category)
            {
                return null;
            }

            result.Add(category);
        }

        return result;
    }
}
