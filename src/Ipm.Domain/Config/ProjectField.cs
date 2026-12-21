using System.Text.RegularExpressions;
using Ipm.Domain.Common;

namespace Ipm.Domain.Config;

/// <summary>
/// Spec 14.2: an administrator-defined field every project has (OpenProject's project attributes). Values live on the project
/// (<c>projects.fields</c>). <see cref="Key"/> and <see cref="Type"/> never change (R5); a field is switched off, never deleted.
/// </summary>
public sealed partial class ProjectField : AuditableEntity
{
    public const int KeyMaxLength = 31;
    public const int LabelMaxLength = 100;
    public const int HintMaxLength = 200;
    public const int MaxOptions = 100;

    private ProjectField() { }

    private ProjectField(Guid id) : base(id) { }

    public string Key { get; private set; } = string.Empty;

    public string Label { get; private set; } = string.Empty;

    public FieldType Type { get; private set; }

    /// <summary>Only for <see cref="FieldType.Select"/> and <see cref="FieldType.User"/>: the value is an array.</summary>
    public bool IsMultiple { get; private set; }

    public bool IsRequired { get; private set; }

    public Guid? SectionId { get; private set; }

    public int SortOrder { get; private set; }

    public List<FieldOption> Options { get; private set; } = [];

    public string? Hint { get; private set; }

    public decimal? Min { get; private set; }

    public decimal? Max { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>
    /// Spec 16 R11: only for a <see cref="FieldType.User"/> field. Everyone chosen in the field becomes a member of the project with this
    /// project role (or gets it as an extra role). The role itself (project scope, within the caller's permissions) is checked by the handler.
    /// </summary>
    public Guid? GrantsRoleId { get; private set; }

    /// <summary>Spec 16 R11.</summary>
    public Result SetGrantsRole(Guid? roleId)
    {
        if (roleId is not null && Type != FieldType.User)
        {
            return ProjectFieldErrors.GrantsRoleInvalid("الدور يُعطى من حقل نوعه مستخدم فقط.");
        }

        GrantsRoleId = roleId;
        return Result.Success();
    }

    public static bool IsValidKey(string key) => KeyPattern().IsMatch(key);

    public static Result<ProjectField> Create(
        string key, string label, FieldType type, bool isMultiple, bool isRequired, Guid? sectionId, int sortOrder,
        IReadOnlyList<FieldOption>? options, string? hint, decimal? min, decimal? max, bool isActive, Guid? id = null)
    {
        var normalized = key.Trim().ToLowerInvariant();
        if (!IsValidKey(normalized))
        {
            return ProjectFieldErrors.KeyInvalid;
        }

        if (!Enum.IsDefined(type))
        {
            return ProjectFieldErrors.Invalid("نوع الحقل غير مسموح.");
        }

        var field = id is { } fixedId ? new ProjectField(fixedId) : new ProjectField();
        field.Key = normalized;
        field.Type = type;
        var updated = field.Update(label, isMultiple, isRequired, sectionId, sortOrder, options, hint, min, max, isActive);
        return updated.IsFailure ? updated.Error : field;
    }

    /// <summary>R5: everything but the key and the type. Removing an option that projects use is checked by the handler.</summary>
    public Result Update(
        string label, bool isMultiple, bool isRequired, Guid? sectionId, int sortOrder,
        IReadOnlyList<FieldOption>? options, string? hint, decimal? min, decimal? max, bool isActive)
    {
        var trimmed = label.Trim();
        if (trimmed.Length is 0 or > LabelMaxLength)
        {
            return ProjectFieldErrors.Invalid($"اسم الحقل مطلوب ولا يزيد على {LabelMaxLength} حرفاً.");
        }

        if (isMultiple && Type is not (FieldType.Select or FieldType.User))
        {
            return ProjectFieldErrors.Invalid("القيم المتعددة متاحة لحقول الاختيار والمستخدم فقط.");
        }

        if (hint is { Length: > HintMaxLength })
        {
            return ProjectFieldErrors.Invalid($"النص الإرشادي لا يزيد على {HintMaxLength} حرفاً.");
        }

        if (sortOrder < 0)
        {
            return ProjectFieldErrors.Invalid("ترتيب العرض عدد صحيح غير سالب.");
        }

        if (min is { } low && max is { } high && low > high)
        {
            return ProjectFieldErrors.Invalid("الحد الأعلى يجب ألا يقل عن الحد الأدنى.");
        }

        List<FieldOption> cleaned = [];
        if (Type == FieldType.Select)
        {
            var list = options ?? [];
            if (list.Count is 0 or > MaxOptions)
            {
                return ProjectFieldErrors.Invalid($"حقل الاختيار يتطلب من خيار واحد إلى {MaxOptions} خيار.");
            }

            var values = new HashSet<string>(StringComparer.Ordinal);
            foreach (var option in list)
            {
                if (string.IsNullOrWhiteSpace(option.Value) || string.IsNullOrWhiteSpace(option.Label))
                {
                    return ProjectFieldErrors.Invalid("قيمة الخيار واسمه مطلوبان.");
                }

                if (!values.Add(option.Value.Trim()))
                {
                    return ProjectFieldErrors.Invalid($"قيمة الخيار «{option.Value}» مكررة.");
                }

                cleaned.Add(new FieldOption(option.Value.Trim(), option.Label.Trim()));
            }
        }

        Label = trimmed;
        IsMultiple = isMultiple;
        IsRequired = isRequired;
        SectionId = sectionId;
        SortOrder = sortOrder;
        Options = cleaned;
        Hint = string.IsNullOrWhiteSpace(hint) ? null : hint.Trim();
        Min = Type == FieldType.Number ? min : null;
        Max = Type == FieldType.Number ? max : null;
        IsActive = isActive;
        return Result.Success();
    }

    public Result EnsureKeyAndTypeUnchanged(string? key, FieldType? type) =>
        (key is null || string.Equals(key.Trim(), Key, StringComparison.OrdinalIgnoreCase)) && (type is null || type == Type)
            ? Result.Success()
            : ProjectFieldErrors.KeyOrTypeImmutable;

    [GeneratedRegex("^[a-z][a-z0-9_]{1,30}$")]
    private static partial Regex KeyPattern();
}
