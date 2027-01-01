using System.Net;
using System.Text.Json;
using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AcademyDesk.Api.Tests;

public sealed class PentaAttendanceQuestionTests
{
    private sealed class Environment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "QA";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> call) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        { Calls++; return call(request); }
    }
    private static readonly Guid Ref = Guid.Parse("00000000-1111-4111-8111-111111111111");
    private static string Wire(string? learner="Riya Menon",string? status="was not here") =>
        JsonSerializer.Serialize(new{contract=PentaAttendanceQuestionContract.Version,request_ref=Ref.ToString("D"),kind="details",
            batch_name="Guitar Foundations",learner_name=learner,status_quote=status,notes_quote=(string?)null,session_hint=(string?)null,clear_notes_quote=(string?)null});
    private static HttpResponseMessage Reply(string? body = null)
    {
        var reply = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body ?? Wire(), System.Text.Encoding.UTF8, "application/json") };
        reply.Headers.Add("X-Penta-Attendance-Contract", PentaAttendanceQuestionContract.Version);
        reply.Headers.Add("X-Penta-Attendance-Source", new string('a', 64));
        reply.Headers.Add("X-Penta-Attendance-Prompt", new string('b', 64));
        reply.Headers.Add(MiniRuntimeIdentity.HeaderName, JsonSerializer.Serialize(new MiniRuntimeIdentity("0.1.14", "planner-1.0",
            PentaMiniTools.ProtocolVersion, new('c',64),new('c',64),new('c',64),new('c',64),new('c',64),new('c',64))));
        return reply;
    }
    private static PentaAttendanceQuestionPlanner Planner(Handler handler, string environment = "Testing", string url = "http://127.0.0.1:49100/", bool enabled = true,
        bool workspace = false) =>
        new(new HttpClient(handler), new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            ["Penta:Enabled"]="true", ["Penta:TeacherAttendanceEnabled"]="true", ["Penta:TeacherAttendanceConversationEnabled"]=enabled.ToString(),
            ["Penta:TeacherAttendanceConversation:BaseUrl"]=url, ["Penta:TeacherWorkspaceReadsEnabled"]=workspace.ToString() }).Build(), new Environment(environment));

    [Theory]
    [InlineData("valid")]
    [InlineData("correlation")]
    [InlineData("invented")]
    [InlineData("extra")]
    [InlineData("write")]
    [InlineData("flag")]
    public async Task Teacher_workspace_routes_only_bounded_current_text(string variant)
    {
        const string text = "Who is in Robotics A?";
        var handler = new Handler(async request => {
            Assert.Equal("http://127.0.0.1:49100/v1/teacher-workspace/interpret", request.RequestUri!.AbsoluteUri);
            Assert.Null(request.Headers.Authorization);
            using var input = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal(["contract", "request_ref", "text"], input.RootElement.EnumerateObject().Select(x => x.Name).Order());
            Assert.Equal(text, input.RootElement.GetProperty("text").GetString());
            var response = JsonSerializer.Serialize(new {
                contract = PentaTeacherWorkspaceIntent.Protocol,
                request_ref = variant == "correlation" ? Guid.NewGuid() : Ref,
                kind = variant == "write" ? "confirm" : "roster",
                batch_name = variant == "invented" ? "Invented" : "Robotics A"
            });
            if (variant == "extra") response = response[..^1] + ",\"role\":\"Admin\"}";
            var reply = Reply(response);
            reply.Headers.Add("X-Penta-Teacher-Contract", PentaTeacherWorkspaceIntent.Protocol);
            reply.Headers.Add("X-Penta-Teacher-Source", new string('a', 64));
            reply.Headers.Add("X-Penta-Teacher-Prompt", new string('b', 64));
            return reply;
        });
        var result = await Planner(handler, workspace: variant != "flag").RouteWorkspaceAsync(Ref, text, default);
        Assert.Equal(variant == "valid" ? new PentaTeacherWorkspaceIntent("roster", "Robotics A") : null, result);
        Assert.Equal(variant == "flag" ? 0 : 1, handler.Calls);
    }

    private const string Text="Riya Menon was not here in Guitar Foundations.";
    private static PentaAttendanceQuestionPlan Plan()=>new("details","Guitar Foundations","Riya Menon","was not here",null,null,null);
    [Fact] public void Only_current_literal_details_are_accepted_without_defaulting_status() {
        Assert.True(PentaAttendanceQuestionContract.Valid(Plan(),Text));
        Assert.True(PentaAttendanceQuestionContract.Valid(Plan() with{StatusQuote=null},"Riya Menon in Guitar Foundations."));
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan() with{LearnerName="Invented"},Text));
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan() with{LearnerName="Riya M"},Text));
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan() with{StatusQuote="here"},Text));
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan() with{SessionHint="tomorrow"},Text));
    }
    [Fact] public void Explicit_mark_and_note_removal_cannot_be_silently_dropped() {
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan() with{StatusQuote=null},Text));
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan(),Text+" No note"));
    }
    [Theory][InlineData("present","Present")][InlineData("here","Present")][InlineData("attended","Present")]
    [InlineData("was here","Present")][InlineData("is here","Present")][InlineData("attended the lesson","Present")]
    [InlineData("absent","Absent")][InlineData("not here","Absent")][InlineData("was not here","Absent")]
    [InlineData("wasn't here","Absent")][InlineData("did not attend","Absent")][InlineData("didn't attend","Absent")]
    [InlineData("missed","Absent")][InlineData("missed the lesson","Absent")]
    public void Status_is_deterministic(string quote,string expected) => Assert.Equal(expected,PentaAttendanceQuestionContract.Status(quote));
    [Fact] public void Name_note_and_negation_are_not_a_positive_mark() {
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan() with{LearnerName="Present Rao",StatusQuote="Present"},"Present Rao in Guitar Foundations"));
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan() with{StatusQuote="Present",NotesQuote="Present"},"Riya Menon in Guitar Foundations. Note: Present"));
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan() with{StatusQuote="present"},"Riya Menon was not present in Guitar Foundations."));
    }
    [Fact] public void Explicit_notes_are_optional_but_cannot_be_omitted_or_changed() {
        var text=Text+" Note: \"Train delay.\"";
        Assert.True(PentaAttendanceQuestionContract.Valid(Plan() with{NotesQuote="Train delay."},text));
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan(),text));
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan(),Text+" Note: "+new string('x',501)));
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan() with{NotesQuote="Train delay"},text));
        Assert.True(PentaAttendanceQuestionContract.Valid(new("details",null,null,null,null,null,"No note"),"No note"));
        Assert.False(PentaAttendanceQuestionContract.Valid(new("details",null,null,null,"No note",null,"No note"),"No note"));
    }
    [Theory][InlineData("clarify")][InlineData("unavailable")][InlineData("cancel")]
    public void Non_details_do_not_patch_the_intake(string kind) {
        Assert.True(PentaAttendanceQuestionContract.Valid(new(kind,null,null,null,null,null,null),Text));
        Assert.False(PentaAttendanceQuestionContract.Valid(Plan() with{Kind=kind},Text));
    }
    [Theory][InlineData("Production","http://127.0.0.1:49100/")][InlineData("Testing","https://127.0.0.1/")]
    [InlineData("Testing","http://localhost/")][InlineData("Testing","http://example.invalid/")]
    [InlineData("Testing","http://127.0.0.1/path")][InlineData("Testing","http://user@127.0.0.1/")]
    [InlineData("Testing","http://127.0.0.1/?q=x")][InlineData("Testing","http://127.0.0.1/#x")]
    public async Task Off_environment_or_nonprivate_endpoint_never_calls_transport(string environment,string url) {
        var handler=new Handler(_=>Task.FromResult(Reply()));
        Assert.Null((await Planner(handler,environment,url).InterpretAsync(Ref,Text,null,default)).Plan);Assert.Equal(0,handler.Calls);
    }
    [Fact] public async Task Flag_off_never_calls_model() {
        var h=new Handler(_=>Task.FromResult(Reply()));
        Assert.Null((await Planner(h,enabled:false).InterpretAsync(Ref,Text,null,default)).Plan);Assert.Equal(0,h.Calls);
    }
    [Fact] public async Task Transport_has_only_current_text_hint_and_public_correlation_without_auth_data() {
        var h=new Handler(async request=>{
            Assert.Equal("http://127.0.0.1:49100/v1/teacher-attendance/interpret",request.RequestUri!.AbsoluteUri);
            using var doc=JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal(["contract","expected_field","request_ref","text"],doc.RootElement.EnumerateObject().Select(x=>x.Name).Order());
            Assert.Equal(Text,doc.RootElement.GetProperty("text").GetString());Assert.Null(request.Headers.Authorization);return Reply();
        });
        var r=await Planner(h).InterpretAsync(Ref,Text,null,default);Assert.NotNull(r.Plan);Assert.NotNull(r.Runtime);Assert.Equal(1,h.Calls);
    }
    [Theory][InlineData("correlation")][InlineData("extra")][InlineData("duplicate")][InlineData("invented")]
    [InlineData("numeric")][InlineData("large")][InlineData("header")][InlineData("runtime")][InlineData("hash")]
    [InlineData("provider-down")][InlineData("redirect")][InlineData("content-type")]
    public async Task Unverified_replies_do_not_return_intake_or_retry(string fault) {
        var h=new Handler(_=>{
            var wire=Wire();wire=fault switch {
                "correlation"=>wire.Replace(Ref.ToString("D"),Guid.NewGuid().ToString("D")),
                "extra"=>wire[..^1]+",\"role\":\"Owner\"}","duplicate"=>wire[..^1]+",\"kind\":\"details\"}",
                "invented"=>Wire(learner:"Invented"),"numeric"=>wire.Replace("\"Riya Menon\"","123"),"large"=>new string('x',5000),_=>wire};
            var reply=Reply(wire);
            if(fault=="header")reply.Headers.Remove("X-Penta-Attendance-Contract");
            if(fault=="runtime")reply.Headers.Remove(MiniRuntimeIdentity.HeaderName);
            if(fault=="hash")reply.Headers.Remove("X-Penta-Attendance-Source");
            if(fault=="content-type")reply.Content.Headers.ContentType=new("text/plain");
            if(fault=="provider-down")reply.StatusCode=HttpStatusCode.ServiceUnavailable;
            if(fault=="redirect")reply.StatusCode=HttpStatusCode.TemporaryRedirect;return Task.FromResult(reply);
        });
        Assert.Null((await Planner(h).InterpretAsync(Ref,Text,null,default)).Plan);Assert.Equal(1,h.Calls);
    }
}
