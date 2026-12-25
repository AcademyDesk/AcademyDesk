using System.Text.Json.Serialization;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcademyDesk.Api.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PentaPortalQuestionInput([property: JsonRequired] Guid RequestId, [property: JsonRequired] string Text, string? PreviousKind = null);
public sealed partial class PortalController
{
    private sealed record PortalQuestionAuthority(Guid Actor, Guid Academy, Guid? Student, Guid? Guardian, bool IsGuardian);
    [HttpGet("penta/conversation-readiness"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> PentaConversationReadiness([FromServices] IdentityDbContext identity, [FromServices] IConfiguration config, CancellationToken token) =>
        InPentaPortalAsync(identity, config, token, (user, academy, guardian) => {
            if (!config.GetValue<bool>("Penta:PortalConversationEnabled")) return Task.FromResult<ActionResult>(NotFound());
            AuditPentaPortal(user, academy, academy, "PentaPortalConversationReadiness", "Academy");
            return Task.FromResult<ActionResult>(Ok(new { protocol = PentaPortalQuestionContract.Version, modelConversation = true, readOnly = true }));
        });

    [HttpPost("penta/interpret"), Authorize(AuthenticationSchemes = "Identity.Bearer"), RequestSizeLimit(6 * 1024)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> InterpretPentaPortalQuestion(PentaPortalQuestionInput input, [FromServices] IdentityDbContext identity,
        [FromServices] IConfiguration config, [FromServices] IPentaPortalQuestionPlanner planner, CancellationToken token)
    {
        Response.Headers.CacheControl = "no-store";
        if (!environment.IsEnvironment("Testing") || !config.GetValue<bool>("Penta:Enabled") || !config.GetValue<bool>("Penta:PortalReadsEnabled") ||
            !config.GetValue<bool>("Penta:PortalConversationEnabled")) return NotFound();
        if (input.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > 1000 ||
            input.Text.Any(c => char.IsControl(c) && c is not '\n' and not '\r' and not '\t') ||
            input.PreviousKind is not null && !PentaPortalQuestionContract.ReadKind(input.PreviousKind)) return BadRequest();
        PortalQuestionAuthority? before = null;
        var preflight = await InPentaPortalAsync(identity, config, token, (user, academy, guardian) => {
            before = new(user.Id, academy, user.StudentId, user.GuardianId, guardian);
            AuditPentaPortal(user, academy, academy, "PentaPortalQuestionRequested", "Academy");
            return Task.FromResult<ActionResult>(Ok(new { }));
        });
        if (preflight is not OkObjectResult) return preflight;
        // No domain/Identity transaction or database contents are held across model I/O.
        var result = await planner.InterpretAsync(input.RequestId, input.Text, input.PreviousKind, token);
        return await InPentaPortalAsync(identity, config, token, (user, academy, guardian) => {
            if (before != new PortalQuestionAuthority(user.Id, academy, user.StudentId, user.GuardianId, guardian)) return Task.FromResult<ActionResult>(Forbid());
            if (!PentaPortalQuestionContract.Valid(result.Plan, input.Text, input.PreviousKind))
                return Task.FromResult<ActionResult>(StatusCode(503, new { message = "PENTA could not interpret that question reliably. No records were opened. You can use the Student Portal." }));
            AuditPentaPortal(user, academy, academy, "PentaPortalQuestionInterpreted", "Academy");
            var plan = result.Plan!;
            return Task.FromResult<ActionResult>(Ok(new { protocol = PentaPortalQuestionContract.Version, input.RequestId, plan.Kind, plan.ReadKind, plan.LearnerName, plan.UsePrevious }));
        });
    }
}
