using System.Data;
using System.Security.Claims;
using AcademyDesk.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace AcademyDesk.Api.Intelligence.Penta;

public sealed record PentaTaskReferenceChoice(Guid Id, string Label);
public sealed record PentaTaskReferences(string Entity, IReadOnlyList<PentaTaskReferenceChoice> Options, bool HasMore);

public sealed partial class PentaTaskConversations
{
    internal async Task<PentaConversationOutcome> ReferencesAsync(ClaimsPrincipal principal, Guid academy, string entity, string? query, CancellationToken token)
    {
        if (!access.ResultCoordinationEnabled) return new(404);
        if (!db.Database.IsSqlServer()) return new(503);
        if (entity is not ("course" or "branch" or "teacher") || query?.Length > 80 || query?.Any(char.IsControl) == true) return new(400);
        var connection = AcademyIdentityTransaction.Validate(db, identity);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await using var linked = await AcademyIdentityTransaction.EnlistAsync(db, identity, tx, connection, token);
        await Lock(academy, token);
        var authority = await access.ResolveAsync(principal, academy, token);
        var tool = entity switch { "course" => PentaTaskCatalog.BatchCreate, "branch" => PentaOnboardingFields.Tool, _ => PentaTeacherCreationFields.Tool };
        if (authority is null || !authority.Tools.Contains(tool)) return new(403);
        var term = query?.Trim() ?? "";
        var rows = entity switch {
            "course" => await db.Courses.AsNoTracking().Where(x => x.AcademyId == academy && x.IsActive && x.Name.Contains(term))
                .OrderBy(x => x.Name).ThenBy(x => x.Id).Take(21).Select(x => new PentaTaskReferenceChoice(x.Id, x.Name)).ToArrayAsync(token),
            "branch" => await db.Branches.AsNoTracking().Where(x => x.AcademyId == academy && x.IsActive && x.Name.Contains(term))
                .OrderBy(x => x.Name).ThenBy(x => x.Id).Take(21).Select(x => new PentaTaskReferenceChoice(x.Id, x.Name)).ToArrayAsync(token),
            _ => await db.Teachers.AsNoTracking().Where(x => x.AcademyId == academy && x.IsActive && (x.FirstName + " " + x.LastName).Contains(term))
                .OrderBy(x => x.FirstName).ThenBy(x => x.Id).Take(21).Select(x => new PentaTaskReferenceChoice(x.Id, x.FirstName + " " + x.LastName)).ToArrayAsync(token) };
        Audit(academy, authority.ActorId, Guid.Empty, Guid.Empty, "ReferencesRead");
        await db.SaveChangesAsync(token); await tx.CommitAsync(token);
        return new(200, new PentaTaskReferences(entity, rows.Take(20).ToArray(), rows.Length > 20));
    }
}
