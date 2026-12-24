using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    // Invented planner only: real Identity/API/SQL integrity checks, not model qualification.
    private sealed class PaymentTaskQaPlanner : IPentaTaskPlanner
    {
        internal Guid Invoice; internal string Amount="400.00", Method="UPI";
        public Task<PentaTaskPlannerOutcome> PlanAsync(JsonElement request,CancellationToken token) => Task.FromResult(new PentaTaskPlannerOutcome(JsonSerializer.SerializeToElement(new{
            contract=PentaTaskDialogue.Contract,request_ref=request.GetProperty("request_ref").GetString(),kind="create",
            plan=new{contract=PentaTaskPlanning.Contract,base_revision=0,steps=new[]{new{id="payment",tool_key=PentaPaymentFields.Tool,tool_revision=1,
                fields=new{InvoiceId=new{kind="reference",value=Invoice.ToString("D")},Amount=new{kind="decimal",value=Amount},Method=new{kind="text",value=Method}},
                bindings=new Dictionary<string,object>(),depends_on=Array.Empty<string>()}}},edits=Array.Empty<object>()})));
    }
    private sealed record PaymentTaskCase(string Conversation,string Operation,Invoice Invoice);
    private static async Task VerifyPentaTaskPaymentAsync(QaApiFactory original,HttpClient baseClient,QaRunManifest manifest)
    {
        async Task<T> Db<T>(Func<AcademyDeskDbContext,Task<T>> work){using var scope=original.Services.CreateScope();return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>());}
        async Task Auth(Func<IdentityDbContext,Task> work){using var scope=original.Services.CreateScope();await work(scope.ServiceProvider.GetRequiredService<IdentityDbContext>());}
        var academy=await Db(db=>db.Academies.Where(x=>x.Name=="Synthetic Academy A").Select(x=>x.Id).SingleAsync());
        var student=await Db(db=>db.Students.Where(x=>x.AcademyId==academy).Select(x=>x.Id).FirstAsync());
        var actor=await CreateAccessActorAsync(original,"qa-task-pay@example.invalid","AcademyAdmin",academy);
        await CreateAccessActorAsync(original,"qa-task-pay-other@example.invalid","AcademyAdmin",academy);
        var bearer=await LoginAsync(baseClient,"qa-task-pay@example.invalid","Synthetic!39Ab");
        var other=await LoginAsync(baseClient,"qa-task-pay-other@example.invalid","Synthetic!39Ab");
        var teacher=await LoginAsync(baseClient,"qa-teacher-a@example.invalid","Synthetic!39Ab");var foreign=await LoginAsync(baseClient,"qa-admin-b@example.invalid","Synthetic!39Ab");
        var flags=new Dictionary<string,string?>{["Penta:Enabled"]="true",["Penta:Tasks:Enabled"]="true",["Penta:Tasks:BatchCreationEnabled"]="true",["Penta:Tasks:ResultCoordinationEnabled"]="true",["Penta:Tasks:PaymentCollectionEnabled"]="true"};
        var planner=new PaymentTaskQaPlanner();var clock=new BatchTaskQaClock();using var factory=new QaApiFactory(manifest,flags,isolatedTaskPlanner:planner,isolatedClock:clock);using var client=factory.CreateClient();
        async Task<string> Money()=>await Db(async db=>JsonSerializer.Serialize(new{invoices=await db.Invoices.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),payments=await db.Payments.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync()}));
        async Task<string> People(){using var scope=original.Services.CreateScope();var id=scope.ServiceProvider.GetRequiredService<IdentityDbContext>();return JsonSerializer.Serialize(new{users=await id.Users.AsNoTracking().OrderBy(x=>x.Id).Select(x=>new{x.Id,x.IsActive,x.SecurityStamp}).ToArrayAsync(),roles=await id.UserRoles.AsNoTracking().OrderBy(x=>x.UserId).ThenBy(x=>x.RoleId).ToArrayAsync()});}
        var people=await People();var originalIds=await Db(db=>db.Invoices.Select(x=>x.Id).ToArrayAsync());
        async Task<string> Legacy()=>await Db(async db=>JsonSerializer.Serialize(new{invoices=await db.Invoices.AsNoTracking().Where(x=>originalIds.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync(),payments=await db.Payments.AsNoTracking().Where(x=>originalIds.Contains(x.InvoiceId)).OrderBy(x=>x.Id).ToArrayAsync()}));
        var legacy=await Legacy();
        var root=$"/api/academies/{academy}/penta/chat/tasks/conversations";var checks=new List<string>();var slot=0;
        void Pass(string label){checks.Add(label);Console.WriteLine("PASS: TASKPAYMENT "+label);}
        async Task<HttpResponseMessage> Send(string method,string path,object? body=null,string? auth=null,bool anonymous=false,HttpClient? host=null){using var request=new HttpRequestMessage(new HttpMethod(method),path);if(!anonymous)request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",auth??bearer);if(body is not null)request.Content=JsonContent.Create(body);return await(host??client).SendAsync(request);}
        async Task<T> Value<T>(string method,string path,object? body,HttpStatusCode status){using var response=await Send(method,path,body);RequireFinanceStatus(response,status,"task payment "+method);return(await response.Content.ReadFromJsonAsync<T>())!;}
        async Task Refuse(string label,string method,string path,object? body,HttpStatusCode status,string? auth=null,bool anonymous=false,HttpClient? host=null){var before=await Money();using var response=await Send(method,path,body,auth,anonymous,host);RequireFinanceStatus(response,status,label);PentaRequire(before==await Money(),label+" changed ledger rows.");Pass(label);}
        async Task<PaymentTaskCase> Draft(string amount="400.00",decimal total=1000m,decimal reconciled=600m,string currency="INR",Guid? invoiceId=null){
            Invoice invoice;if(invoiceId is {} supplied)invoice=await Db(db=>db.Invoices.AsNoTracking().SingleAsync(x=>x.Id==supplied));
            else{invoice=new Invoice{AcademyId=academy,StudentId=student,InvoiceNumber="QA-PAY-"+(++slot),TotalAmount=total,Currency=currency,Status=reconciled>0?"PartiallyPaid":"Issued"};await Db(async db=>{db.Invoices.Add(invoice);if(reconciled>0)db.Payments.Add(new Payment{AcademyId=academy,InvoiceId=invoice.Id,Amount=reconciled,Currency=currency,Status="Reconciled",ReconciliationReference="QA-existing"});await db.SaveChangesAsync();return true;});}
            planner.Invoice=invoice.Id;planner.Amount=amount;planner.Method="UPI";
            var session=await Value<MiniSessionView>("POST",root,null,HttpStatusCode.Created);var conversation=root+"/"+session.ConversationId;
            var turn=await Value<PentaTaskTurnReceipt>("POST",conversation+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),0,"Record received money for "+invoice.Id.ToString("D")),HttpStatusCode.Created);PentaRequire(turn.Kind=="DRAFT","Scripted payment planner failed.");return new(conversation,conversation+"/payments/"+Guid.NewGuid(),invoice);}
        static PentaTaskPaymentPreparation Prep()=>new(1,"payment");
        static PentaTaskPaymentDecision Decision(PentaTaskPaymentView view,bool approve=false)=>new(view.Revision,view.PayloadHash,approve?null:view.ApprovalId,approve?PentaPaymentCollectionWorkflow.ApprovalIntent:null);
        async Task<PentaTaskPaymentView> Prepare(PaymentTaskCase item)=>await Value<PentaTaskPaymentView>("POST",item.Operation+"/prepare",Prep(),HttpStatusCode.Created);
        async Task<PentaTaskPaymentView> Approve(PaymentTaskCase item,PentaTaskPaymentView view)=>await Value<PentaTaskPaymentView>("POST",item.Operation+"/approve",Decision(view,true),HttpStatusCode.OK);
        async Task Fault(string action,string label,string path,object body){var fault=new EnrollmentSharedAuditFault(action);using var bad=new QaApiFactory(manifest,flags,isolatedTaskPlanner:planner,isolatedClock:clock,isolatedDomainInterceptor:fault);using var http=bad.CreateClient();await Refuse(label,"POST",path,body,HttpStatusCode.ServiceUnavailable,host:http);PentaRequire(fault.Hits==1,"Mandatory payment audit fault not reached.");}
        var main=await Draft();
        using(var off=new QaApiFactory(manifest,new Dictionary<string,string?>(flags){["Penta:Tasks:PaymentCollectionEnabled"]="false"},isolatedTaskPlanner:planner))using(var http=off.CreateClient())await Refuse("disabled adapter404","POST",main.Operation+"/prepare",Prep(),HttpStatusCode.NotFound,host:http);
        await Refuse("anonymous401","POST",main.Operation+"/prepare",Prep(),HttpStatusCode.Unauthorized,anonymous:true);
        await Refuse("teacher403","POST",main.Operation+"/prepare",Prep(),HttpStatusCode.Forbidden,teacher);
        await Refuse("foreign tenant403","POST",main.Operation+"/prepare",Prep(),HttpStatusCode.Forbidden,foreign);
        await Refuse("other actor404","POST",main.Operation+"/prepare",Prep(),HttpStatusCode.NotFound,other);
        await Refuse("payload role injection400","POST",main.Operation+"/prepare",new{expectedVersion=1,stepId="payment",role="Owner"},HttpStatusCode.BadRequest);
        await Fault("PentaTaskPaymentCollectionPrepared","prepare audit rollback",main.Operation+"/prepare",Prep());
        var prepared=await Prepare(main);PentaRequire(prepared.Plan.AmountExact=="400.00"&&prepared.Plan.BalanceBeforeExact=="400.00"&&prepared.Plan.BalanceAfterExact=="0.00"&&prepared.Plan.Currency=="INR","Reconciled balance preview wrong.");Pass("exact reconciled balance review");
        await Refuse("unapproved execution409","POST",main.Operation+"/execute",Decision(prepared),HttpStatusCode.Conflict);
        await Refuse("wrong intent409","POST",main.Operation+"/approve",Decision(prepared,true) with{Intent="ApproveInvoiceAdjustment"},HttpStatusCode.Conflict);
        await Refuse("wrong hash409","POST",main.Operation+"/approve",Decision(prepared,true) with{PayloadHash=new string('b',64)},HttpStatusCode.Conflict);
        await Refuse("stale revision409","POST",main.Operation+"/approve",Decision(prepared,true) with{Revision=5},HttpStatusCode.Conflict);
        await Refuse("bound prompt409","POST",main.Conversation+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),1,"Change the amount"),HttpStatusCode.Conflict);
        await Fault("PentaTaskPaymentCollectionApproved","approval audit rollback",main.Operation+"/approve",Decision(prepared,true));
        await Db(async db=>{var row=await db.Students.SingleAsync(x=>x.Id==student);row.FirstName="Renamed after review";await db.SaveChangesAsync();return true;});
        var approved=await Approve(main,prepared);PentaRequire(approved.Labels==prepared.Labels,"Frozen payment student label changed.");Pass("review labels remain frozen");
        await Fault("PentaTaskPaymentRecorded","execution audit rollback",main.Operation+"/execute",Decision(approved));
        var saved=await Value<PentaTaskPaymentView>("POST",main.Operation+"/execute",Decision(approved),HttpStatusCode.Created);
        PentaRequire(saved.Receipt is not null&&saved.Receipt.AmountExact=="400.00"&&saved.Receipt.RemainingBalanceExact=="0.00"&&await Db(db=>db.Payments.CountAsync(x=>x.InvoiceId==main.Invoice.Id))==2,"Payment did not store exactly once.");Pass("one actual payment and mandatory receipt");
        var beforeRecovery=await Money();var replay=await Value<PentaTaskPaymentView>("POST",main.Operation+"/execute",Decision(approved),HttpStatusCode.OK);var read=await Value<PentaTaskPaymentView>("GET",main.Operation,null,HttpStatusCode.OK);PentaRequire(saved.Receipt==replay.Receipt&&saved.Receipt==read.Receipt&&beforeRecovery==await Money(),"Receipt recovery repeated payment.");Pass("GET recovery and replay do not redispatch");
        var history=await Value<PentaTaskHistory>("GET",main.Conversation,null,HttpStatusCode.OK);PentaRequire(history.CurrentTasks[0].GetProperty("status").GetString()=="succeeded","Verified payment missing from task outcome.");Pass("verified payment appears in history");
        await Refuse("completed cancellation409","POST",main.Operation+"/cancel",Decision(saved),HttpStatusCode.Conflict);
        var cancel=await Draft();var cp=await Prepare(cancel);await Value<PentaTaskPaymentView>("POST",cancel.Operation+"/cancel",Decision(cp),HttpStatusCode.OK);await Refuse("cancelled execution409","POST",cancel.Operation+"/execute",Decision(cp),HttpStatusCode.Conflict);
        var expired=await Draft();var ep=await Prepare(expired);var oldClock=clock.Value;clock.Value=clock.Value.AddMinutes(11);await Refuse("expired approval410","POST",expired.Operation+"/approve",Decision(ep,true),HttpStatusCode.Gone);clock.Value=oldClock;
        var stale=await Draft("399.00");var sp=await Prepare(stale);await Db(async db=>{var row=await db.Invoices.SingleAsync(x=>x.Id==stale.Invoice.Id);row.AdjustedAmount=1;await db.SaveChangesAsync();return true;});await Refuse("changed invoice409","POST",stale.Operation+"/approve",Decision(sp,true),HttpStatusCode.Conflict);
        var revoked=await Draft();var rp=await Prepare(revoked);string? stamp=null;await Auth(async id=>{var row=await id.Users.SingleAsync(x=>x.Id==actor);stamp=row.SecurityStamp;row.SecurityStamp=Guid.NewGuid().ToString();await id.SaveChangesAsync();});await Refuse("stamp revocation401","POST",revoked.Operation+"/approve",Decision(rp,true),HttpStatusCode.Unauthorized);await Auth(async id=>{var row=await id.Users.SingleAsync(x=>x.Id==actor);row.SecurityStamp=stamp;await id.SaveChangesAsync();});
        Guid roleId=Guid.Empty;await Auth(async id=>{var row=await id.UserRoles.SingleAsync(x=>x.UserId==actor);roleId=row.RoleId;id.UserRoles.Remove(row);await id.SaveChangesAsync();});await Refuse("stored role revocation403","POST",revoked.Operation+"/approve",Decision(rp,true),HttpStatusCode.Forbidden);await Auth(async id=>{id.UserRoles.Add(new(){UserId=actor,RoleId=roleId});await id.SaveChangesAsync();});
        string modules="";await Db(async db=>{var row=await db.Academies.SingleAsync(x=>x.Id==academy);modules=row.EnabledModulesJson;row.EnabledModulesJson="[\"Students\"]";await db.SaveChangesAsync();return true;});await Refuse("finance module revocation403","POST",revoked.Operation+"/approve",Decision(rp,true),HttpStatusCode.Forbidden);await Db(async db=>{var row=await db.Academies.SingleAsync(x=>x.Id==academy);row.EnabledModulesJson=modules;await db.SaveChangesAsync();return true;});
        var choices=await Value<PentaTaskReferences>("GET",$"/api/academies/{academy}/penta/chat/tasks/references?entity=invoice&query=QA-PAY",null,HttpStatusCode.OK);PentaRequire(choices.Options.Any(x=>x.Id==main.Invoice.Id&&x.Label.Contains("INR")),"Scoped invoice choice missing.");Pass("scoped invoice choices identify currency");
        var cent=await Draft("0.01",0.01m,0m);var centp=await Prepare(cent);var centa=await Approve(cent,centp);var cents=await Value<PentaTaskPaymentView>("POST",cent.Operation+"/execute",Decision(centa),HttpStatusCode.Created);PentaRequire(cents.Receipt!.AmountExact=="0.01"&&cents.Receipt.RemainingBalanceExact=="0.00","One cent changed.");Pass("one cent exact strings roundtrip");
        var large=await Draft("9007199254740993.01",9007199254740993.01m,0m);var lp=await Prepare(large);var la=await Approve(large,lp);var ls=await Value<PentaTaskPaymentView>("POST",large.Operation+"/execute",Decision(la),HttpStatusCode.Created);PentaRequire(ls.Receipt!.AmountExact=="9007199254740993.01"&&await Db(db=>db.Payments.Where(x=>x.Id==ls.Receipt.PaymentId).Select(x=>x.Amount).SingleAsync())==9007199254740993.01m,"Large amount lost precision.");Pass("large amount beyond JS safe integer exact roundtrip");
        var usd=await Draft("0.01",0.01m,0m,"USD");var up=await Prepare(usd);var ua=await Approve(usd,up);var us=await Value<PentaTaskPaymentView>("POST",usd.Operation+"/execute",Decision(ua),HttpStatusCode.Created);PentaRequire(us.Receipt!.Currency=="USD"&&us.Receipt.AmountExact=="0.01","Currencies mixed.");Pass("separate currency remains USD");
        var precision=await Draft("0.001");await Refuse("unsupported precision400","POST",precision.Operation+"/prepare",Prep(),HttpStatusCode.BadRequest);
        var excess=await Draft("500.00");using(var response=await Send("POST",excess.Operation+"/prepare",Prep())){RequireFinanceStatus(response,HttpStatusCode.BadRequest,"excess");PentaRequire((await response.Content.ReadAsStringAsync()).Contains("Payment exceeds the invoice balance."),"Existing overpayment message changed.");Pass("excess above reconciled balance400");}
        var zero=await Draft("0.00");await Refuse("zero amount400","POST",zero.Operation+"/prepare",Prep(),HttpStatusCode.BadRequest);
        var negative=await Draft("-1.00");await Refuse("negative amount400","POST",negative.Operation+"/prepare",Prep(),HttpStatusCode.BadRequest);
        var foreignInvoice=await Db(async db=>{var foreignAcademy=await db.Academies.Where(x=>x.Id!=academy).Select(x=>x.Id).FirstAsync();var foreignStudent=new Student{AcademyId=foreignAcademy,FirstName="Foreign",LastName="Invoice",DateOfBirth=new DateOnly(1990,1,1)};var invoice=new Invoice{AcademyId=foreignAcademy,StudentId=foreignStudent.Id,InvoiceNumber="QA-FOREIGN-PAY",TotalAmount=1000m};db.Students.Add(foreignStudent);db.Invoices.Add(invoice);await db.SaveChangesAsync();return invoice;});var foreignDraft=await Draft(invoiceId:foreignInvoice.Id);await Refuse("foreign invoice404","POST",foreignDraft.Operation+"/prepare",Prep(),HttpStatusCode.NotFound);
        for(var race=0;race<3;race++){var item=await Draft();var p=await Prepare(item);var auth=await Approve(item,p);var outcomes=await Task.WhenAll(Send("POST",item.Operation+"/execute",Decision(auth)),Send("POST",$"/api/academies/{academy}/payments",new RecordPaymentRequest(item.Invoice.Id,400m,"UPI",null)));try{PentaRequire(outcomes.Count(x=>x.StatusCode==HttpStatusCode.Created)==1&&outcomes.Count(x=>x.StatusCode==HttpStatusCode.BadRequest)==1,"Collection race not exactly201/400.");var denied=outcomes.Single(x=>x.StatusCode==HttpStatusCode.BadRequest);PentaRequire((await denied.Content.ReadAsStringAsync()).Contains("Payment exceeds the invoice balance."),"Race denial message changed.");PentaRequire(await Db(db=>db.Payments.Where(x=>x.InvoiceId==item.Invoice.Id&&(x.Status=="Completed"||x.Status=="Reconciled")).SumAsync(x=>x.Amount))==1000m&&await Db(db=>db.Payments.CountAsync(x=>x.InvoiceId==item.Invoice.Id))==2,"Race overcollected.");Pass("Manual AI collection race "+(race+1));}finally{foreach(var response in outcomes)response.Dispose();}}
        PentaRequire(people==await People(),"Payment operations changed Identity.");Pass("Identity users roles and stamps unchanged");
        PentaRequire(legacy==await Legacy(),"Unrelated ledger rows changed.");Pass("unrelated invoice payment rows and totals unchanged");
        PentaRequire(checks.Count==40,"Payment acceptance count incorrect: "+checks.Count);Console.WriteLine($"PASS: TASKPAYMENT REGRESSION {checks.Count}/{checks.Count}; real Identity disposable SQL and three collection races; synthetic planner only.");await File.WriteAllTextAsync(Path.Combine(manifest.Root,"task-payment-checks.json"),JsonSerializer.Serialize(new{checks,actualModel=false,manualRaces=3}));
    }
}
