using System.Globalization;
using System.Text.Json;

namespace Ipm.Domain.Config;

/// <summary>
/// Spec 14 R4: the values of the project fields, checked against their definitions. Like the work item fields (part 05 R5), with
/// multiple values (an array without duplicates) for the select and user fields that allow them.
/// </summary>
public static class ProjectFieldValues
{
    public const int TextMaxLength = 2000;

    /// <summary>Drops nulls, blank strings and empty arrays: «no value».</summary>
    public static Dictionary<string, JsonElement> Normalize(IReadOnlyDictionary<string, JsonElement>? values)
    {
        var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var (key, value) in values ?? new Dictionary<string, JsonElement>())
        {
            var empty = value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
                || (value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(value.GetString()))
                || (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 0);
            if (!empty)
            {
                result[key] = value.Clone();
            }
        }

        return result;
    }

    /// <summary>
    /// Every problem as (path, Arabic message). A key without an active definition is refused, unless the project already holds that
    /// value (a field switched off or deleted later keeps what was saved).
    /// </summary>
    public static IReadOnlyList<(string Path, string Message)> Validate(
        IReadOnlyList<ProjectField> definitions, IReadOnlyDictionary<string, JsonElement> values, IReadOnlyDictionary<string, JsonElement>? existing)
    {
        var problems = new List<(string, string)>();
        var active = definitions.Where(d => d.IsActive).ToList();
        foreach (var definition in active.Where(d => d.IsRequired && !values.ContainsKey(d.Key)))
        {
            problems.Add(($"fields.{definition.Key}", $"الحقل «{definition.Label}» مطلوب."));
        }

        foreach (var (key, value) in values)
        {
            var definition = active.Find(d => d.Key == key);
            if (definition is null)
            {
                var kept = existing is not null && existing.TryGetValue(key, out var old) && old.GetRawText() == value.GetRawText();
                if (!kept)
                {
                    problems.Add(($"fields.{key}", $"الحقل «{key}» غير معرّف للمشاريع."));
                }

                continue;
            }

            if (Check(definition, value) is { } message)
            {
                problems.Add(($"fields.{key}", message));
            }
        }

        return problems;
    }

    /// <summary>The user ids the user fields point to, so the handler checks they exist.</summary>
    public static IReadOnlyList<Guid> UserIds(IReadOnlyList<ProjectField> definitions, IReadOnlyDictionary<string, JsonElement> values) =>
    [
        .. definitions.Where(d => d.Type == FieldType.User && values.ContainsKey(d.Key))
            .SelectMany(d => Strings(values[d.Key]))
            .Select(s => Guid.TryParse(s, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct(),
    ];

    /// <summary>The option values a project uses for one select field (R5: those cannot be removed).</summary>
    public static IEnumerable<string> Strings(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => [value.GetString()!],
        JsonValueKind.Array => value.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!),
        _ => [],
    };

    private static string? Check(ProjectField field, JsonElement value)
    {
        if (field.IsMultiple)
        {
            if (value.ValueKind != JsonValueKind.Array)
            {
                return $"قيمة الحقل «{field.Label}» يجب أن تكون قائمة.";
            }

            var items = value.EnumerateArray().ToList();
            if (items.Exists(i => i.ValueKind != JsonValueKind.String))
            {
                return $"قيم الحقل «{field.Label}» يجب أن تكون نصوصاً.";
            }

            var texts = items.Select(i => i.GetString()!).ToList();
            if (texts.Distinct(StringComparer.Ordinal).Count() != texts.Count)
            {
                return $"قيم الحقل «{field.Label}» مكررة.";
            }

            return texts.Select(t => CheckOne(field, t)).FirstOrDefault(m => m is not null);
        }

        return field.Type switch
        {
            FieldType.Text => value.ValueKind != JsonValueKind.String ? Wrong(field, "نصاً")
                : value.GetString()!.Length > TextMaxLength ? $"الحقل «{field.Label}» لا يزيد على {TextMaxLength} حرفاً." : null,
            FieldType.Number => CheckNumber(field, value),
            FieldType.Date => value.ValueKind == JsonValueKind.String && IsDate(value.GetString()!) ? null : Wrong(field, "تاريخاً بصيغة yyyy-MM-dd"),
            FieldType.Boolean => value.ValueKind is JsonValueKind.True or JsonValueKind.False ? null : Wrong(field, "قيمة منطقية"),
            FieldType.Select or FieldType.User => value.ValueKind == JsonValueKind.String ? CheckOne(field, value.GetString()!) : Wrong(field, "نصاً"),
            _ => null,
        };
    }

    private static string? CheckOne(ProjectField field, string text) => field.Type switch
    {
        FieldType.Select => field.Options.Exists(o => o.Value == text) ? null : $"قيمة الحقل «{field.Label}» ليست من الخيارات المتاحة.",
        FieldType.User => Guid.TryParse(text, out _) ? null : Wrong(field, "معرّف مستخدم"),
        _ => null,
    };

    private static string? CheckNumber(ProjectField field, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var number))
        {
            return Wrong(field, "رقماً");
        }

        if (field.Min is { } min && number < min)
        {
            return $"قيمة الحقل «{field.Label}» لا تقل عن {min.ToString(CultureInfo.InvariantCulture)}.";
        }

        return field.Max is { } max && number > max ? $"قيمة الحقل «{field.Label}» لا تزيد على {max.ToString(CultureInfo.InvariantCulture)}." : null;
    }

    private static bool IsDate(string text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static string Wrong(ProjectField field, string expected) => $"قيمة الحقل «{field.Label}» يجب أن تكون {expected}.";
}
