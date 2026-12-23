using System.Text.Json;
using AcademyDesk.Api.Intelligence.Penta;

internal static partial class SqlHarnessEntryPoint
{
    private static string RequiredUnifiedSource(string name)
    {
        var source=Environment.GetEnvironmentVariable(name)??"";
        if (!System.Text.RegularExpressions.Regex.IsMatch(source,"^[0-9a-f]{64}$"))
            throw new InvalidOperationException("Unified live source acknowledgement is required.");
        return source;
    }
    private sealed class NativeInteractiveRoute : IPentaConversationRouter
    {
        internal IPentaConversationRouter Inner=null!;internal string Source="";
        public async Task<PentaRouteOutcome> PlanAsync(JsonElement request,CancellationToken token)
        {
            var result=await Inner.PlanAsync(request,token);
            if(result.Proposal is not null) PentaRequire(result.Runtime is not null&&result.RouteSourceSha256==Source,"Live route source mismatch.");
            return result;
        }
    }
    private sealed class NativeInteractiveQuery : IPentaQueryPlanner
    {
        internal IPentaQueryPlanner Inner=null!;internal string Source="";
        public Task<bool> ReadyAsync(CancellationToken token)=>Inner.ReadyAsync(token);
        public async Task<PentaQueryPlannerOutcome> PlanAsync(JsonElement request,CancellationToken token)
        {
            var result=await Inner.PlanAsync(request,token);
            if(result.Plan is not null) PentaRequire(result.Runtime is not null&&result.QuerySourceSha256==Source,"Live query source mismatch.");
            return result;
        }
    }
}
