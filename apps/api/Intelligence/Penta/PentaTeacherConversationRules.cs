using AcademyDesk.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace AcademyDesk.Api.Intelligence.Penta;

// Shared narrow conversational validation. Neither authority nor a Manual
// uniqueness rule; both guided and compound flows keep their own host gates.
internal static class PentaTeacherConversationRules
{
    internal static async Task<(int Status, string Error)?> ValidateAsync(AcademyDeskDbContext db,
        Guid academy, string payload, CancellationToken token)
    {
        if (!PentaTeacherCreationFields.TryRead(payload, out var request) || !PentaTeacherCreationFields.HasRequiredFields(payload))
            return (400, "Complete the teacher first and last name before review.");
        if (request!.BranchId is { } branch && !await db.Branches.AsNoTracking().AnyAsync(x => x.Id == branch && x.AcademyId == academy, token))
            return (400, "The selected branch does not belong to this academy.");
        // Conservative hold includes inactive records; never auto-merge people
        // or reveal a foreign academy's potential match.
        var first = request.FirstName.Trim().ToUpperInvariant(); var last = request.LastName.Trim().ToUpperInvariant();
        var email = request.Email?.Trim().ToUpperInvariant();
        if (await db.Teachers.AsNoTracking().AnyAsync(x => x.AcademyId == academy &&
            (x.FirstName.Trim().ToUpper() == first && x.LastName.Trim().ToUpper() == last ||
             email != null && email != "" && x.Email != null && x.Email.Trim().ToUpper() == email), token))
            return (409, "A possible matching teacher already exists. Review existing records in the manual workspace before creating another.");
        return null;
    }
}
