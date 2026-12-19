using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Security;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

internal static partial class SqlHarnessEntryPoint
{
    private sealed class NativeTeacherPlanner : IPentaTaskPlanner
    {
        internal IPentaTaskPlanner Inner = null!; internal int Calls; internal string Source = "";
        public async Task<PentaTaskPlannerOutcome> PlanAsync(JsonElement request, CancellationToken token)
        { Calls++; var result = await Inner.PlanAsync(request, token); PentaRequire(result.Proposal is not null && result.Runtime is not null && result.TaskSourceSha256 == Source, "Actual teacher interpretation or source acknowledgement failed."); return result; }
    }
    private static async Task VerifyNativeTaskTeacherAsync(QaRunManifest manifest)
    {
        var url = TaskDemoLoopback(Environment.GetEnvironmentVariable("QA_DEMO_TASK_URL"));
        var source = Environment.GetEnvironmentVariable("QA_EXPECT_TASK_SOURCE") ?? "";
        PentaRequire(Regex.IsMatch(source, "^[0-9a-f]{64}$") && Guid.TryParseExact(Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"), "N", out _), "Native teacher requires source and owned parent.");
        var observer = new NativeTeacherPlanner { Source = source };
        using var factory = new QaApiFactory(manifest, new Dictionary<string, string?> {
            ["Penta:Enabled"]="true",["Penta:Tasks:Enabled"]="true",["Penta:Tasks:BaseUrl"]=url,
            ["Penta:Tasks:BatchCreationEnabled"]="true",["Penta:Tasks:ResultCoordinationEnabled"]="true",
            ["Penta:Tasks:TeacherCreationEnabled"]="true",["Penta:Tasks:OutcomeContextEnabled"]="true" }, isolatedTaskPlanner:observer);
        using var client = factory.CreateClient(); client.Timeout = TimeSpan.FromSeconds(150);
        using var http = new HttpClient(new SocketsHttpHandler { UseProxy=false, AllowAutoRedirect=false }) { Timeout=TimeSpan.FromSeconds(140) };
        observer.Inner = new PentaTaskPlannerProvider(http, factory.Services.GetRequiredService<IConfiguration>(), factory.Services.GetRequiredService<IHostEnvironment>());
        PentaRequire(factory.PreflightPassed && typeof(PentaTaskConversations).Assembly.GetType("AcademyDesk.Api.Intelligence.Penta.AcademyReadContext") is null, "Source-only owned SQL preflight required.");
        var academy = new Academy { Name="Synthetic native teacher school", EnabledModulesJson=JsonSerializer.Serialize(SubscriptionPlanCatalog.ModulesFor("Professional")) };
        var course = new ProgramCourse { AcademyId=academy.Id, Name="Synthetic Geometry" };
        var learner = new Student { AcademyId=academy.Id, FirstName="Synthetic", LastName="Existing" };
        var invoice = new Invoice { AcademyId=academy.Id, StudentId=learner.Id, InvoiceNumber="TEACHER-LIVE", TotalAmount=1000m, Currency="INR" };
        var actor = new ApplicationUser { UserName="teacher-task-owner@example.invalid", Email="teacher-task-owner@example.invalid", EmailConfirmed=true, AcademyId=academy.Id, IsActive=true };
        var password="Local!9"+Guid.NewGuid().ToString("N");
        await using(var s=factory.Services.CreateAsyncScope()) {
            var db=s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>(); db.AddRange(academy,course,learner,invoice,new Payment { AcademyId=academy.Id,InvoiceId=invoice.Id,Amount=600m,Currency="INR",Status="Reconciled" });await db.SaveChangesAsync();
            var roles=s.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>(); if(!await roles.RoleExistsAsync("Owner"))PentaRequire((await roles.CreateAsync(new ApplicationRole { Name="Owner",IsSystemRole=true })).Succeeded,"Role setup failed.");
            var users=s.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();PentaRequire((await users.CreateAsync(actor,password)).Succeeded&&(await users.AddToRoleAsync(actor,"Owner")).Succeeded,"Identity setup failed.");
        }
        var bearer=await LoginAsync(client,actor.Email!,password);var root=$"/api/academies/{academy.Id}/penta/chat/tasks/conversations";
        var checks=new List<string>();string? current=null;
        async Task<T> Db<T>(Func<AcademyDeskDbContext,Task<T>> f) { await using var s=factory.Services.CreateAsyncScope();return await f(s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>()); }
        async Task<string> Identity() { await using var s=factory.Services.CreateAsyncScope(); var db=s.ServiceProvider.GetRequiredService<IdentityDbContext>();return JsonSerializer.Serialize(new {users=await db.Users.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),roles=await db.UserRoles.AsNoTracking().OrderBy(x=>x.UserId).ThenBy(x=>x.RoleId).ToArrayAsync()}); }
        async Task<string> Money()=>await Db(async db=>JsonSerializer.Serialize(new {invoices=await db.Invoices.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),payments=await db.Payments.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),students=await db.Students.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),enrollments=await db.Enrollments.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync()}));
        var identity=await Identity();var money=await Money();
        async Task<T> Value<T>(string method,string path,object? body,HttpStatusCode status) { using var request=new HttpRequestMessage(new HttpMethod(method),path);request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",bearer);if(body is not null)request.Content=JsonContent.Create(body);using var response=await client.SendAsync(request);RequireFinanceStatus(response,status,"native teacher "+method);return(await response.Content.ReadFromJsonAsync<T>())!; }
        async Task Step(string label,Func<Task> action) {current=label;await action().WaitAsync(TimeSpan.FromSeconds(140));checks.Add(label);Console.WriteLine("PASS: TASKTEACHERLIVE "+label);}
        async Task Witness(bool passed,Exception? error=null) {var file=Path.Combine(manifest.Root,"native-task-teacher.json");var bytes=JsonSerializer.SerializeToUtf8Bytes(new {passed,checks,failedCheck=passed?null:current,failureType=error?.GetType().Name,plannerCalls=observer.Calls,source,runId=manifest.RunId.ToString("N"),parent=Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"),synthetic=true});await PublishNativeWitnessAsync(file,bytes);var digest=Convert.ToHexStringLower(SHA256.HashData(bytes));var end=DateTime.UtcNow.AddSeconds(15);while(!File.Exists(file+".ack")&&DateTime.UtcNow<end)await Task.Delay(50);PentaRequire(File.Exists(file+".ack")&&await File.ReadAllTextAsync(file+".ack")==digest,"Native teacher witness not retained before cleanup.");}
        MiniSessionView session=null!;PentaTaskTurnReceipt turn=null!;string path="",teacherStep="",batchStep="";PentaTaskTeacherView teacher=null!;PentaBatchOperationView batch=null!;
        try {
            await Step("actual compound request asks for missing teacher surname without inventing it",async()=>{
                session=await Value<MiniSessionView>("POST",root,null,HttpStatusCode.Created);path=root+"/"+session.ConversationId;
                turn=await Value<PentaTaskTurnReceipt>("POST",path+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),0,$"Create a new teacher Meera and a new batch called Stellar Geometry, capacity 8, course {course.Id:D}, assigned to this new teacher. I have not provided the teacher's last name. Do not create a student or enrollment."),HttpStatusCode.Created);
                PentaRequire(turn.Kind=="DRAFT"&&turn.Tasks.GetArrayLength()==2&&turn.Message.Contains("new teacher",StringComparison.OrdinalIgnoreCase),"Actual teacher request returned unrelated goals or an unclear teacher followup.");
                var t=turn.Tasks.EnumerateArray().Single(x=>x.GetProperty("tool_key").GetString()==PentaTeacherCreationFields.Tool);teacherStep=t.GetProperty("id").GetString()!;
                batchStep=turn.Tasks.EnumerateArray().Single(x=>x.GetProperty("tool_key").GetString()==PentaTaskCatalog.BatchCreate).GetProperty("id").GetString()!;
                PentaRequire(t.GetProperty("issues").EnumerateArray().Any(x=>x.GetProperty("field").GetString()=="LastName")&&await Db(db=>db.Teachers.CountAsync())==0,"Model invented the missing surname or saved without approval.");
            });
            await Step("actual followup completes teacher fields and retains dependent batch",async()=>{
                turn=await Value<PentaTaskTurnReceipt>("POST",path+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),1,"The teacher's last name is Sen."),HttpStatusCode.Created);
                var t=turn.Tasks.EnumerateArray().Single(x=>x.GetProperty("id").GetString()==teacherStep);var f=t.GetProperty("fields");
                PentaRequire(turn.Tasks.GetArrayLength()==2&&f.GetProperty("FirstName").GetProperty("value").GetString()=="Meera"&&f.GetProperty("LastName").GetProperty("value").GetString()=="Sen"&&t.GetProperty("issues").GetArrayLength()==0,"Actual followup did not complete the correct teacher.");
            });
            await Step("explicitly reviewed teacher saves without accounts and GET recovers its receipt",async()=>{
                var operation=path+"/teachers/"+Guid.NewGuid();teacher=await Value<PentaTaskTeacherView>("POST",operation+"/prepare",new PentaTaskTeacherPreparation(2,teacherStep),HttpStatusCode.Created);
                PentaRequire(!teacher.Fields.TryGetProperty("DateOfBirth",out _)&&!teacher.Fields.TryGetProperty("JoiningDate",out _)&&!teacher.Fields.TryGetProperty("Email",out _),"Model invented unprovided optional teacher data.");
                teacher=await Value<PentaTaskTeacherView>("POST",operation+"/approve",new PentaTaskTeacherDecision(teacher.Revision,teacher.PayloadHash,Intent:PentaTeacherCreationWorkflow.CreationIntent),HttpStatusCode.OK);
                teacher=await Value<PentaTaskTeacherView>("POST",operation+"/execute",new PentaTaskTeacherDecision(teacher.Revision,teacher.PayloadHash,teacher.ApprovalId),HttpStatusCode.Created);
                var receipt=teacher.Receipt;var calls=observer.Calls;teacher=await Value<PentaTaskTeacherView>("GET",operation,null,HttpStatusCode.OK);
                PentaRequire(receipt is not null&&teacher.Receipt==receipt&&observer.Calls==calls&&await Db(db=>db.Teachers.AnyAsync(x=>x.Id==receipt.TeacherId&&x.AcademyId==academy.Id&&x.FirstName=="Meera"&&x.LastName=="Sen")),"Teacher receipt is not backed by the real saved row.");
            });
            await Step("dependent batch uses verified teacher ID and saves only with its own approval",async()=>{
                var operation=path+"/batches/"+Guid.NewGuid();batch=await Value<PentaBatchOperationView>("POST",operation+"/prepare",new PentaBatchPreparation(2,batchStep),HttpStatusCode.Created);
                PentaRequire(batch.Details.TeacherId==teacher.Receipt!.TeacherId&&batch.Details.CourseId==course.Id&&batch.Labels?.Teacher=="Meera Sen","Batch did not use its host-verified teacher.");
                batch=await Value<PentaBatchOperationView>("POST",operation+"/approve",new PentaBatchDecision(batch.Revision,batch.PayloadHash,Intent:"ApproveBatchCreation"),HttpStatusCode.OK);
                batch=await Value<PentaBatchOperationView>("POST",operation+"/execute",new PentaBatchDecision(batch.Revision,batch.PayloadHash,batch.ApprovalId),HttpStatusCode.Created);
                var receipt=batch.Receipt;var calls=observer.Calls;batch=await Value<PentaBatchOperationView>("GET",operation,null,HttpStatusCode.OK);
                PentaRequire(receipt is not null&&batch.Receipt==receipt&&observer.Calls==calls&&await Db(db=>db.Batches.AnyAsync(x=>x.Id==receipt.BatchId&&x.TeacherId==teacher.Receipt.TeacherId)),"Dependent batch recovery is not backed by its linked row.");
            });
            await Step("actual status recognizes both verified saves with unchanged accounts and finance",async()=>{
                turn=await Value<PentaTaskTurnReceipt>("POST",path+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),2,"What have you saved?"),HttpStatusCode.Created);
                PentaRequire(turn.Kind=="STATUS"&&turn.Tasks.EnumerateArray().All(x=>x.GetProperty("status").GetString()=="succeeded")&&observer.Calls==3&&await Db(db=>db.Teachers.CountAsync())==1&&await Db(db=>db.Batches.CountAsync())==1&&await Identity()==identity&&await Money()==money,"Teacher status or protected domain/account/ledger outcomes differ.");
            });
            PentaRequire(checks.Count==5,"Native teacher coverage incomplete.");await Witness(true);Console.WriteLine("PENTA ACTUAL TASK TEACHER 5/5 PASS; three actual planner calls; missing detail teacher to batch and GET recovery.");
        }catch(Exception error){await Witness(false,error);throw;}
    }
}
