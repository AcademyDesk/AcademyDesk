using System.Text.Json;
using AcademyDesk.Api.Intelligence.Penta;

namespace AcademyDesk.Api.Tests;

public sealed class PentaSharedConversationTests
{
    [Theory]
    [InlineData("read")][InlineData("task")][InlineData("clarify")][InlineData("mixed")]
    public void Closed_route_is_scoped_to_its_request(string route)
    {
        var value=JsonSerializer.SerializeToElement(new {contract=PentaSharedConversation.Contract,request_ref="r1",route,resume=false});
        Assert.True(PentaSharedConversation.ValidRoute(value,"r1"));
        Assert.False(PentaSharedConversation.ValidRoute(value,"other"));
    }
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"contract\":null,\"request_ref\":\"r1\",\"route\":\"read\",\"resume\":false}")]
    [InlineData("{\"contract\":\"academy-conversation-route.v1\",\"request_ref\":\"r1\",\"route\":\"execute\",\"resume\":false}")]
    [InlineData("{\"contract\":\"academy-conversation-route.v1\",\"request_ref\":\"r1\",\"route\":\"task\",\"resume\":false,\"role\":\"Owner\"}")]
    public void Malformed_or_authority_augmented_route_is_rejected(string json) =>
        Assert.False(PentaSharedConversation.ValidRoute(JsonDocument.Parse(json).RootElement,"r1"));
    [Fact]
    public void Pending_context_is_bounded_expiring_and_cannot_silently_join_a_new_topic()
    {
        var now=new DateTime(2026,12,20,8,0,0,DateTimeKind.Utc);
        var state=new PentaSharedContext(PentaQueryContext.Empty,"none","Move that one.",now.AddMinutes(5));
        Assert.True(PentaSharedConversation.Valid(state));
        Assert.True(PentaSharedConversation.Valid(state with {PendingQuestion="Which record do you mean?"}));
        Assert.False(PentaSharedConversation.Valid(state with {PendingQuestion=new string('a',801)}));
        Assert.False(PentaSharedConversation.Valid(PentaSharedConversation.Empty with {PendingQuestion="Unbound question"}));
        Assert.Equal("List teachers",PentaSharedConversation.Resume("List teachers",state,false,now));
        Assert.Contains("Move that one.",PentaSharedConversation.Resume("An enrollment",state,true,now));
        Assert.Null(PentaSharedConversation.Resume("An enrollment",state,true,now.AddMinutes(6)));
        Assert.Null(PentaSharedConversation.Resume(new string('a',2000),state,true,now));
        Assert.False(PentaSharedConversation.Valid(state with {PendingText=new string('a',1801)}));
    }
}
