using System.Net;
using System.Text;
using System.Text.Json;

namespace AcademyDesk.Api.Intelligence.Penta;

public sealed record PentaAttendanceQuestionPlan(string Kind,string? BatchName,string? LearnerName,string? StatusQuote,
    string? NotesQuote,string? SessionHint,string? ClearNotesQuote);
public sealed record PentaAttendanceQuestionOutcome(PentaAttendanceQuestionPlan? Plan,string? Error=null,
    MiniRuntimeIdentity? Runtime=null,string? Source=null,string? Prompt=null);
public interface IPentaAttendanceQuestionPlanner
{
    Task<PentaAttendanceQuestionOutcome> InterpretAsync(Guid request,string text,string? expected,CancellationToken token);
    Task<PentaTeacherWorkspaceIntent?> RouteWorkspaceAsync(Guid request, string text, CancellationToken token) =>
        Task.FromResult<PentaTeacherWorkspaceIntent?>(null);
}
public static class PentaAttendanceQuestionContract
{
    public const string Version="academy-attendance-question.v1";
    public static bool Expected(string? value)=>value is null or "batch_name" or "learner_name" or "attendance";
    public static string? Status(string? quote)=>quote?.ToLowerInvariant() switch {
        "present" or "here" or "attended" or "was here" or "is here" or "attended the lesson"=>"Present",
        "absent" or "not here" or "was not here" or "wasn't here" or "did not attend" or "didn't attend" or "missed" or "missed the lesson"=>"Absent", _=>null };
    public static string? ExplicitNote(string text)
    {
        var match=System.Text.RegularExpressions.Regex.Match(text,@"(?:^|\s)(?:note|notes)\s*:\s*([^\r\n]+)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if(!match.Success)return null;
        var value=match.Groups[1].Value.Trim();
        if(value.Length>=2&&value[0]==value[^1]&&value[0] is '\'' or '"')value=value[1..^1];
        return value.Length>0?value:null;
    }
    public static bool Literal(string text,string value,int max)=>!string.IsNullOrWhiteSpace(value)&&value.Length<=max&&!value.Any(char.IsControl)&&
        Spans(text,value).Any();
    private static IEnumerable<(int Start,int End)> Spans(string text,string value)
    {
        if(value.Length==0)yield break;
        for(var i=text.IndexOf(value,StringComparison.Ordinal);i>=0;i=text.IndexOf(value,i+1,StringComparison.Ordinal))
            if((i==0||!char.IsLetterOrDigit(text[i-1])||!char.IsLetterOrDigit(value[0]))&&
                (i+value.Length==text.Length||!char.IsLetterOrDigit(text[i+value.Length])||!char.IsLetterOrDigit(value[^1])))yield return(i,i+value.Length);
    }
    public static bool Valid(PentaAttendanceQuestionPlan? p,string text)
    {
        if(p is null||p.Kind is not("details" or "clarify" or "unavailable" or "cancel"))return false;
        var values=new[]{p.BatchName,p.LearnerName,p.StatusQuote,p.NotesQuote,p.SessionHint,p.ClearNotesQuote};
        if(p.Kind!="details")return values.All(x=>x is null);
        var note=ExplicitNote(text);if(note is not null&&p.NotesQuote!=note)return false;
        if(new[]{p.BatchName,p.LearnerName,p.StatusQuote,p.SessionHint,p.ClearNotesQuote}.Any(x=>x is not null&&!Literal(text,x,80))||
            p.NotesQuote is not null&&!Literal(text,p.NotesQuote,500))return false;
        if(new[]{p.BatchName,p.LearnerName}.Any(x=>x is not null&&Guid.TryParse(x,out _)))return false;
        var occupied=new[]{p.BatchName,p.LearnerName,p.NotesQuote,note}.Where(x=>x is not null).SelectMany(x=>Spans(text,x!)).ToArray();
        bool Supplied(string[] phrases)=>phrases.Any(phrase=>System.Text.RegularExpressions.Regex.Matches(text,@"(?<!\w)"+System.Text.RegularExpressions.Regex.Escape(phrase)+@"(?!\w)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant)
            .Any(m=>!occupied.Any(span=>span.Start<=m.Index&&m.Index+m.Length<=span.End)));
        if(p.StatusQuote is null&&Supplied(["present","here","attended","was here","is here","attended the lesson","absent","not here","was not here","wasn't here","did not attend","didn't attend","missed","missed the lesson"]))return false;
        if(p.ClearNotesQuote is null&&Supplied(["no note","no notes","remove the note","remove the notes","clear the note","clear the notes"]))return false;
        if(p.StatusQuote is not null) {
            if(Status(p.StatusQuote) is null)return false;
            var names=new[]{p.BatchName,p.LearnerName,p.NotesQuote,note}.Where(x=>x is not null).SelectMany(x=>Spans(text,x!)).ToArray();
            if(!Spans(text,p.StatusQuote).Any(span=>!names.Any(name=>name.Start<=span.Start&&span.End<=name.End)&&
                !System.Text.RegularExpressions.Regex.IsMatch(text[Math.Max(0,span.Start-30)..span.Start],
                    @"(?:^|\W)(?:not|never|wasn't|isn't|didn't)\s+$",System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant)))return false;
        }
        return p.ClearNotesQuote is null || p.NotesQuote is null&&p.ClearNotesQuote.ToLowerInvariant() is
            "no note" or "no notes" or "remove the note" or "remove the notes" or "clear the note" or "clear the notes";
    }
}
public sealed partial class PentaAttendanceQuestionPlanner(HttpClient http,IConfiguration config,IHostEnvironment environment):IPentaAttendanceQuestionPlanner
{
    private Uri? Endpoint=>environment.IsEnvironment("Testing")&&config.GetValue<bool>("Penta:Enabled")&&
        config.GetValue<bool>("Penta:TeacherAttendanceEnabled")&&config.GetValue<bool>("Penta:TeacherAttendanceConversationEnabled")&&
        Uri.TryCreate(config["Penta:TeacherAttendanceConversation:BaseUrl"],UriKind.Absolute,out var uri)&&uri.Scheme=="http"&&uri.Host=="127.0.0.1"&&
        uri.AbsolutePath=="/"&&uri.UserInfo==""&&uri.Query==""&&uri.Fragment==""?uri:null;
    public async Task<PentaAttendanceQuestionOutcome> InterpretAsync(Guid request,string text,string? expected,CancellationToken token)
    {
        if(Endpoint is not{} endpoint)return new(null,"Disabled");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(125));
        try {
            using var message=new HttpRequestMessage(HttpMethod.Post,new Uri(endpoint,"v1/teacher-attendance/interpret")) {
                Content=new StringContent(JsonSerializer.Serialize(new{contract=PentaAttendanceQuestionContract.Version,request_ref=request.ToString("D"),text,expected_field=expected}),Encoding.UTF8,"application/json") };
            message.Headers.Accept.ParseAdd("application/json");message.Headers.AcceptEncoding.ParseAdd("identity");
            using var response=await http.SendAsync(message,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
            if(response.StatusCode!=HttpStatusCode.OK||!response.Headers.TryGetValues("X-Penta-Attendance-Contract",out var versions)||
                !versions.SequenceEqual(new[]{PentaAttendanceQuestionContract.Version}))return new(null,"Unavailable");
            var runtime=MiniRuntimeIdentity.FromHeaders(response.Headers);var source=Hash(response,"X-Penta-Attendance-Source");var prompt=Hash(response,"X-Penta-Attendance-Prompt");
            if(runtime is null||source is null||prompt is null)return new(null,"RuntimeIdentityFailed");
            var value=await PentaMiniProvider.BoundedJsonAsync(response.Content,timeout.Token,4096);
            if(value.ValueKind!=JsonValueKind.Object||!value.EnumerateObject().Select(x=>x.Name).Order().SequenceEqual(new[]{"batch_name","clear_notes_quote","contract","kind","learner_name","notes_quote","request_ref","session_hint","status_quote"})||
                value.GetProperty("contract").GetString()!=PentaAttendanceQuestionContract.Version||value.GetProperty("request_ref").GetString()!=request.ToString("D"))return new(null,"SchemaFailed");
            var p=new PentaAttendanceQuestionPlan(value.GetProperty("kind").GetString()!,value.GetProperty("batch_name").GetString(),value.GetProperty("learner_name").GetString(),
                value.GetProperty("status_quote").GetString(),value.GetProperty("notes_quote").GetString(),value.GetProperty("session_hint").GetString(),value.GetProperty("clear_notes_quote").GetString());
            return PentaAttendanceQuestionContract.Valid(p,text)?new(p,Runtime:runtime,Source:source,Prompt:prompt):new(null,"SchemaFailed");
        }catch(Exception e)when(e is HttpRequestException or IOException or OperationCanceledException or JsonException or InvalidOperationException or KeyNotFoundException)
        {return new(null,e is OperationCanceledException?"Timeout":"Unavailable");}
    }
    private static string? Hash(HttpResponseMessage r,string name)=>r.Headers.TryGetValues(name,out var values)&&values.Count()==1&&values.Single().Length==64&&
        values.Single().All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f')?values.Single():null;
}
