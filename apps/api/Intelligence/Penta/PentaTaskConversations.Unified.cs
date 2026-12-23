using System.Security.Claims;
namespace AcademyDesk.Api.Intelligence.Penta;

public sealed partial class PentaTaskConversations
{
    private async Task<bool> SharedCurrent(Guid academy, PentaSharedContext? state, IReadOnlySet<string> tools, CancellationToken token)
    {
        if (!PentaSharedConversation.Valid(state)) return false;
        return state is null || await QueryCurrent(academy, state.Query, tools, token);
    }
    private async Task<bool> QueryCurrent(Guid academy, PentaQueryContext context, IReadOnlySet<string> tools, CancellationToken token) =>
        (context.Entity is null || tools.Contains(PentaQueryContract.Tool(context.Entity, "search"))) &&
        await queryReader.CurrentAsync(academy, context, token);
    private async Task<bool> SharedReceiptCurrent(ClaimsPrincipal principal, Guid academy, PentaSharedContext? state,
        PentaQueryTurnReceipt? query, CancellationToken token)
    {
        if (state is null && query is null) return true;
        var current = await queryAccess.ResolveAsync(principal, academy, token);
        return current is not null && await SharedCurrent(academy, state, current.Tools, token) &&
            (query is null || await QueryCurrent(academy, query.Context, current.Tools, token));
    }
}
