using System.Security.Cryptography;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private static async Task<string> PaymentDemoUnchangedLedger(QaApiFactory factory, Guid academy)
    {
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        var target=await db.Invoices.Where(x=>x.AcademyId==academy&&x.InvoiceNumber=="DEMO-INV-002").Select(x=>x.Id).SingleAsync();
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{
            invoices=await db.Invoices.AsNoTracking().Where(x=>x.Id!=target).OrderBy(x=>x.Id).ToArrayAsync(),
            payments=await db.Payments.AsNoTracking().Where(x=>x.InvoiceId!=target).OrderBy(x=>x.Id).ToArrayAsync()})));
    }
    private static async Task VerifyPaymentTaskDemo(QaApiFactory factory,QaRunManifest manifest,Guid academy,string ledger)
    {
        using var input=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(manifest.Root,"task-demo-browser.json")));
        var witness=input.RootElement;PentaRequire(witness.GetProperty("passed").GetBoolean()&&witness.GetProperty("cases").GetArrayLength()==16,"Complete live payment browser witness required.");
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        var checks=new List<string>();void Check(bool pass,string label){PentaRequire(pass,"Payment live native: "+label);checks.Add(label);Console.WriteLine("PASS: PAYMENTLIVE "+label);}
        var paymentId=witness.GetProperty("paymentId").GetGuid();var invoiceId=witness.GetProperty("invoiceId").GetGuid();var conversation=witness.GetProperty("conversationId").GetGuid();
        var payment=await db.Payments.AsNoTracking().SingleAsync(x=>x.Id==paymentId&&x.AcademyId==academy);var invoice=await db.Invoices.AsNoTracking().SingleAsync(x=>x.Id==invoiceId&&x.AcademyId==academy);
        Check(payment.InvoiceId==invoice.Id&&invoice.InvoiceNumber=="DEMO-INV-002","actual payment ID and scoped invoice identity");
        var rows=await db.Payments.AsNoTracking().Where(x=>x.InvoiceId==invoiceId&&x.AcademyId==academy).ToArrayAsync();
        Check(rows.Length==2&&rows.Single(x=>x.Id!=paymentId).Status=="Reconciled"&&rows.Where(x=>x.Status is "Completed" or "Reconciled").Sum(x=>x.Amount)==3250m,"reconciled plus collected total3250 and exactly two rows");
        Check(payment.Amount==2250m&&payment.Currency=="INR"&&payment.Method=="UPI"&&payment.Status=="Completed","exact received2250 INR UPI persisted");
        Check(invoice.Status=="Paid"&&invoice.TotalAmount==3250m&&invoice.AdjustedAmount==0m,"invoice settled with zero remaining balance");
        var drafts=await db.PentaOnboardingDrafts.AsNoTracking().Where(x=>x.AcademyId==academy&&x.Status=="TaskPaymentSucceeded").ToArrayAsync();
        Check(drafts.Length==1&&drafts[0].SessionId==conversation,"one approved payment operation in actual conversation");var draft=drafts.Single();
        Check(await db.AuditLogs.CountAsync(x=>x.AcademyId==academy&&x.ActorUserId==draft.ActorUserId&&x.EntityId==draft.Id&&x.Action=="PentaTaskPaymentRecorded")==1,"one attributed mandatory payment audit");
        var protection=scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
        using var body=JsonDocument.Parse(protection.CreateProtector("academy.task-payment.v1",draft.Id.ToString("D"),draft.AcademyId.ToString("D"),draft.ActorUserId.ToString("D"),draft.SessionId.ToString("D"),FormattableString.Invariant($"{draft.ContextVersion}:{draft.Revision}:{draft.Status}:{draft.ExpiresAtUtc.Ticks}")).Unprotect(draft.ProtectedBody));
        Check(body.RootElement.GetProperty("Plan").GetProperty("Amount").GetDecimal()==2250m&&body.RootElement.GetProperty("Receipt").GetProperty("AmountExact").GetString()=="2250.00"&&body.RootElement.GetProperty("Receipt").GetProperty("PaymentId").GetGuid()==paymentId,"frozen internal decimal and exact receipt match actual record");
        Check(body.RootElement.GetProperty("ApprovalId").GetGuid()!=Guid.Empty&&body.RootElement.GetProperty("Labels").GetProperty("Student").GetString()=="Riya Menon","explicit approval binds readable verified student label");
        Check(!draft.ProtectedBody.Contains("Riya",StringComparison.Ordinal)&&!draft.ProtectedBody.Contains("2250.00",StringComparison.Ordinal),"raw payment details remain encrypted");
        Check(await PaymentDemoUnchangedLedger(factory,academy)==ledger,"all unrelated financial rows and totals unchanged");
        var session=await db.PentaMiniSessions.SingleAsync(x=>x.Id==conversation&&x.AcademyId==academy);var protector=protection.CreateProtector("PentaAcademyTasks.v1",academy.ToString("D"),session.ActorUserId.ToString("D"),conversation.ToString("D"));
        var turns=await db.PentaMiniTurns.AsNoTracking().Where(x=>x.SessionId==conversation&&x.ProtectedReceipt!=null).OrderBy(x=>x.ExpectedVersion).ToArrayAsync();var receipts=turns.Select(x=>JsonSerializer.Deserialize<PentaTaskTurnReceipt>(protector.Unprotect(x.ProtectedReceipt!))!).ToArray();
        Check(receipts.Any(x=>x.Query?.Result?.Entity=="teacher")&&new[]{"2250.00","0.00"}.All(amount=>receipts.Any(x=>x.Query?.Result?.Entity=="student-fees"&&x.Query.Result.Records.Any(row=>row.Label=="Riya Menon"&&row.Balances!.Any(b=>b.Currency=="INR"&&b.OutstandingExact==amount)))),"actual teacher and before after fee reads stored in same conversation");
        Check(await db.Students.AnyAsync(x=>x.AcademyId==academy&&x.StudentNumber=="QA-D130-MANUAL"&&x.FirstName=="Ravi"&&x.DateOfBirth==new DateOnly(1999,4,5))&&await db.Students.CountAsync(x=>x.AcademyId==academy)==13&&await db.Enrollments.CountAsync(x=>x.AcademyId==academy)==12&&await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.CountAsync()==6,"Manual intake commits during AI downtime with no extra enrollments or accounts");
        PentaRequire(checks.Count==12,"Live payment native coverage incomplete.");var bytes=JsonSerializer.SerializeToUtf8Bytes(new{run=manifest.RunId.ToString("N"),parent=Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"),passed=true,source=Environment.GetEnvironmentVariable("QA_EXPECT_TASK_SOURCE"),checks,paymentId,invoiceId});
        var file=Path.Combine(manifest.Root,"task-demo-native.json");await PublishNativeWitnessAsync(file,bytes);var digest=Convert.ToHexStringLower(SHA256.HashData(bytes));var until=DateTime.UtcNow.AddSeconds(15);while(!File.Exists(file+".ack")&&DateTime.UtcNow<until)await Task.Delay(100);PentaRequire(File.Exists(file+".ack")&&await File.ReadAllTextAsync(file+".ack")==digest,"Payment native witness requires exact retained-byte acknowledgement.");Console.WriteLine("PASS: PAYMENTLIVE NATIVE 12/12; actual model browser Identity SQL chain and Manual fallback; evidence acknowledged.");
    }
}
