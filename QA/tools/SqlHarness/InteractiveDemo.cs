using System.Net;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Security;
using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static partial class SqlHarnessEntryPoint
{
    // QA-only source pin. Preserve genuine provider outcomes, including downtime;
    // every successful planner response must identify the exact current Core bytes.
    private sealed class NativeInteractivePlanner : IPentaTaskPlanner
    {
        internal IPentaTaskPlanner Inner = null!; internal string Source = "";
        public async Task<PentaTaskPlannerOutcome> PlanAsync(JsonElement request, CancellationToken token)
        {
            var result = await Inner.PlanAsync(request, token);
            if (result.Proposal is not null)
                PentaRequire(result.Runtime is not null && result.TaskSourceSha256 == Source, "Interactive task source acknowledgement failed.");
            return result;
        }
    }
    // Explicit interactive mode of the existing guarded, disposable SQL harness.
    // Real application authorization and domain services handle every request.
    private static async Task ServeInteractiveDemoAsync(QaRunManifest manifest)
    {
        const int apiPort = 54999;
        var origin = "http://127.0.0.1:3000";
        var taskMode = Environment.GetEnvironmentVariable("QA_DEMO_TASKS") == "1";
        var taskCase = Environment.GetEnvironmentVariable("QA_DEMO_TASK_CASE") ?? "intake";
        var password = Environment.GetEnvironmentVariable("QA_DEMO_PASSWORD");
        if (string.IsNullOrWhiteSpace(password) || password.Length < 16)
            throw new InvalidOperationException("An ephemeral local demo password is required.");
        var flags = new[] { "Enabled", "Mini:Enabled", "FinanceReadEnabled", "PaymentCollectionEnabled",
            "InvoiceIssuanceEnabled", "InvoiceAdjustmentEnabled", "EnrollmentPreviewEnabled", "EnrollmentCreationEnabled",
            "EnrollmentBrowserContractsEnabled", "EnrollmentLifecycleEnabled", "EnrollmentLifecycleBrowserContractsEnabled",
            "ClassSessionSchedulingEnabled", "ClassSessionReschedulingEnabled", "ClassSchedulingBrowserContractsEnabled",
            "MakeupSchedulingEnabled", "TeacherAttendanceEnabled", "PortalReadsEnabled", "PlatformReadsEnabled" };
        var settings = flags.ToDictionary(flag => "Penta:" + flag, _ => (string?)"true");
        settings["Penta:Mini:BaseUrl"] = Environment.GetEnvironmentVariable("QA_DEMO_MINI_URL") ?? "http://127.0.0.1:8000/";
        var queryMode = Environment.GetEnvironmentVariable("QA_DEMO_QUERIES") == "1";
        var seconds = 12 * 60 * 60;
        if (taskMode)
        {
            if (taskCase is not ("intake" or "guardian-cancel" or "enrollment-lifecycle" or "unified" or "classes" or "payments" or "portal" or "attendance" or "platform") || queryMode || Environment.GetEnvironmentVariable("QA_NATIVE_QUERY_SECURITY") == "1" ||
                !Guid.TryParseExact(Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"), "N", out _) ||
                !int.TryParse(Environment.GetEnvironmentVariable("QA_DEMO_TASK_SECONDS"), out seconds) || seconds is < 60 or > 900)
                throw new InvalidOperationException("A separate bounded task fixture is required.");
            var taskUrl = TaskDemoLoopback(Environment.GetEnvironmentVariable("QA_DEMO_TASK_URL"));
            origin = TaskDemoLoopback(Environment.GetEnvironmentVariable("QA_DEMO_TASK_WEB_URL")).TrimEnd('/');
            foreach (var flag in new[] { "Enabled", "BatchCreationEnabled", "ResultCoordinationEnabled", "StudentCreationEnabled", "EnrollmentCreationEnabled", "EnrollmentLifecycleEnabled", "OutcomeContextEnabled" })
                settings["Penta:Tasks:" + flag] = "true";
            if (taskCase == "payments") settings["Penta:Tasks:PaymentCollectionEnabled"] = "true";
            if (taskCase == "classes")
            {
                settings["Penta:Tasks:ClassSessionSchedulingEnabled"] = "true";
                settings["Penta:Tasks:ClassSessionReschedulingEnabled"] = "true";
            }
            settings["Penta:Tasks:BaseUrl"] = taskUrl;
            if(taskCase=="attendance"){
                settings["Penta:TeacherAttendanceConversationEnabled"]="true";
                settings["Penta:TeacherAttendanceConversation:BaseUrl"]=taskUrl;
                settings["Penta:TeacherWorkspaceReadsEnabled"] =
                    (Environment.GetEnvironmentVariable("QA_DEMO_TEACHER_WORKSPACE") == "1").ToString();
            }
            if (taskCase == "portal") {
                settings["Penta:PortalConversationEnabled"] = "true";
                settings["Penta:PortalConversation:BaseUrl"] = taskUrl;
            }
            if (taskCase == "platform")
            {
                settings["Penta:PlatformConversationEnabled"] = "true";
                settings["Penta:PlatformConversation:BaseUrl"] = taskUrl;
            }
            if (taskCase is "unified" or "classes" or "payments" or "payments")
            {
                settings["Penta:Tasks:UnifiedConversationEnabled"] = "true";
                settings["Penta:Queries:Enabled"] = "true";
                settings["Penta:Queries:BaseUrl"] = taskUrl;
            }
            settings["Penta:Mini:Enabled"] = "false";
        }
        if (queryMode)
        {
            if (!Uri.TryCreate(Environment.GetEnvironmentVariable("QA_DEMO_QUERY_URL"), UriKind.Absolute, out var url) ||
                url.Scheme != "http" || url.Host != "127.0.0.1" || url.AbsolutePath != "/" ||
                url.UserInfo != "" || url.Query != "" || url.Fragment != "" ||
                !int.TryParse(Environment.GetEnvironmentVariable("QA_DEMO_QUERY_SECONDS"), out seconds) || seconds is < 60 or > 900)
                throw new InvalidOperationException("A bounded loopback query fixture is required.");
            settings["Penta:Queries:Enabled"] = "true";
            settings["Penta:Queries:BaseUrl"] = url.AbsoluteUri;
            settings["Penta:Mini:Enabled"] = "false";
        }
        settings["Cors:AllowedOrigins:0"] = origin;
        var expectedTaskSource = Environment.GetEnvironmentVariable("QA_EXPECT_TASK_SOURCE");
        NativeInteractivePlanner? observer = null;
        if (taskMode && expectedTaskSource is not null)
        {
            PentaRequire(System.Text.RegularExpressions.Regex.IsMatch(expectedTaskSource, "^[0-9a-f]{64}$"), "Invalid task source binding.");
            observer = new NativeInteractivePlanner { Source = expectedTaskSource };
        }
        var routeObserver = taskMode && taskCase is "unified" or "classes" or "payments" ? new NativeInteractiveRoute { Source = RequiredUnifiedSource("QA_EXPECT_ROUTE_SOURCE") } : null;
        var queryObserver = taskMode && taskCase is "unified" or "classes" or "payments" ? new NativeInteractiveQuery { Source = RequiredUnifiedSource("QA_EXPECT_QUERY_SOURCE") } : null;
        var portalObserver = taskMode && taskCase == "portal" ? new NativeInteractivePortal { Source = RequiredUnifiedSource("QA_EXPECT_PORTAL_SOURCE") } : null;
        var attendanceObserver=taskMode&&taskCase=="attendance"?new NativeInteractiveAttendance{Source=RequiredUnifiedSource("QA_EXPECT_ATTENDANCE_SOURCE")}:null;
        using var factory = new QaApiFactory(manifest, settings, isolatedTaskPlanner: observer,
            isolatedConversationRouter: routeObserver, isolatedQueryPlanner: queryObserver, isolatedPortalQuestionPlanner: portalObserver,isolatedAttendanceQuestionPlanner:attendanceObserver);
        using var taskHttp = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(140) };
        if (observer is not null) observer.Inner = new PentaTaskPlannerProvider(taskHttp, factory.Services.GetRequiredService<IConfiguration>(), factory.Services.GetRequiredService<IHostEnvironment>());
        if (routeObserver is not null) routeObserver.Inner = new PentaConversationRouter(taskHttp, factory.Services.GetRequiredService<IConfiguration>(), factory.Services.GetRequiredService<IHostEnvironment>());
        if (queryObserver is not null) queryObserver.Inner = new PentaQueryPlanner(taskHttp, factory.Services.GetRequiredService<IConfiguration>(), factory.Services.GetRequiredService<IHostEnvironment>());
        if(attendanceObserver is not null)attendanceObserver.Inner=new PentaAttendanceQuestionPlanner(taskHttp,factory.Services.GetRequiredService<IConfiguration>(),factory.Services.GetRequiredService<IHostEnvironment>());
        if (portalObserver is not null) portalObserver.Inner = new PentaPortalQuestionPlanner(taskHttp, factory.Services.GetRequiredService<IConfiguration>(), factory.Services.GetRequiredService<IHostEnvironment>());
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false, HandleCookies = false });
        client.Timeout = TimeSpan.FromSeconds(150);
        PentaRequire(factory.PreflightPassed, "Interactive demo requires the disposable SQL guard.");
        using (var health = await client.GetAsync("/health"))
            PentaRequire(health.StatusCode == HttpStatusCode.OK, "Demo health check failed.");
        using (var anonymous = await client.GetAsync("/api/academies"))
            PentaRequire(anonymous.StatusCode == HttpStatusCode.Unauthorized, "Demo must require authentication.");
        RecordRuntimeEndpoints(factory, manifest);
        var academy = new Academy { Name = "Lotus Learning Academy — Demo", LegalName = "Synthetic demonstration only",
            SubscriptionPlan = "Professional", SubscriptionStatus = "Active", StudentLimit = 750, StaffLimit = 120,
            EnabledModulesJson = JsonSerializer.Serialize(SubscriptionPlanCatalog.ModulesFor("Professional")), TimeZone = "Asia/Kolkata" };
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var branches = new[] { "Central Campus", "Lakeside Studio" }.Select(name => new Branch {
            AcademyId = academy.Id, Name = name, City = "Bengaluru", State = "Karnataka" }).ToArray();
        var subjects = new[] { "Piano", "Guitar", "Vocals", "Mathematics" };
        var teachers = new[] { ("Nisha", "Iyer"), ("Arjun", "Mehta"), ("Ananya", "Rao"), ("Dev", "Shah") }
            .Select((name, i) => new Teacher { AcademyId = academy.Id, FirstName = name.Item1, LastName = name.Item2,
                EmployeeCode = $"DEMO-T{i + 1:00}", Email = $"teacher{i + 1}@demo.example.invalid", Specialties = subjects[i],
                EmploymentType = "PartTime", JoiningDate = today.AddMonths(-6), BranchId = branches[i % 2].Id }).ToArray();
        var courses = subjects.Select((name, i) => new ProgramCourse { AcademyId = academy.Id, Name = name + " Foundations",
            CourseCode = $"DEMO-C{i + 1:00}", SubjectArea = name, AcademyType = i == 3 ? "School" : "Music",
            Level = "Beginner", IsPublished = true, SessionMinutes = 60, WeeklySessions = 2, DurationMonths = 6 }).ToArray();
        var batches = courses.Select((course, i) => new Batch { AcademyId = academy.Id, CourseId = course.Id,
            Name = subjects[i] + " — " + (i % 2 == 0 ? "Evening" : "Weekend"), BatchCode = $"DEMO-B{i + 1:00}",
            TeacherId = teachers[i].Id, BranchId = branches[i % 2].Id, Capacity = 12, WaitlistCapacity = 3,
            StartDate = today.AddMonths(-1), EndDate = today.AddMonths(5), RoomName = "Room " + (i + 1) }).ToArray();
        var names = new[] { ("Meera", "Kapoor"), ("Riya", "Menon"), ("Aarav", "Sharma"), ("Ishaan", "Patel"),
            ("Tara", "Nair"), ("Kabir", "Das"), ("Sana", "Ali"), ("Vivaan", "Rao"), ("Diya", "Joshi"),
            ("Aria", "Sen"), ("Rohan", "Gupta"), ("Anika", "Shah") };
        var learners = names.Select((name, i) => new Student { AcademyId = academy.Id, FirstName = name.Item1, LastName = name.Item2,
            StudentNumber = $"DEMO-S{i + 1:000}", Email = $"learner{i + 1}@demo.example.invalid", BranchId = branches[i % 2].Id,
            AdmissionDate = today.AddMonths(-2), DateOfBirth = new DateOnly(2012 + i % 5, 2, 12), City = "Bengaluru",
            AdminNotes = "Invented demonstration learner. No customer data." }).ToArray();
        var guardian = new Guardian { AcademyId = academy.Id, FirstName = "Kavya", LastName = "Kapoor", Email = "guardian@demo.example.invalid" };
        var sessions = batches.Select((batch, i) => new ClassSession { AcademyId = academy.Id, BatchId = batch.Id,
            TeacherId = teachers[i].Id, BranchId = batch.BranchId, StartUtc = DateTime.UtcNow.Date.AddDays(1).AddHours(10 + i),
            EndUtc = DateTime.UtcNow.Date.AddDays(1).AddHours(11 + i), RoomName = batch.RoomName }).ToArray();
        var foreignAcademy = new Academy { Name = "Separate synthetic tenant" };
        if (queryMode)
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(academy.TimeZone);
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date.AddHours(8);
            sessions[3].StartUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zone);
            sessions[3].EndUtc = sessions[3].StartUtc.AddHours(1);
        }
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
            db.Add(academy); db.AddRange(branches); db.AddRange(teachers); db.AddRange(courses); db.AddRange(batches);
            db.AddRange(learners); db.Add(guardian); db.AddRange(sessions);
            if (taskMode && taskCase == "platform")
            {
                db.Add(new TenantOnboardingProfile { AcademyId = academy.Id, Status = "InProgress", PrimaryContactEmail = "private-demo-contact@example.invalid" });
                db.AddRange(new PlatformSupportCase { AcademyId = academy.Id, Subject = "Private support demo", Status = "Open", Priority = "Urgent" },
                    new PlatformSupportCase { AcademyId = academy.Id, Subject = "Routine support demo", Status = "Open", Priority = "Normal" },
                    new PlatformSupportCase { AcademyId = academy.Id, Subject = "Resolved support demo", Status = "Resolved", Priority = "High" });
            }
            if (taskMode && taskCase == "attendance" && Environment.GetEnvironmentVariable("QA_DEMO_TEACHER_WORKSPACE") == "1")
            {
                var duplicate = new Student { AcademyId = academy.Id, FirstName = learners[0].FirstName,
                    LastName = learners[0].LastName, StudentNumber = "DEMO-S099" };
                db.Add(duplicate);
                db.Add(new Enrollment { AcademyId = academy.Id, StudentId = duplicate.Id, BatchId = batches[0].Id,
                    StartDate = today.AddMonths(-1), Status = "Active" });
            }
            if (queryMode)
            {
                db.Add(foreignAcademy);
                db.Add(new Teacher { AcademyId = foreignAcademy.Id, FirstName = "Nisha", LastName = "Iyer", Specialties = "Mathematics" });
                db.Add(new Invoice { AcademyId = academy.Id, StudentId = learners[11].Id, InvoiceNumber = "MODEL-USD", TotalAmount = 0.01m, Currency = "USD" });
                db.Add(new Invoice { AcademyId = academy.Id, StudentId = learners[11].Id, InvoiceNumber = "MODEL-EUR", TotalAmount = 90071992547409.91m, Currency = "EUR" });
                db.Add(new AttendanceRecord { AcademyId = academy.Id, ClassSessionId = sessions[3].Id,
                    StudentId = learners[11].Id, Status = "Absent", MarkedAtUtc = DateTime.UtcNow });
            }
            db.Add(new StudentGuardian { AcademyId = academy.Id, StudentId = learners[0].Id, GuardianId = guardian.Id,
                Relationship = "Parent", IsPrimary = true, CanAccessPortal = true, AccessGrantedAtUtc = DateTime.UtcNow });
            foreach (var (learner, i) in learners.Select((learner, i) => (learner, i)))
            {
                db.Add(new Enrollment { AcademyId = academy.Id, StudentId = learner.Id, BatchId = batches[i % 4].Id, StartDate = today.AddMonths(-1) });
                var invoice = new Invoice { AcademyId = academy.Id, StudentId = learner.Id, InvoiceNumber = $"DEMO-INV-{i + 1:000}",
                    TotalAmount = 3000 + i * 250, Currency = "INR", IssuedDate = today.AddDays(-20), DueDate = today.AddDays(i % 3 == 0 ? -5 : 7),
                    Status = i % 5 == 0 ? "Paid" : i % 3 == 1 ? "PartiallyPaid" : "Issued" };
                db.Add(invoice);
                if (i % 5 == 0 || i % 3 == 1) db.Add(new Payment { AcademyId = academy.Id, InvoiceId = invoice.Id,
                    Amount = i % 5 == 0 ? invoice.TotalAmount : 1000, Currency = "INR", Method = "Cash", Status = "Reconciled",
                    PaidAtUtc = DateTime.UtcNow.AddDays(-3), ReconciledAtUtc = DateTime.UtcNow.AddDays(-2) });
            }
            db.Add(new FeePlan { AcademyId = academy.Id, Name = "Monthly tuition", Amount = 3000, Currency = "INR" });
            db.Add(new Expense { AcademyId = academy.Id, Description = "Demo classroom supplies", Category = "Supplies", Amount = 850, BranchId = branches[0].Id });
            await db.SaveChangesAsync();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            foreach (var role in new[] { "Owner", "AcademyAdmin", "Teacher", "Student", "Guardian", "PlatformOwner" })
                if (!await roleManager.RoleExistsAsync(role)) PentaRequire((await roleManager.CreateAsync(new ApplicationRole { Name = role, IsSystemRole = true })).Succeeded, "Demo role creation failed.");
            foreach (var role in new[] { "Owner", "AcademyAdmin", "Teacher", "Student", "Guardian", "PlatformOwner" })
            {
                var address = role.ToLowerInvariant() + "@demo.example.invalid";
                var user = new ApplicationUser { UserName = address, Email = address, EmailConfirmed = true,
                    DisplayName = "Demo " + role, AcademyId = role == "PlatformOwner" ? null : academy.Id,
                    IsPlatformOwner = role == "PlatformOwner", TeacherId = role == "Teacher" ? teachers[0].Id : null,
                    StudentId = role == "Student" ? learners[0].Id : null, GuardianId = role == "Guardian" ? guardian.Id : null };
                PentaRequire((await users.CreateAsync(user, password)).Succeeded && (await users.AddToRoleAsync(user, role)).Succeeded, "Demo identity creation failed.");
            }
        }
        if (taskMode && taskCase == "portal") await SeedInteractivePortalAsync(factory, academy.Id, guardian.Id, learners[0].Id, learners[1].Id, batches[0].Id, batches[1].Id, sessions[0].StartUtc);
        var portalBaseline = taskMode && taskCase == "portal" ? await PortalDemoFingerprint(factory) : null;
        var taskBaseline = taskMode ? taskCase == "payments" ? await PaymentDemoUnchangedLedger(factory, academy.Id) : await TaskDemoFingerprint(factory) : null;
        var taskPeopleBaseline = taskMode && taskCase == "enrollment-lifecycle" ? await LifecycleDemoPeopleFingerprint(factory) : null;
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders(); builder.WebHost.UseUrls($"http://127.0.0.1:{apiPort}");
        await using var bridge = builder.Build();
        bridge.Run(async context =>
        {
            if (context.Connection.RemoteIpAddress is null || !IPAddress.IsLoopback(context.Connection.RemoteIpAddress) ||
                context.Request.Host.Host != "127.0.0.1" || context.Request.Host.Port != apiPort)
            { context.Response.StatusCode = 400; return; }
            using var request = new HttpRequestMessage(new HttpMethod(context.Request.Method), context.Request.Path + context.Request.QueryString);
            if (context.Request.Method is "POST" or "PUT" or "PATCH") request.Content = new StreamContent(context.Request.Body);
            foreach (var header in context.Request.Headers)
            {
                if (header.Key is "Host" or "Connection" or "Transfer-Encoding") continue;
                if (!request.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray())) request.Content?.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
            }
            try
            {
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);
                context.Response.StatusCode = (int)response.StatusCode;
                foreach (var header in response.Headers.Concat(response.Content.Headers))
                    if (header.Key is not ("Transfer-Encoding" or "Connection")) context.Response.Headers[header.Key] = header.Value.ToArray();
                await response.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
            }
            catch (HttpRequestException) { context.Response.StatusCode = 503; }
        });
        await bridge.StartAsync();
        var stop = Path.Combine(manifest.Root, "stop-interactive-demo");
        File.WriteAllText(Path.Combine(manifest.Root, "demo-ready.json"), JsonSerializer.Serialize(new { run = manifest.RunId, academyId = academy.Id,
            origin, api = $"http://127.0.0.1:{apiPort}", learners = learners.Length, teachers = teachers.Length, batches = batches.Length, stop,
            expiresAtUtc = DateTime.UtcNow.AddSeconds(seconds), synthetic = true, queryMode, taskMode, taskCase,
            duplicateBatchName = taskMode ? batches[3].Name : null,
            courseId = taskMode ? (Guid?)courses[3].Id : null,
            foreignAcademyId = queryMode ? (Guid?)foreignAcademy.Id : null,
            attendanceClassId=taskCase=="attendance"?(Guid?)sessions[0].Id:null,
            portalLearnerId = taskCase == "portal" ? (Guid?)learners[0].Id : null,
            portalSiblingId = taskCase == "portal" ? (Guid?)learners[1].Id : null,
            learnerId = learners[11].Id, teacherIds = teachers.Select(x => x.Id).ToArray(),
            batchIds = batches.Select(x => x.Id).ToArray(), classId = sessions[3].Id,
            classStartUtc = taskCase == "classes" ? (DateTime?)DateTime.UtcNow.Date.AddDays(7).AddHours(10) : null }));
        Console.WriteLine($"INTERACTIVE DEMO READY run={manifest.RunId:N} learners=12 teachers=4 batches=4 origin={origin}");
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (!File.Exists(stop) && DateTime.UtcNow < deadline) await Task.Delay(1000);
        await bridge.StopAsync();
        if(taskMode&&taskCase=="attendance")await VerifyInteractiveAttendanceAsync(factory,manifest,academy.Id,sessions[0].Id,learners[0].Id,taskBaseline!,attendanceObserver!);
        else if (taskMode && taskCase == "platform") await VerifyInteractivePlatformAsync(factory, manifest, academy.Id, taskBaseline!);
        else if (taskMode && taskCase == "portal") await VerifyInteractivePortalAsync(factory, manifest, academy.Id, portalBaseline!, portalObserver!);
        else if (taskMode && taskCase == "payments") await VerifyPaymentTaskDemo(factory, manifest, academy.Id, taskBaseline!);
        else if (taskMode && taskCase == "classes") await VerifyClassTaskDemo(factory, manifest, academy.Id, batches[3].Id, teachers[3].Id, taskBaseline!);
        else if (taskMode && taskCase == "enrollment-lifecycle") await VerifyEnrollmentLifecycleDemo(factory, manifest, academy.Id, taskBaseline!, taskPeopleBaseline!);
        else if (taskMode && taskCase == "guardian-cancel") await VerifyGuardianTaskDemo(factory, manifest, academy.Id, courses[3].Id, taskBaseline!);
        else if (taskMode) await VerifyTaskDemo(factory, manifest, academy.Id, courses[3].Id, taskBaseline!, taskCase == "unified");
    }
}
