using System.Data;
using System.Data.Common;
using System.Security.Claims;
using System.Text.Json.Serialization;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AcademyDesk.Api.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PentaPlatformQuestionInput([property: JsonRequired] Guid RequestId, [property: JsonRequired] string Text, string? PreviousKind = null);

public sealed partial class PlatformControlController
{
    [HttpGet("penta/{kind}"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    public Task<ActionResult> PentaPlatformRead(string kind, [FromServices] IdentityDbContext identity,
        [FromServices] IConfiguration config, [FromServices] IHostEnvironment environment, [FromServices] TimeProvider clock,
        CancellationToken token)
    {
        Response.Headers.CacheControl = "no-store";
        if (!PentaPlatformQuestionContract.ReadsEnabled(config, environment) ||
            kind != "readiness" && !PentaPlatformQuestionContract.ReadKind(kind)) return Task.FromResult<ActionResult>(NotFound());

        return InPentaPlatformScopeAsync(identity, async actor => {
            if (kind == "readiness")
                return PentaPlatformQuestionContract.ConversationEnabled(config, environment)
                    ? Ok(new { protocol = "platform-reads.v1", scope = "PlatformOwner", conversationProtocol = PentaPlatformQuestionContract.Protocol })
                    : Ok(new { protocol = "platform-reads.v1", scope = "PlatformOwner" });
            return Ok(await BuildPentaPlatformReadAsync(kind, actor, clock, token));
        }, token);
    }

    [HttpPost("penta/question"), Authorize(AuthenticationSchemes = "Identity.Bearer"), RequestSizeLimit(6 * 1024)]
    public async Task<ActionResult> PentaPlatformQuestion(PentaPlatformQuestionInput input, [FromServices] IdentityDbContext identity,
        [FromServices] IConfiguration config, [FromServices] IHostEnvironment environment, [FromServices] TimeProvider clock,
        [FromServices] IPentaPlatformQuestionPlanner planner, CancellationToken token)
    {
        Response.Headers.CacheControl = "no-store";
        if (!PentaPlatformQuestionContract.ConversationEnabled(config, environment)) return NotFound();
        if (input.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > 1000 ||
            input.Text.Any(c => char.IsControl(c) && c is not '\r' and not '\n' and not '\t') ||
            input.PreviousKind is not null && !PentaPlatformQuestionContract.ReadKind(input.PreviousKind)) return BadRequest();

        var preflight = await InPentaPlatformScopeAsync(identity, actor => {
            AuditPentaPlatform(actor, "PentaPlatformQuestionRequested", clock.GetUtcNow().UtcDateTime);
            return Task.FromResult<ActionResult>(Ok());
        }, token);
        if (preflight is not OkResult) return preflight;

        // Identity and domain transactions end before inference. The result is read only after a fresh authority check.
        var kind = await planner.InterpretAsync(input.RequestId, input.Text, input.PreviousKind, token);
        return await InPentaPlatformScopeAsync(identity, async actor => {
            if (!PentaPlatformQuestionContract.Valid(kind, input.PreviousKind)) return PlatformQuestionUnavailable();
            var readKind = kind == "repeat" ? input.PreviousKind : kind;
            var result = PentaPlatformQuestionContract.ReadKind(readKind)
                ? await BuildPentaPlatformReadAsync(readKind!, actor, clock, token) : null;
            AuditPentaPlatform(actor, "PentaPlatformQuestionInterpreted", clock.GetUtcNow().UtcDateTime);
            return Ok(new { protocol = PentaPlatformQuestionContract.Protocol, input.RequestId, kind, result });
        }, token);
    }

    private async Task<ActionResult> InPentaPlatformScopeAsync(IdentityDbContext identity, Func<ApplicationUser, Task<ActionResult>> work,
        CancellationToken token)
    {
        try
        {
            var stamp = User.FindFirstValue(users.Options.ClaimsIdentity.SecurityStampClaimType);
            if (!Guid.TryParse(users.GetUserId(User), out var id) || string.IsNullOrEmpty(stamp)) return Forbid();
            var connection = AcademyIdentityTransaction.Validate(db, identity);
            identity.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            await using var linked = await AcademyIdentityTransaction.EnlistAsync(db, identity, transaction, connection, token);
            var actor = await identity.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token);
            if (actor is not { IsActive: true, IsPlatformOwner: true } || actor.SecurityStamp != stamp) return Forbid();

            var result = await work(actor);
            if (result is OkObjectResult or OkResult)
            {
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
            }
            return result;
        }
        catch (Exception error) when (error is DbException or DbUpdateException or InvalidOperationException)
        {
            return PlatformQuestionUnavailable();
        }
    }

    private ActionResult PlatformQuestionUnavailable() =>
        StatusCode(503, new { message = "PENTA could not verify platform records. Open Manual Platform Control." });

    private async Task<object> BuildPentaPlatformReadAsync(string kind, ApplicationUser actor, TimeProvider clock, CancellationToken token)
    {
        var asOfUtc = clock.GetUtcNow().UtcDateTime;
        var (metrics, action) = kind switch
        {
            "health" => (await ReadPentaHealthAsync(token), "PentaPlatformHealthRead"),
            "onboarding" => (await ReadPentaOnboardingAsync(token), "PentaPlatformOnboardingRead"),
            "support" => (await ReadPentaSupportAsync(token), "PentaPlatformSupportRead"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        AuditPentaPlatform(actor, action, asOfUtc);
        return new { scope = "PlatformOwner", kind, asOfUtc, metrics, sourcePath = "/platform/control" };
    }

    private void AuditPentaPlatform(ApplicationUser actor, string action, DateTime occurredAtUtc) => db.PlatformAuditEntries.Add(new PlatformAuditEntry {
        ActorUserId = actor.Id, ActorName = actor.DisplayName, EntityType = "Platform", Action = action, OccurredAtUtc = occurredAtUtc
    });

    private async Task<object> ReadPentaHealthAsync(CancellationToken token)
    {
        var maintenance = await db.PlatformSettings.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc ?? x.CreatedAtUtc)
            .ThenByDescending(x => x.Id).Select(x => (bool?)x.MaintenanceMode).FirstOrDefaultAsync(token);
        return new { api = "Operational", database = "Operational", maintenanceMode = maintenance ?? false };
    }

    private async Task<object> ReadPentaOnboardingAsync(CancellationToken token)
    {
        var academies = db.Academies.AsNoTracking();
        var profiles = db.TenantOnboardingProfiles.AsNoTracking().Where(x => academies.Any(a => a.Id == x.AcademyId));
        return new
        {
            academyCount = await academies.CountAsync(token),
            withProfile = await profiles.Select(x => x.AcademyId).Distinct().CountAsync(token),
            inProgress = await profiles.Where(x => x.Status == "InProgress").Select(x => x.AcademyId).Distinct().CountAsync(token),
            completed = await profiles.Where(x => x.Status == "Completed").Select(x => x.AcademyId).Distinct().CountAsync(token),
        };
    }

    private async Task<object> ReadPentaSupportAsync(CancellationToken token)
    {
        var open = db.PlatformSupportCases.AsNoTracking().Where(x => x.Status != "Resolved" && x.Status != "Closed");
        return new
        {
            open = await open.CountAsync(token),
            highOrUrgent = await open.CountAsync(x => x.Priority == "High" || x.Priority == "Urgent", token),
        };
    }
}
