using System.Text.Json;
using Ipm.Application.Abstractions.Data;
using Ipm.Application.Common.Exceptions;
using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Projects.Projects.Common;

/// <summary>Spec 14 R4: project field values against the definitions, with the user fields checked against the users table.</summary>
internal static class ProjectFieldChecks
{
    /// <summary>Throws a validation error with the path of every problem (<c>fields.department</c>). Returns the normalized values.</summary>
    public static async Task<Dictionary<string, JsonElement>> EnsureAsync(
        IApplicationDbContext db, IReadOnlyDictionary<string, JsonElement>? values, IReadOnlyDictionary<string, JsonElement>? existing,
        CancellationToken cancellationToken)
    {
        var definitions = await db.ProjectFields.AsNoTracking().ToListAsync(cancellationToken);
        var normalized = ProjectFieldValues.Normalize(values);
        var problems = ProjectFieldValues.Validate(definitions, normalized, existing).ToList();

        var userIds = ProjectFieldValues.UserIds(definitions.Where(d => d.IsActive).ToList(), normalized);
        if (userIds.Count > 0)
        {
            var found = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).Select(u => u.Id).ToListAsync(cancellationToken);
            foreach (var definition in definitions.Where(d => d.IsActive && d.Type == FieldType.User && normalized.ContainsKey(d.Key)))
            {
                var missing = ProjectFieldValues.Strings(normalized[definition.Key])
                    .Any(s => Guid.TryParse(s, out var id) && !found.Contains(id));
                if (missing)
                {
                    problems.Add(($"fields.{definition.Key}", $"المستخدم المختار في الحقل «{definition.Label}» غير موجود."));
                }
            }
        }

        if (problems.Count > 0)
        {
            throw new ValidationException(problems.GroupBy(p => p.Path, p => p.Message).ToDictionary(g => g.Key, g => g.Distinct().ToArray()));
        }

        return normalized;
    }
}
