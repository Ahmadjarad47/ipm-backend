using Ipm.Application.Abstractions.Data;
using Ipm.Application.Common.Exceptions;
using Ipm.Domain.Config;
using Ipm.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Ipm.Application.Features.Config.Workflows.Common;

/// <summary>Spec 15 R12: the rules of the transitions name project roles that exist, a known condition, and each role once per transition.</summary>
internal static class WorkflowRuleChecks
{
    public static async Task EnsureAsync(IApplicationDbContext db, StatusScope scope, IReadOnlyList<WorkflowTransition> transitions, CancellationToken cancellationToken)
    {
        var problems = new Dictionary<string, string[]>();
        var roleIds = transitions.SelectMany(t => t.Rules ?? []).Select(r => r.RoleId).Distinct().ToList();
        var projectRoles = roleIds.Count == 0
            ? []
            : await db.Roles.AsNoTracking().Where(r => roleIds.Contains(r.Id) && r.Scope == RoleScope.Project).Select(r => r.Id).ToListAsync(cancellationToken);

        for (var i = 0; i < transitions.Count; i++)
        {
            var rules = transitions[i].Rules ?? [];
            if (rules.Count == 0)
            {
                continue;
            }

            if (scope != StatusScope.WorkItem)
            {
                problems[$"transitions[{i}].rules"] = ["قواعد الأدوار متاحة لسير عمل الأعمال فقط."];
            }
            else if (rules.Any(r => !projectRoles.Contains(r.RoleId) || !Enum.IsDefined(r.When)))
            {
                problems[$"transitions[{i}].rules"] = ["كل قاعدة تحتاج دوراً موجوداً على مستوى المشروع وشرطاً صالحاً."];
            }
            else if (rules.GroupBy(r => (r.RoleId, r.When)).Any(g => g.Count() > 1))
            {
                problems[$"transitions[{i}].rules"] = ["قاعدة مكررة لنفس الدور والشرط."];
            }
        }

        if (problems.Count > 0)
        {
            throw new ValidationException(problems);
        }
    }
}
