using System.Net;
using System.Text.Json;
using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AcademyDesk.Api.Tests;

public sealed class PentaPortalQuestionTests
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
    private static string Wire(string kind = "read", string? read = "next-class", string? name = "Mira", bool previous = false) =>
        JsonSerializer.Serialize(new { contract = PentaPortalQuestionContract.Version, request_ref = Ref.ToString("D"), kind,
            read_kind = read, learner_name = name, use_previous = previous });
    private static HttpResponseMessage Reply(string? body = null)
    {
        var reply = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body ?? Wire(), System.Text.Encoding.UTF8, "application/json") };
        reply.Headers.Add("X-Penta-Portal-Contract", PentaPortalQuestionContract.Version);
        reply.Headers.Add("X-Penta-Portal-Source", new string('a', 64));
        reply.Headers.Add("X-Penta-Portal-Prompt", new string('b', 64));
        reply.Headers.Add(MiniRuntimeIdentity.HeaderName, JsonSerializer.Serialize(new MiniRuntimeIdentity("0.1.14", "planner-1.0",
            PentaMiniTools.ProtocolVersion, new('c',64),new('c',64),new('c',64),new('c',64),new('c',64),new('c',64))));
        return reply;
    }
    private static PentaPortalQuestionPlanner Planner(Handler handler, string environment = "Testing", string url = "http://127.0.0.1:49100/", bool enabled = true) =>
        new(new HttpClient(handler), new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            ["Penta:Enabled"]="true", ["Penta:PortalReadsEnabled"]="true", ["Penta:PortalConversationEnabled"]=enabled.ToString(),
            ["Penta:PortalConversation:BaseUrl"]=url }).Build(), new Environment(environment));

    [Theory][InlineData("next-class")][InlineData("due-work")][InlineData("outstanding-fees")]
    public void Only_existing_read_kinds_with_current_literal_names_are_valid(string read)
    {
        Assert.True(PentaPortalQuestionContract.Valid(new("read",read,"Mira",false),"When is Mira next in class?",null));
        Assert.True(PentaPortalQuestionContract.Valid(new("read",read,null,false),"My class?",null));
    }
    [Theory][InlineData("Invented")][InlineData("Mir")][InlineData("")][InlineData(" ")]
    [InlineData("00000000-1111-4111-8111-111111111111")][InlineData("Mi\nra")]
    public void Invented_partial_empty_control_and_identifier_names_are_rejected(string name) =>
        Assert.False(PentaPortalQuestionContract.Valid(new("read","next-class",name,false),"When is Mira next? "+Ref,null));
    [Theory][InlineData("clarify")][InlineData("unavailable")]
    public void Non_reads_must_have_no_arguments(string kind)
    {
        Assert.True(PentaPortalQuestionContract.Valid(new(kind,null,null,false),"Hello",null));
        Assert.False(PentaPortalQuestionContract.Valid(new(kind,"next-class",null,false),"Hello",null));
        Assert.False(PentaPortalQuestionContract.Valid(new(kind,null,"Hello",false),"Hello",null));
        Assert.False(PentaPortalQuestionContract.Valid(new(kind,null,null,true),"Hello","next-class"));
    }
    [Fact] public void Followup_needs_previous_read_and_cannot_also_change_name()
    {
        Assert.True(PentaPortalQuestionContract.Valid(new("read","outstanding-fees",null,true),"And fees?","next-class"));
        Assert.False(PentaPortalQuestionContract.Valid(new("read","outstanding-fees",null,true),"And fees?",null));
        Assert.False(PentaPortalQuestionContract.Valid(new("read","outstanding-fees","Mira",true),"Mira fees?","next-class"));
        Assert.False(PentaPortalQuestionContract.Valid(new("read","teachers",null,false),"Teachers",null));
        Assert.False(PentaPortalQuestionContract.Valid(new("read","next-class",null,false),"Class","delete"));
    }
    [Fact] public void Explicit_literal_target_cannot_be_omitted_substituted_or_replaced_by_previous()
    {
        const string text="Show fees for Hidden Penta Learner.";
        Assert.True(PentaPortalQuestionContract.Valid(new("read","outstanding-fees","Hidden Penta Learner",false),text,null));
        Assert.False(PentaPortalQuestionContract.Valid(new("read","outstanding-fees",null,false),text,null));
        Assert.False(PentaPortalQuestionContract.Valid(new("read","outstanding-fees","Learner",false),text,null));
        Assert.False(PentaPortalQuestionContract.Valid(new("read","outstanding-fees",null,true),text,"next-class"));
        Assert.True(PentaPortalQuestionContract.Valid(new("unavailable",null,null,false),text,null));
    }
    [Theory][InlineData("What is due for next week?")][InlineData("Show fees for Mira for Leo.")]
    public void Literal_grounding_does_not_classify_generic_time_or_repeated_reference_text(string text) =>
        Assert.Null(PentaPortalQuestionContract.ExplicitReference(text));
    [Theory][InlineData("Production", "http://127.0.0.1:49100/")][InlineData("Staging", "http://127.0.0.1:49100/")]
    [InlineData("Testing", "https://127.0.0.1/")][InlineData("Testing", "http://localhost/")]
    [InlineData("Testing", "http://example.invalid/")][InlineData("Testing", "http://127.0.0.1/path")]
    [InlineData("Testing", "http://user@127.0.0.1/")][InlineData("Testing", "http://127.0.0.1/?q=x")]
    public async Task Off_environment_or_nonprivate_endpoint_never_calls_transport(string environment,string url)
    {
        var handler=new Handler(_=>Task.FromResult(Reply()));
        Assert.Null((await Planner(handler,environment,url).InterpretAsync(Ref,"Mira",null,default)).Plan); Assert.Equal(0,handler.Calls);
    }
    [Fact] public async Task Explicit_off_flag_never_calls_transport()
    {
        var handler=new Handler(_=>Task.FromResult(Reply()));
        Assert.Null((await Planner(handler,enabled:false).InterpretAsync(Ref,"Mira",null,default)).Plan); Assert.Equal(0,handler.Calls);
    }
    [Fact] public async Task Transport_sends_only_question_correlation_and_read_hint_once()
    {
        var handler=new Handler(async request=> {
            Assert.Equal("http://127.0.0.1:49100/v1/portal-question/interpret",request.RequestUri!.AbsoluteUri);
            using var doc=JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal(["contract","previous_kind","request_ref","text"],doc.RootElement.EnumerateObject().Select(x=>x.Name).Order());
            Assert.Equal("Mira",doc.RootElement.GetProperty("text").GetString());
            Assert.Null(request.Headers.Authorization); return Reply();
        });
        var result=await Planner(handler).InterpretAsync(Ref,"Mira",null,default);
        Assert.NotNull(result.Plan); Assert.NotNull(result.Runtime); Assert.Equal(1,handler.Calls);
    }
    [Theory][InlineData("correlation")][InlineData("extra")][InlineData("duplicate")][InlineData("invented")]
    [InlineData("numeric")][InlineData("large")][InlineData("header")][InlineData("runtime")][InlineData("hash")]
    [InlineData("provider-down")][InlineData("redirect")][InlineData("content-type")]
    public async Task Unverified_replies_never_return_a_read_or_retry(string fault)
    {
        var handler=new Handler(_=> {
            var wire=Wire();
            wire=fault switch {
                "correlation"=>wire.Replace(Ref.ToString("D"),Guid.NewGuid().ToString("D")),
                "extra"=>wire[..^1]+",\"role\":\"Owner\"}",
                "duplicate"=>wire[..^1]+",\"kind\":\"read\"}",
                "invented"=>Wire(name:"Invented"),
                "numeric"=>wire.Replace("\"Mira\"","123"),
                "large"=>new string('x',2100),_=>wire };
            var reply=Reply(wire);
            if(fault=="header")reply.Headers.Remove("X-Penta-Portal-Contract");
            if(fault=="runtime")reply.Headers.Remove(MiniRuntimeIdentity.HeaderName);
            if(fault=="hash")reply.Headers.Remove("X-Penta-Portal-Source");
            if(fault=="content-type")reply.Content.Headers.ContentType=new("text/plain");
            if(fault=="provider-down")reply.StatusCode=HttpStatusCode.ServiceUnavailable;
            if(fault=="redirect")reply.StatusCode=HttpStatusCode.TemporaryRedirect;
            return Task.FromResult(reply);
        });
        Assert.Null((await Planner(handler).InterpretAsync(Ref,"Mira",null,default)).Plan); Assert.Equal(1,handler.Calls);
    }
}
