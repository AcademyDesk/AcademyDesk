# Fresh local owned SQL only. Real auth/API and strict selected finance regression.
param([ValidateSet('ExpenseRecoveryBrowser','ExpenseBranchAcceptance','PayrollAcceptanceBrowser','LegacyCurrencyWrites','ReportingBrowser','CurrencySupport','TeacherAvailability','CloudReturns','AcademicAcceptance','FinanceRecoveryBrowser','PaymentRecoveryBrowser','MusicProgress','ManualControls','CompensationRoundtrip','StudentOnboardingShared','BatchCreationShared','PentaBatchProtected','PentaStudentChain','PentaUnified','PentaAttendanceQuestions','PentaPortalQuestions','PentaTaskPayments','PentaTaskClasses','PentaTaskEnrollmentLifecycle','PentaTaskTeacher','PentaTaskEnrollment','PentaTaskResults','TeacherCreationShared','EnrollmentShared','CollectionRace','AdjustmentRace','Reconciliation','Adjustment','Payroll','Transition','Consumers','Access','AuditBaseline','AuditFixed','PeopleBaseline','PeopleFixed','LinkedBaseline','LinkedFixed','BranchBaseline','BranchFixed','Lookups','Governance','CollectionsBaseline','Collections','InvoiceSettingsBaseline','InvoiceSettings','BranchAddressBaseline','BranchAddress','BatchTimesBaseline','BatchTimes','YearClosure','CoursePrerequisites','CoursePreservation','PromotionDecisions','AssessmentGrades','AssessmentRoster','AssessmentAccess','AssessmentOptions','AttendanceNotes','CalendarDetails','ScheduleDefaults','LeaveIdentity','MakeupLocation','RoleReplacement','RoleRevocation','SessionRevocationRepair','SessionRevocation','RefreshConcurrency','SessionRefresh','BrowserSession','BrowserProvisioning','ProvisioningConflict','ProvisioningConcurrency','AcademyProvisioning','PortalProvisioning','PlatformProvisioning','TrialDuration','TenantPlan','PlatformBilling','ActivityDeletion','AnnouncementAudience','GuardianFlags','CertificateFamily','CertificateEnrollment','ComplianceIdentity','ResourceScope','PracticeIdentity','SubmissionIdentity','ReviewContext','MarketingConsent','TemplateState','PreferenceAccess','InboxLifecycle','NotificationChannel','CommunicationRoundtrip','BatchPreservationBaseline','BatchPreservation','ClassMedia','FinanceIntegrity','RecordIntegrity','WorkItemIntegrity','ExportSecurity','Recovery','PentaFoundation','PentaOnboardingProtected','PentaTeacherProtected','PentaHostMigration')][string]$Module = 'Reconciliation', [string]$HarnessPath = '')
$ErrorActionPreference = 'Stop'
$qaRepo = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
if ($HarnessPath) {
    $HarnessPath = (Resolve-Path -LiteralPath $HarnessPath).Path
    if (!(Test-Path -LiteralPath $HarnessPath -PathType Leaf) -or [IO.Path]::GetFileName($HarnessPath) -ne 'SqlHarness.dll') { throw 'An existing SqlHarness.dll is required before SQL provisioning.' }
}
if ($env:QA_CLOUD_FINANCE_RECONCILIATION -and ($env:QA_CLOUD_FINANCE_RECONCILIATION -ne '1' -or $Module -notin @('Payroll','FinanceIntegrity','Adjustment','Transition','Reconciliation','CollectionRace','AdjustmentRace','EnrollmentShared','StudentOnboardingShared','BatchCreationShared','PentaBatchProtected','PentaStudentChain','PentaUnified','PentaAttendanceQuestions','PentaPortalQuestions','PentaTaskPayments','PentaTaskClasses','PentaTaskEnrollmentLifecycle','PentaTaskTeacher','PentaTaskEnrollment','PentaTaskResults','TeacherCreationShared','WorkItemIntegrity','ExportSecurity','Recovery','RoleReplacement','RoleRevocation','SessionRevocationRepair','SessionRefresh','RefreshConcurrency','CompensationRoundtrip','ManualControls','MusicProgress','PaymentRecoveryBrowser','FinanceRecoveryBrowser','AcademicAcceptance','CloudReturns','TeacherAvailability','CurrencySupport','PlatformBilling','ReportingBrowser','LegacyCurrencyWrites','PayrollAcceptanceBrowser','ExpenseBranchAcceptance','ExpenseRecoveryBrowser','PentaFoundation','PentaOnboardingProtected','PentaTeacherProtected','PentaHostMigration'))) { throw 'Invalid bounded finance validation mode.' }
$qaRun = [Guid]::NewGuid().ToString('N')
$qaContainer = "academydesk-qa-$qaRun"
$qaPreviousSa = $env:QA_SQL_SA_PASSWORD
$qaPreviousMssql = $env:MSSQL_SA_PASSWORD
$qaStarted = [DateTime]::UtcNow
. (Join-Path $qaRepo 'QA/tools/SqlHarness/DemoSqlPort.ps1')
$qaSqlPublish = Get-QaSqlPublish -InteractiveDemo ($env:QA_INTERACTIVE_DEMO -eq '1')
$qaSwitch = switch ($Module) { 'PentaAttendanceQuestions' { '--audit-attendance-questions' }; 'PentaPortalQuestions' { '--audit-portal-questions' }; 'PentaTaskPayments' { '--audit-task-payments' }; 'PentaTaskClasses' { '--audit-task-classes' }; 'PentaUnified' { '--audit-unified-conversation' }; 'PentaTaskEnrollmentLifecycle' { '--audit-task-enrollment-lifecycle' }; 'PentaTaskTeacher' { '--audit-task-teacher' }; 'PentaStudentChain' { '--audit-student-chain' }; 'PentaTaskEnrollment' { '--audit-task-enrollment' }; 'PentaTaskResults' { '--audit-task-results' }; 'PentaBatchProtected' { '--audit-task-batch' }; 'BatchCreationShared' { '--audit-batch-creation-shared' }; 'StudentOnboardingShared' { '--audit-student-onboarding-shared' }; 'TeacherCreationShared' { '--audit-teacher-creation-service' }; 'EnrollmentShared' { '--audit-enrollment-shared' }; 'CollectionRace' { '--finance-collection-race' }; 'AdjustmentRace' { '--finance-adjustment-race' }; 'YearClosure' { '--audit-year-closure' }; 'CoursePrerequisites' { '--audit-course-prerequisites' }; 'CoursePreservation' { '--audit-course-preservation' }; 'PromotionDecisions' { '--audit-promotion-decisions' }; 'Adjustment' { '--finance-adjustment' }; 'Payroll' { '--payroll-net' }; 'Transition' { '--payment-transition' }; 'Consumers' { '--finance-consumers' }; 'Access' { '--finance-access' }; 'Lookups' { '--finance-lookups' }; 'Governance' { '--finance-governance' }; 'CollectionsBaseline' { '--collections-baseline' }; 'Collections' { '--collections-balance' }; 'InvoiceSettingsBaseline' { '--invoice-settings-baseline' }; 'InvoiceSettings' { '--invoice-settings' }; 'BatchTimesBaseline' { '--audit-batch-times-baseline' }; 'BatchTimes' { '--audit-batch-times-fixed' }; 'BatchPreservationBaseline' { '--audit-batch-preservation-baseline' }; 'BatchPreservation' { '--audit-batch-preservation-fixed' }; 'BranchAddressBaseline' { '--audit-branch-address-baseline' }; 'BranchAddress' { '--audit-branch-address-fixed' }; 'AuditBaseline' { '--audit-baseline' }; 'AuditFixed' { '--audit-fixed' }; 'PeopleBaseline' { '--audit-people-baseline' }; 'PeopleFixed' { '--audit-people-fixed' }; 'LinkedBaseline' { '--audit-linked-baseline' }; 'LinkedFixed' { '--audit-linked-fixed' }; 'BranchBaseline' { '--audit-branch-baseline' }; 'BranchFixed' { '--audit-branch-fixed' }; default { '--finance-reconciliation' } }
try {
    if ($Module -eq 'MusicProgress') { $qaSwitch = '--audit-music-progress' }
    if ($Module -eq 'CurrencySupport') { $qaSwitch = '--audit-currency-support' }
    if ($Module -eq 'TeacherAvailability') { $qaSwitch = '--audit-teacher-availability' }
    if ($Module -eq 'CloudReturns') { $qaSwitch = '--audit-cloud-returns' }
    if ($Module -eq 'AcademicAcceptance') { $qaSwitch = '--audit-academic-acceptance' }
    if ($Module -eq 'ExpenseRecoveryBrowser') { $qaSwitch = '--audit-expense-recovery-browser' }
    if ($Module -eq 'ExpenseBranchAcceptance') { $qaSwitch = '--audit-expense-branch-acceptance' }
    if ($Module -eq 'PayrollAcceptanceBrowser') { $qaSwitch = '--audit-payroll-acceptance-browser' }
    if ($Module -eq 'LegacyCurrencyWrites') { $qaSwitch = '--audit-legacy-currency-writes' }
    if ($Module -eq 'ReportingBrowser') { $qaSwitch = '--audit-reporting-browser' }
    if ($Module -eq 'FinanceRecoveryBrowser') { $qaSwitch = '--audit-finance-recovery-browser' }
    if ($Module -eq 'PaymentRecoveryBrowser') { $qaSwitch = '--audit-payment-recovery-browser' }
    if ($Module -eq 'ManualControls') { $qaSwitch = '--audit-manual-controls' }
    if ($Module -eq 'CompensationRoundtrip') { $qaSwitch = '--audit-compensation-roundtrip' }
    if ($Module -eq 'PentaFoundation') { $qaSwitch = '--audit-penta-foundation' }
    if ($Module -eq 'PentaOnboardingProtected') { $qaSwitch = '--audit-penta-onboarding-protected' }
    if ($Module -eq 'PentaTeacherProtected') { $qaSwitch = '--audit-penta-teacher-protected' }
    if ($Module -eq 'PentaHostMigration') { $qaSwitch = '--audit-penta-host-migration' }
    if ($Module -eq 'Recovery') { $qaSwitch = '--audit-recovery' }
    if ($Module -eq 'ExportSecurity') { $qaSwitch = '--audit-export-security' }
    if ($Module -eq 'WorkItemIntegrity') { $qaSwitch = '--audit-work-item-integrity' }
    if ($Module -eq 'RecordIntegrity') { $qaSwitch = '--audit-record-integrity' }
    if ($Module -eq 'FinanceIntegrity') { $qaSwitch = '--audit-finance-integrity' }
    if ($Module -eq 'ClassMedia') { $qaSwitch = '--class-media' }
    if ($Module -eq 'AssessmentGrades') { $qaSwitch = '--audit-assessment-grades' }
    if ($Module -eq 'AssessmentRoster') { $qaSwitch = '--audit-assessment-roster' }
    if ($Module -eq 'AssessmentAccess') { $qaSwitch = '--audit-assessment-access' }
    if ($Module -eq 'AssessmentOptions') { $qaSwitch = '--audit-assessment-options' }
    if ($Module -eq 'AttendanceNotes') { $qaSwitch = '--audit-attendance-notes' }
    if ($Module -eq 'CalendarDetails') { $qaSwitch = '--audit-calendar-details' }
    if ($Module -eq 'ScheduleDefaults') { $qaSwitch = '--audit-schedule-defaults' }
    if ($Module -eq 'LeaveIdentity') { $qaSwitch = '--audit-leave-identity' }
    if ($Module -eq 'MakeupLocation') { $qaSwitch = '--audit-makeup-location' }
    if ($Module -eq 'PreferenceAccess') { $qaSwitch = '--audit-preference-access' }
    if ($Module -eq 'TemplateState') { $qaSwitch = '--audit-template-state' }
    if ($Module -eq 'ResourceScope') { $qaSwitch = '--audit-resource-scope' }
    if ($Module -eq 'CertificateFamily') { $qaSwitch = '--audit-certificate-family' }
    if ($Module -eq 'GuardianFlags') { $qaSwitch = '--audit-guardian-flags' }
    if ($Module -eq 'AnnouncementAudience') { $qaSwitch = '--audit-announcement-audience' }
    if ($Module -eq 'ActivityDeletion') { $qaSwitch = '--audit-activity-deletion' }
    if ($Module -eq 'PlatformBilling') { $qaSwitch = '--audit-platform-billing' }
    if ($Module -eq 'TenantPlan') { $qaSwitch = '--audit-tenant-plan' }
    if ($Module -eq 'TrialDuration') { $qaSwitch = '--audit-trial-duration' }
    if ($Module -eq 'PlatformProvisioning') { $qaSwitch = '--audit-platform-provisioning' }
    if ($Module -eq 'PortalProvisioning') { $qaSwitch = '--audit-portal-provisioning' }
    if ($Module -eq 'AcademyProvisioning') { $qaSwitch = '--audit-academy-provisioning' }
    if ($Module -eq 'ProvisioningConcurrency') { $qaSwitch = '--audit-provisioning-concurrency' }
    if ($Module -eq 'ProvisioningConflict') { $qaSwitch = '--audit-provisioning-conflict' }
    if ($Module -eq 'BrowserSession') { $qaSwitch = '--browser-session' }
    if ($Module -eq 'BrowserProvisioning') { $qaSwitch = '--browser-provisioning' }
    if ($Module -eq 'RoleReplacement') { $qaSwitch = '--audit-role-replacement' }
    if ($Module -eq 'RoleRevocation') { $qaSwitch = '--audit-role-revocation-fixed' }
    if ($Module -eq 'SessionRevocationRepair') { $qaSwitch = '--audit-session-revocation-repair' }
    if ($Module -eq 'SessionRevocation') { $qaSwitch = '--audit-session-revocation' }
    if ($Module -eq 'SessionRefresh') { $qaSwitch = '--audit-session-refresh' }
    if ($Module -eq 'RefreshConcurrency') { $qaSwitch = '--audit-refresh-concurrency' }
    if ($Module -eq 'CertificateEnrollment') { $qaSwitch = '--audit-certificate-enrollment' }
    if ($Module -eq 'ComplianceIdentity') { $qaSwitch = '--audit-compliance-identity' }
    if ($Module -eq 'PracticeIdentity') { $qaSwitch = '--audit-practice-identity' }
    if ($Module -eq 'SubmissionIdentity') { $qaSwitch = '--audit-submission-identity' }
    if ($Module -eq 'ReviewContext') { $qaSwitch = '--audit-review-context' }
    if ($Module -eq 'MarketingConsent') { $qaSwitch = '--audit-marketing-consent' }
    if ($Module -eq 'InboxLifecycle') { $qaSwitch = '--audit-inbox-lifecycle' }
    if ($Module -eq 'NotificationChannel') { $qaSwitch = '--audit-notification-channel' }
    if ($Module -eq 'CommunicationRoundtrip') { $qaSwitch = '--audit-communication-roundtrip' }
    $env:QA_SQL_SA_PASSWORD = 'Qa!a9' + [Guid]::NewGuid().ToString('N')
    $env:MSSQL_SA_PASSWORD = $env:QA_SQL_SA_PASSWORD
    $qaParentLabels = @()
    if ($env:QA_DEMO_QUERIES -eq '1' -or $env:QA_DEMO_TASKS -eq '1') {
        if ($Module -ne 'PentaFoundation' -or $env:QA_PENTA_MODEL_PARENT_RUN -notmatch '^[0-9a-f]{32}$') { throw 'Invalid model fixture parent.' }
        $qaParentLabels = @('--label', "academydesk.qa.parent=$env:QA_PENTA_MODEL_PARENT_RUN")
    }
    if ($env:QA_CLOUD_FINANCE_RECONCILIATION -eq '1') {
        $qaMemoryMb = if ($Module -in @('ManualControls','MusicProgress','PaymentRecoveryBrowser','FinanceRecoveryBrowser','AcademicAcceptance','CloudReturns','TeacherAvailability','CurrencySupport','PlatformBilling','ReportingBrowser','LegacyCurrencyWrites','PayrollAcceptanceBrowser','ExpenseBranchAcceptance','ExpenseRecoveryBrowser')) { 1024 } else { 1536 }
        $qaId = docker run -d @qaParentLabels --pull=never --memory 2g --cpus 2 --name $qaContainer --hostname $qaContainer --label "academydesk.qa.run=$qaRun" -e ACCEPT_EULA=Y -e MSSQL_PID=Developer -e "MSSQL_MEMORY_LIMIT_MB=$qaMemoryMb" -e MSSQL_SA_PASSWORD -p $qaSqlPublish mcr.microsoft.com/mssql/server:2022-latest
    } else {
    $qaId = docker run -d --name $qaContainer --hostname $qaContainer --label "academydesk.qa.run=$qaRun" -e ACCEPT_EULA=Y -e MSSQL_PID=Developer -e MSSQL_SA_PASSWORD -p $qaSqlPublish mcr.microsoft.com/mssql/server:2022-latest
    }
    if ($LASTEXITCODE -ne 0) { throw 'Could not create isolated SQL container.' }
    Write-Output "QA $Module run=$qaRun container=$qaContainer started=$($qaStarted.ToString('o'))"
    $qaReady = $false
    for ($qaAttempt=0; $qaAttempt -lt 30; $qaAttempt++) {
        $qaLogs = docker logs $qaContainer 2>&1
        if ($qaLogs -match 'SQL Server is now ready for client connections') { $qaReady=$true; break }
        Start-Sleep -Seconds 2
    }
    if (!$qaReady) { throw "Readiness failed; retained exact owned container $qaContainer" }
    $qaPort = [int]((docker port $qaContainer 1433/tcp).Trim().Split(':')[-1])
    Write-Output "QA SQL port=$qaPort"
    if ($env:QA_INTERACTIVE_DEMO -eq '1') {
        $qaExpectedPort = [int]($qaSqlPublish.Split(':')[1])
        $qaPortConfig = docker inspect $qaContainer | ConvertFrom-Json
        if ($LASTEXITCODE -ne 0 -or $qaPort -ne $qaExpectedPort -or
            $qaPortConfig[0].HostConfig.PortBindings.'1433/tcp'[0].HostPort -ne "$qaExpectedPort" -or
            $qaPortConfig[0].NetworkSettings.Ports.'1433/tcp'[0].HostIp -ne '127.0.0.1') {
            throw 'Demo SQL fixed loopback binding was not preserved.'
        }
        Write-Output 'QA SQL explicit restart-stable loopback binding PASS'
    }
    Push-Location -LiteralPath $qaRepo
    try {
        if ($HarnessPath) {
            $qaCommand = @($HarnessPath, $qaRun, $qaPort, $qaContainer, $qaSwitch)
        } elseif ($Module -in @('CoursePreservation','CoursePrerequisites','YearClosure','PromotionDecisions','AssessmentGrades','AssessmentRoster','AssessmentAccess','AssessmentOptions','AttendanceNotes','CalendarDetails','ScheduleDefaults','LeaveIdentity','MakeupLocation','RoleReplacement','RoleRevocation','SessionRevocationRepair','SessionRevocation','RefreshConcurrency','SessionRefresh','BrowserSession','BrowserProvisioning','ProvisioningConflict','ProvisioningConcurrency','AcademyProvisioning','PortalProvisioning','PlatformProvisioning','TrialDuration','TenantPlan','PlatformBilling','ActivityDeletion','AnnouncementAudience','GuardianFlags','CertificateFamily','CertificateEnrollment','ComplianceIdentity','ResourceScope','PracticeIdentity','SubmissionIdentity','ReviewContext','MarketingConsent','TemplateState','PreferenceAccess','InboxLifecycle','NotificationChannel','CommunicationRoundtrip')) {
            $qaArtifact = switch ($Module) { 'YearClosure' { 'year-closure-sql' }; 'CoursePrerequisites' { 'prerequisite-sql' }; 'PromotionDecisions' { 'promotion-sql' }; 'AssessmentGrades' { 'assessment-grade-sql' }; 'AssessmentRoster' { 'assessment-roster-sql' }; 'AssessmentAccess' { 'assessment-access-sql' }; 'AssessmentOptions' { 'assessment-options-sql' }; 'AttendanceNotes' { 'attendance-notes-sql' }; 'CalendarDetails' { 'calendar-details-sql' }; 'ScheduleDefaults' { 'schedule-defaults-sql' }; 'LeaveIdentity' { 'leave-identity-sql' }; 'MakeupLocation' { 'makeup-location-sql' }; 'ProvisioningConflict' { 'provisioning-conflict-sql' }; 'ProvisioningConcurrency' { 'provisioning-concurrency-sql' }; 'AcademyProvisioning' { 'academy-provisioning-sql-final' }; 'PortalProvisioning' { 'portal-provisioning-sql-final' }; 'PlatformProvisioning' { 'platform-provisioning-sql' }; 'TrialDuration' { 'trial-duration-sql' }; 'TenantPlan' { 'tenant-plan-sql-baseline' }; 'PlatformBilling' { 'platform-billing-sql-baseline' }; 'ActivityDeletion' { 'activity-deletion-sql-baseline' }; 'AnnouncementAudience' { 'announcement-audience-sql-baseline' }; 'GuardianFlags' { 'guardian-flags-sql-baseline' }; 'CertificateFamily' { 'certificate-family-sql' }; 'CertificateEnrollment' { 'certificate-enrollment-sql-final' }; 'ComplianceIdentity' { 'compliance-identity-sql-final' }; 'ResourceScope' { 'resource-scope-sql' }; 'PracticeIdentity' { 'practice-identity-sql' }; 'SubmissionIdentity' { 'submission-identity-sql' }; 'ReviewContext' { 'review-context-sql' }; 'MarketingConsent' { 'marketing-consent-sql' }; 'TemplateState' { 'template-state-sql' }; 'PreferenceAccess' { 'preference-access-sql' }; 'InboxLifecycle' { 'inbox-lifecycle-sql' }; 'NotificationChannel' { 'notification-channel-sql' }; 'CommunicationRoundtrip' { 'communication-roundtrip-sql' }; default { 'course-sql' } }
            if ($Module -eq 'BrowserSession') { $qaArtifact = 'session-browser-sql' }
            if ($Module -eq 'BrowserProvisioning') { $qaArtifact = 'provisioning-ui-sql' }
            if ($Module -eq 'RoleReplacement') { $qaArtifact = 'role-replacement-sql' }
            if ($Module -eq 'RoleRevocation') { $qaArtifact = 'role-revocation-sql' }
            if ($Module -eq 'SessionRevocationRepair') { $qaArtifact = 'session-revocation-repair-sql' }
            if ($Module -eq 'SessionRevocation') { $qaArtifact = 'session-revocation-sql' }
            if ($Module -eq 'SessionRefresh') { $qaArtifact = 'session-refresh-sql' }
            if ($Module -eq 'RefreshConcurrency') { $qaArtifact = 'refresh-concurrency-sql' }
            if ($Module -eq 'ProvisioningConflict') { $qaArtifact = if ($env:QA_PROVISIONING_CONFLICT_BASELINE -eq '1') { 'provisioning-conflict-sql-classified' } else { 'provisioning-conflict-sql-final' } }
            if ($Module -eq 'CertificateFamily' -and $env:QA_CERTIFICATE_FAMILY_BASELINE -ne '1') { $qaArtifact = 'certificate-family-sql-final' }
            if ($Module -eq 'GuardianFlags' -and $env:QA_GUARDIAN_FLAGS_BASELINE -ne '1') { $qaArtifact = 'guardian-flags-sql-final' }
            if ($Module -eq 'AnnouncementAudience' -and $env:QA_ANNOUNCEMENT_AUDIENCE_BASELINE -ne '1') { $qaArtifact = 'announcement-audience-sql-final' }
            if ($Module -eq 'ActivityDeletion' -and $env:QA_ACTIVITY_DELETION_BASELINE -ne '1') { $qaArtifact = 'activity-deletion-sql-final' }
            if ($Module -eq 'PlatformBilling' -and $env:QA_PLATFORM_BILLING_BASELINE -ne '1') { $qaArtifact = 'platform-billing-sql-final' }
            if ($Module -eq 'TenantPlan' -and $env:QA_TENANT_PLAN_BASELINE -ne '1') { $qaArtifact = 'tenant-plan-sql-final' }
            $qaHarness = Join-Path $qaRepo ".build-check/$qaArtifact/bin/SqlHarness/debug/SqlHarness.dll"
            if (!(Test-Path -LiteralPath $qaHarness)) { throw 'Build the isolated Course SQL harness first.' }
            $qaCommand = @($qaHarness, $qaRun, $qaPort, $qaContainer, $qaSwitch)
        } else { $qaCommand = @('run', '--project', 'QA/tools/SqlHarness/SqlHarness.csproj', '--no-build', '--', $qaRun, $qaPort, $qaContainer, $qaSwitch) }
        dotnet @qaCommand 2>&1 | ForEach-Object {
            $qaLine=$_.ToString()
            if ($qaLine -match '^QA (failure frame|client failure): ') { Write-Output $qaLine; return }
            # Publish source locations only, never raw stack arguments or SQL
            # connection details, so CI summaries remain useful without logs.
            if ($qaLine -match '\bat SqlHarnessEntryPoint\..+ in .+[/\\](?<file>[A-Za-z0-9_.-]+\.cs):line (?<line>[0-9]+)') {
                Write-Output "QA failure frame: $($Matches.file):$($Matches.line)"
                return
            }
            if ($qaLine -match '^(GRADE|ROSTER|ACADEMICACCESS|ACADEMICOPTIONS|ATTENDANCENOTES|CALENDARDETAILS|SCHEDULEDEFAULTS|LEAVEIDENTITY|MAKEUPLOCATION|CHANNELROUNDTRIP|CHANNELCHOICE|INBOXLIFE|CONSENTACCESS|TEMPLATESTATE|MARKETING|REVIEWCONTEXT|SUBMISSIONIDENTITY|PRACTICEIDENTITY|RESOURCESCOPE|COMPLIANCE|CERTIFICATE|CERTFAMILY|GUARDIANFLAGS|ANNOUNCEMENTAUDIENCE|ACTIVITYDELETE|PLATFORMBILLING|TENANTPLAN|TRIALDURATION|PLATFORMPROVISION|PORTALPROVISION|ACADEMYPROVISION|PROVISIONRACE|PROVISIONCONFLICT|ROLEREPLACE|ROLESESSION|PROVISIONUI|SESSIONBROWSER|SESSIONREVOCATION|SESSIONREFRESH|REFRESHFLIGHT)') { Write-Output $qaLine; return }
            if ($qaLine -match '^(EXPENSEBROWSER|EXPENSEACCEPT|PAYROLLBROWSER|LEGACYCURRENCY|REPORTING|CURRENCYSUPPORT|PLATFORMBILLING REGRESSION|AVAILABILITY|CLOUDRETURN|ACADEMICACCEPT|C9FINANCE|C9PAYMENT|MUSICPROGRESS|PENTA|WORKITEM|EXPORTSECURITY|RECOVERY|RECORDINTEGRITY|SECURITY-FILE|MEDIA|CLASSMATERIAL|Runtime inventory|Created run-owned|HTTP controls|Tenant controls|FINANCE|ADJUSTMENT|PAYROLL|TRANSITION|CONSUMER|ACCESS|AUDIT|PEOPLE|LINKED|BRANCH|BATCHPRESERVE|BATCHTIMES|COURSEPRESERVE|PREREQUISITE|YEARCLOSURE|PROMOTION|LOOKUP|GOVERNANCE|COLLECTIONS|INVOICESETTINGS|Negative cleanup|PASS:|Unhandled exception)' -or $_ -is [System.Management.Automation.ErrorRecord]) { Write-Output $qaLine }
        }
        $qaExit=$LASTEXITCODE
    } finally { Pop-Location }
    Write-Output "QA $Module exit=$qaExit elapsedSeconds=$([Math]::Round(([DateTime]::UtcNow-$qaStarted).TotalSeconds,1))"
    if ($qaExit -ne 0) { throw "Regression failed; retained exact owned container $qaContainer" }
    $qaInspect=docker inspect $qaContainer | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or $qaInspect[0].Name -ne "/$qaContainer" -or $qaInspect[0].Config.Labels.'academydesk.qa.run' -ne $qaRun -or $qaInspect[0].NetworkSettings.Ports.'1433/tcp'[0].HostIp -ne '127.0.0.1') { throw 'Refused container cleanup: ownership mismatch.' }
    docker stop $qaContainer
    if ($LASTEXITCODE -ne 0) { throw 'Owned container stop failed.' }
    docker rm $qaContainer
    if ($LASTEXITCODE -ne 0) { throw 'Owned container removal failed.' }
} finally {
    $env:QA_SQL_SA_PASSWORD=$qaPreviousSa
    $env:MSSQL_SA_PASSWORD=$qaPreviousMssql
}
