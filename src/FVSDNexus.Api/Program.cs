using Azure.Core;
using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using FVSDNexus.Api.Dataverse;
using FVSDNexus.Api.Documents;
using FVSDNexus.Api.Docusign;
using FVSDNexus.Api.DevelopmentRoles;
using FVSDNexus.Api.Authentication;
using FVSDNexus.Api.CopilotAccess;
using FVSDNexus.Api.FoundryCopilot;
using FVSDNexus.Api.SemanticModel;
using FVSDNexus.Api.SessionContext;
using FVSDNexus.Api.WorkIq;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Identity.Web;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Identity.Web.TokenCacheProviders.Distributed;
using OpenTelemetry.Trace;
using System.Security.Claims;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDocusign(builder.Configuration);
var pdfRuntime = PdfSharpRuntime.Initialize(builder.Configuration["PdfRendering:LicenseKey"]);
builder.Services.AddSingleton(pdfRuntime);
builder.Services.AddSingleton<UserGuideAssets>();
builder.Services.AddSingleton<IUserGuideDocuments, UserGuideDocuments>();

builder.Services.AddOptions<FabricSemanticModelOptions>()
    .Bind(builder.Configuration.GetSection(FabricSemanticModelOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<DataverseOptions>()
    .Bind(builder.Configuration.GetSection(DataverseOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<DevelopmentRoleOptions>()
    .Bind(builder.Configuration.GetSection(DevelopmentRoleOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(options => DevelopmentRoleNames.IsValid(options.DefaultRole), "The default development role is not supported.")
    .ValidateOnStart();

builder.Services.AddOptions<CopilotAccessOptions>()
    .Bind(builder.Configuration.GetSection(CopilotAccessOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddMemoryCache();

builder.Services.AddOptions<FoundryCopilotOptions>()
    .Bind(builder.Configuration.GetSection(FoundryCopilotOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton<IDevelopmentRoleService, DevelopmentRoleService>();
builder.Services.AddScoped<IStudentPlanPdfRenderer, PdfSharpStudentPlanRenderer>();
builder.Services.AddScoped<IScreenerReportPdfRenderer, PdfSharpScreenerReportRenderer>();
builder.Services.AddSingleton<ScreenerReportSnapshots>();
builder.Services.AddSingleton<CompletionsReportSnapshots>();
builder.Services.AddSingleton<ICompletionsReportPdfRenderer, PdfSharpCompletionsReportRenderer>();
builder.Services.AddSingleton<StudentPlanCompositionTicket>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SchoolYearSessionContext>();
builder.Services.AddSingleton<IWorkIqHandoffStore, WorkIqHandoffStore>();
builder.Services.AddSingleton<TokenCredential>(_ =>
{
    // Local development runs outside Azure, so it cannot use the App Service
    // managed-identity endpoint. Use the developer's explicit Azure CLI session
    // locally and retain managed identity as the governed production path.
    if (builder.Environment.IsDevelopment())
    {
        return new AzureCliCredential();
    }

    return new DefaultAzureCredential(new DefaultAzureCredentialOptions
    {
        ExcludeInteractiveBrowserCredential = true,
        ExcludeAzureCliCredential = true,
        ExcludeAzureDeveloperCliCredential = true,
        ExcludeVisualStudioCredential = true,
        ExcludeVisualStudioCodeCredential = true
    });
});

var downstreamAuthentication = builder.Services
    .AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApp(builder.Configuration.GetSection("AzureAd"))
    // Entra authorization-code requests can target only one downstream resource.
    // Dataverse is acquired at sign-in; already-consented Fabric access is acquired silently when needed.
    .EnableTokenAcquisitionToCallDownstreamApi(
        [
            builder.Configuration["Dataverse:Scope"]!
        ]);
if (builder.Environment.IsDevelopment())
{
    // Retain delegated tokens when the local PDF/API code is rebuilt. The browser
    // cookie already survives these restarts; an in-memory cache did not.
    var cacheDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FVSDNexus", "DevelopmentTokenCache", builder.Configuration["AzureAd:ClientId"]!);
    downstreamAuthentication.AddDistributedTokenCaches();
    builder.Services.AddSingleton<IDistributedCache>(services => new DevelopmentTokenCache(cacheDirectory,
        services.GetRequiredService<IDataProtectionProvider>(), services.GetRequiredService<TimeProvider>()));
    builder.Services.Configure<MsalDistributedTokenCacheAdapterOptions>(options => options.DisableL1Cache = true);
}
else
{
    downstreamAuthentication.AddInMemoryTokenCaches();
}

builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
    .Configure<SchoolYearSessionContext>((options, schoolYears) =>
    {
        options.Events ??= new CookieAuthenticationEvents();
        var existingOnSigningIn = options.Events.OnSigningIn;
        var existingOnValidatePrincipal = options.Events.OnValidatePrincipal;
        options.Events.OnSigningIn = async context =>
        {
            await existingOnSigningIn(context);
            schoolYears.EnsureCurrentSchoolYearClaim(context.Principal);
        };
        options.Events.OnValidatePrincipal = async context =>
        {
            await existingOnValidatePrincipal(context);
            if (context.Principal?.HasClaim(claim => claim.Type == SchoolYearSessionContext.ClaimType) == false)
            {
                schoolYears.EnsureCurrentSchoolYearClaim(context.Principal);
                context.ShouldRenew = true;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddHttpClient<IPowerBiSemanticModelClient, PowerBiSemanticModelClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddHttpClient<IDataverseAccessContextClient, DataverseAccessContextClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddHttpClient<IPlanComposerPreferencesClient, DataversePlanComposerPreferencesClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddHttpClient<IDataverseAssessmentWorkspaceClient, DataverseAssessmentWorkspaceClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddHttpClient<ICopilotAccessClient, CopilotAccessClient>((services, client) =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<CopilotAccessOptions>>().Value;
    client.BaseAddress = options.ApiBaseUrl;
    client.Timeout = TimeSpan.FromSeconds(15);
});

builder.Services.AddHttpClient<IFoundryCopilotClient, FoundryCopilotClient>((services, client) =>
{
    var options = services.GetRequiredService<IOptions<FoundryCopilotOptions>>().Value;
    client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
});

if (!string.IsNullOrWhiteSpace(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
{
    builder.Services.AddOpenTelemetry()
        .UseAzureMonitor()
        .WithTracing(tracing => tracing
            .AddSource(PowerBiSemanticModelClient.ActivitySourceName)
            .AddSource(DataverseAccessContextClient.ActivitySourceName));
}

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();
if (args.Length == 2 && args[0] == "--pdf-user-guide")
{
    if (!app.Environment.IsDevelopment() || !pdfRuntime.Licensed)
        throw new InvalidOperationException("Guide PDF proofs require local development and the configured PDFsharp licence.");
    var guide = await app.Services.GetRequiredService<IUserGuideDocuments>().GetPdfAsync();
    var outputPath = Path.GetFullPath(args[1]);
    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
    await File.WriteAllBytesAsync(outputPath, guide.Content);
    Console.WriteLine(JsonSerializer.Serialize(new { path = outputPath, bytes = guide.Content.Length }));
    return;
}
if (args.Length is 2 or 3 && args[0] is "--pdf-opening-sample" or "--pdf-coding-sample" or "--pdf-screeners-sample" or "--pdf-interventions-sample" or "--pdf-literacy-sample" or "--pdf-fmcs-sample" or "--pdf-rlns-sample" or "--pdf-mathematics-sample" or "--pdf-curriculum-sample" or "--pdf-orientation-sample" or "--pdf-catalog-sample" or "--pdf-orf-sample" or "--pdf-word-study-sample" or "--pdf-writing-snapshot-sample" or "--pdf-goals-sample" or "--pdf-strengths-sample" or "--pdf-comments-sample" or "--pdf-grouping-sample" or "--pdf-contents-sample" or "--pdf-date-filter-sample" or "--pdf-behaviour-sample" or "--pdf-reflection-sample")
{
    if (!app.Environment.IsDevelopment() || !pdfRuntime.Licensed)
        throw new InvalidOperationException("Licensed PDF layout samples are available only in local development.");
    var signerCount = args.Length == 3 && int.TryParse(args[2], out var count) ? count : 4;
    if (signerCount is < 0 or > 50) throw new ArgumentException("Use between zero and 50 synthetic signatories.");
    var sample = StudentPlanOpeningPageSamples.Create(signerCount);
    Directory.CreateDirectory(args[1]);
    foreach (var compressed in new[] { false, true })
    {
        if (args[0] == "--pdf-reflection-sample")
        {
            foreach (var scenario in new[] { "with-behaviour-flow", "with-behaviour-break", "without-behaviour", "stress", "empty" })
            foreach (var details in new[] { false, true })
            {
                var blocks = StudentPlanReflectionTransitionPrintSamples.Blocks(scenario.StartsWith("with-", StringComparison.Ordinal),
                    scenario == "with-behaviour-break", details, scenario == "stress", scenario == "empty");
                var proof = StudentPlanPdfCompiler.RenderBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, blocks);
                var proofPath = Path.Combine(args[1], $"reflection-{(compressed ? "compressed" : "full")}-{scenario}-details-{details}.pdf");
                await File.WriteAllBytesAsync(proofPath, proof.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = proofPath, bytes = proof.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-behaviour-sample")
        {
            foreach (var inline in new[] { false, true })
            {
                var commentaryProof = StudentPlanPdfCompiler.RenderComposedBuilder(sample with { IncludeSignatures = signerCount > 0 },
                    compressed, StudentPlanBehaviourPlanPrintSamples.Commentary(inline));
                var commentaryPath = Path.Combine(args[1], $"commentary-{(compressed ? "compressed" : "full")}-inline-{inline}.pdf");
                await File.WriteAllBytesAsync(commentaryPath, commentaryProof.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = commentaryPath, bytes = commentaryProof.Content.Length }));
            }
            foreach (var variant in new[] { "sample", "stress", "no-items", "empty" })
            foreach (var details in new[] { false, true })
            {
                var behaviour = StudentPlanBehaviourPlanPrintSamples.Create(variant == "stress");
                if (variant == "no-items") behaviour = behaviour with { BehaviourPlans = [behaviour.BehaviourPlans[0] with { CrisisManagementPlans = [] }] };
                if (variant == "empty") behaviour = behaviour with { BehaviourPlans = [] };
                StudentPlanBodyPrintBlock[] blocks = [
                    new("Synthetic preceding module", false, (section, _) => section.AddParagraph("PRECEDING MODULE END")),
                    new(StudentPlanBehaviourPlanPrintBlock.ModuleName, false,
                        (section, layout) => StudentPlanBehaviourPlanPrintBlock.Append(section, behaviour, layout, details, "A shared plan for consistent support and agreed responses."))
                ];
                var proof = StudentPlanPdfCompiler.RenderBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, blocks);
                var proofPath = Path.Combine(args[1], $"behaviour-{(compressed ? "compressed" : "full")}-{variant}-details-{details}.pdf");
                await File.WriteAllBytesAsync(proofPath, proof.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = proofPath, bytes = proof.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-date-filter-sample")
        {
            foreach (var (name, from, through) in new[] { ("full-year", 0, 9), ("fall", 1, 2), ("winter", 3, 4), ("february", 5, 5), ("may", 8, 8) })
            foreach (var relocated in new[] { false, true })
            {
                var filtered = await StudentPlanDateFilterSamples.Create(new(from, through), relocated);
                var proof = StudentPlanPdfCompiler.RenderComposedBuilder(sample with {
                    ReportingPeriod = filtered.Label,
                    PrintedModuleNames = ["Student Details", "Signatures", "Screener Results", "Oral Reading Fluency (ORF)", "Word Study", "Writing Snapshot", "Strengths", StudentPlanCommentsPrintBlock.ModuleName]
                }, compressed, filtered.Groups);
                var proofPath = Path.Combine(args[1], $"dates-{(compressed ? "compressed" : "full")}-{name}-relocated-{relocated}.pdf");
                await File.WriteAllBytesAsync(proofPath, proof.Content);
                await File.WriteAllTextAsync(Path.ChangeExtension(proofPath, ".json"), JsonSerializer.Serialize(new {
                    filtered.Label, filtered.AllMarkers, filtered.ExpectedMarkers, filtered.AllScores, filtered.ExpectedScores, filtered.FileReads
                }));
                Console.WriteLine(JsonSerializer.Serialize(new { path = proofPath, bytes = proof.Content.Length, filtered.FileReads }));
            }
            continue;
        }
        if (args[0] == "--pdf-contents-sample")
        {
            foreach (var variant in new[] { "normal", "stress", "signatures", "attachments", "opening-only" })
            {
                IReadOnlyList<StudentPlanPrintGroup> groups = variant == "stress" ? StudentPlanContentsSamples.Stress()
                    : variant == "opening-only" ? [] : StudentPlanGroupedPrintSamples.Create(inline: variant == "attachments");
                if (variant == "attachments")
                {
                    var writing = await StudentPlanWritingSnapshotMedia.PrepareAsync(StudentPlanWritingSnapshotSamples.Create().Snapshots,
                        true, StudentPlanWritingSnapshotSamples.Load, CancellationToken.None);
                    groups = StudentPlanWritingSnapshotPrintBlock.WithAttachments(groups, writing);
                }
                var contentsOpening = variant == "signatures" ? StudentPlanOpeningPageSamples.Create(20) : sample;
                var printedNames = new[] { "Student Details" }.Concat(contentsOpening.IncludeSignatures ? ["Signatures"] : [])
                    .Concat(groups.SelectMany(group => group.Blocks).Select(block => block.Name).Where(name => name != "Attachments"))
                    .Concat(variant == "attachments" ? ["Writing Snapshot", StudentPlanCommentsPrintBlock.ModuleName] : []).ToArray();
                var proof = StudentPlanPdfCompiler.RenderComposedBuilder(contentsOpening with { PrintedModuleNames = printedNames }, compressed, groups);
                var proofPath = Path.Combine(args[1], $"contents-{(compressed ? "compressed" : "full")}-{variant}.pdf");
                await File.WriteAllBytesAsync(proofPath, proof.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = proofPath, bytes = proof.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-grouping-sample")
        {
            var samples = await StudentPlanWritingSnapshotMedia.PrepareAsync(StudentPlanWritingSnapshotSamples.Create().Snapshots,
                false, StudentPlanWritingSnapshotSamples.Load, CancellationToken.None);
            StudentPlanPrintGroup[] writingGroups = [
                new("Overview", [new("Screener Results", false, (section, _) => section.AddParagraph("SYNTHETIC OVERVIEW EVIDENCE"), "Student Overview")]),
                new("Writing", [new("Writing Snapshot", false, (section, layout) => StudentPlanWritingSnapshotPrintBlock.Append(section,
                    [samples[0]], layout, StudentPlanWritingSnapshotSamples.Description), "Literacy")])
            ];
            var writingProof = StudentPlanPdfCompiler.RenderComposedBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, writingGroups);
            var writingPath = Path.Combine(args[1], $"grouping-{(compressed ? "compressed" : "full")}-writing-first.pdf");
            await File.WriteAllBytesAsync(writingPath, writingProof.Content);
            Console.WriteLine(JsonSerializer.Serialize(new { path = writingPath, bytes = writingProof.Content.Length }));
            foreach (var landscapeFirst in new[] { false, true })
            foreach (var inline in new[] { false, true })
            {
                var groups = StudentPlanGroupedPrintSamples.Create(landscapeFirst, inline);
                var proof = StudentPlanPdfCompiler.RenderComposedBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, groups);
                var proofPath = Path.Combine(args[1], $"grouping-{(compressed ? "compressed" : "full")}-landscape-first-{landscapeFirst}-inline-{inline}.pdf");
                await File.WriteAllBytesAsync(proofPath, proof.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = proofPath, bytes = proof.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-comments-sample")
        {
            foreach (var variant in new[] { "normal", "empty", "all-inline", "general", "long", "real-empower", "attachments" })
            foreach (var inline in new[] { false, true })
            foreach (var details in new[] { false, true })
            {
                var modules = StudentPlanCommentsPrintSamples.Modules;
                var commentModule = modules.Single(module => module.Id == StudentPlanCommentsPrintSamples.CommentsId);
                var comments = StudentPlanCommentsPrintBlock.Prepare(StudentPlanCommentsPrintSamples.Create(variant), modules);
                var parents = StudentPlanCommentsPrintSamples.Parents(variant == "real-empower");
                var built = StudentPlanCommentsPrintBlock.Place(parents, commentModule, comments, inline, details, requestedBreak: true);
                var commentGroups = StudentPlanPrintComposition.Compose(StudentPlanDocumentSections.Compose(modules), built);
                if (variant == "attachments")
                {
                    var writing = await StudentPlanWritingSnapshotMedia.PrepareAsync(StudentPlanWritingSnapshotSamples.Create().Snapshots,
                        true, StudentPlanWritingSnapshotSamples.Load, CancellationToken.None);
                    commentGroups = StudentPlanWritingSnapshotPrintBlock.WithAttachments(commentGroups, writing);
                }
                var commentProof = StudentPlanPdfCompiler.RenderComposedBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, commentGroups);
                var commentPath = Path.Combine(args[1], $"comments-{(compressed ? "compressed" : "full")}-{variant}-inline-{inline}-details-{details}.pdf");
                await File.WriteAllBytesAsync(commentPath, commentProof.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = commentPath, bytes = commentProof.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-strengths-sample")
        {
            foreach (var variant in new[] { "normal", "empty", "excluded", "blank", "areas-only", "long", "short-lines", "landscape", "attachments" })
            foreach (var details in new[] { false, true })
            {
                var strengths = StudentPlanStrengthsPrintSamples.Create(variant);
                var strengthBlocks = new List<StudentPlanBodyPrintBlock> {
                    new(variant == "landscape" ? "Mathematics" : "Synthetic preceding module", false,
                        (section, _) => section.AddParagraph("SYNTHETIC PRECEDING MODULE - flow proof only.")),
                    new(StudentPlanStrengthsPrintBlock.ModuleName, variant == "normal",
                        (section, layout) => StudentPlanStrengthsPrintBlock.Append(section, strengths, layout, details, StudentPlanStrengthsPrintSamples.Description))
                };
                var strengthGroups = strengthBlocks.Select(block => new StudentPlanPrintGroup(block.Name, [block])).ToArray();
                if (variant == "attachments")
                {
                    var writing = await StudentPlanWritingSnapshotMedia.PrepareAsync(StudentPlanWritingSnapshotSamples.Create().Snapshots,
                        true, StudentPlanWritingSnapshotSamples.Load, CancellationToken.None);
                    strengthGroups = StudentPlanWritingSnapshotPrintBlock.WithAttachments(strengthGroups, writing).ToArray();
                }
                var strengthProof = StudentPlanPdfCompiler.RenderComposedBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, strengthGroups);
                var strengthPath = Path.Combine(args[1], $"strengths-{(compressed ? "compressed" : "full")}-{variant}-details-{details}.pdf");
                await File.WriteAllBytesAsync(strengthPath, strengthProof.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = strengthPath, bytes = strengthProof.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-goals-sample")
        {
            var variants = Enumerable.Range(0, 8).Select(bits => (Name: $"details-{bits}", Bits: bits)).Concat([
                ("stress", 7), ("empty", 0), ("blank", 7), ("landscape", 7), ("stages", 0), ("reference", 7), ("titles", 7)
            ]);
            foreach (var (name, bits) in variants)
            {
                var goals = StudentPlanGoalsPrintSamples.Create(name == "stress");
                if (name == "reference") goals = StudentPlanGoalsPrintSamples.Reference();
                if (name == "titles") goals = goals with { Goals = goals.Goals.Select((goal, index) => goal with {
                    Title = index == 0 ? "Develop mathematical thinking through familiar representations and practical activities" : "Develop literacy through reading, writing and oral communication",
                    Objectives = goal.Objectives.Select(objective => objective with { Title = $"Apply learning strategy {objective.AddedOrder} in familiar activities" }).ToArray()
                }).ToArray() };
                if (name == "empty") goals = goals with { Goals = [] };
                if (name == "stages") goals = goals with { Goals = [goals.Goals[1] with {
                    Objectives = new int?[] { 1, 2, 3, 4, 5, null, 99 }.Select((stage, index) => goals.Goals[1].Objectives[0] with {
                        Id = Guid.NewGuid(), AddedOrder = index + 1, SortOrder = index + 1, Progress = stage,
                        Description = $"STAGE {index + 1} EVIDENCE", AssignedKnowledge = []
                    }).ToArray()
                }] };
                if (name == "blank") goals = goals with { Goals = [goals.Goals[0] with {
                    Description = "", Responsibilities = "", SectionName = null,
                    Objectives = goals.Goals[0].Objectives.Select((objective, index) => objective with {
                        Progress = index == 0 ? null : 99, LastAssessmentDate = null,
                        Description = "", LearningStrategies = "", AssessmentProcedures = [99],
                        AssignedKnowledge = [new(Guid.NewGuid(), "Unavailable curriculum item", "", "", 0, Active: false)]
                    }).ToArray(), AssignedLearningOutcomes = [new(Guid.NewGuid(), "Unavailable learning outcome", "", "", 0, Active: false)]
                }] };
                var blocks = new List<StudentPlanBodyPrintBlock>();
                if (name == "landscape") blocks.Add(new("Mathematics", false,
                    (section, _) => section.AddParagraph("SYNTHETIC LANDSCAPE PREDECESSOR")));
                else blocks.Add(new("Synthetic preceding module", false,
                    (section, _) => section.AddParagraph("SYNTHETIC PRECEDING MODULE")));
                blocks.Add(new(StudentPlanGoalsPrintBlock.ModuleName, (bits & 1) != 0,
                    (section, layout) => StudentPlanGoalsPrintBlock.Append(section, goals, layout,
                        (bits & 1) != 0, (bits & 2) != 0, (bits & 4) != 0,
                        "Long-term goals and short-term objectives that guide learning, support and progress.")));
                var proof = StudentPlanPdfCompiler.RenderBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, blocks);
                var goalsProofPath = Path.Combine(args[1], $"goals-{(compressed ? "compressed" : "full")}-{name}.pdf");
                await File.WriteAllBytesAsync(goalsProofPath, proof.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = goalsProofPath, bytes = proof.Content.Length }));
            }
            continue;
        }
        // Development proof input contains reference catalogue text and synthetic
        // ratings only. This command never loads or changes a student record.
        if (args[0] == "--pdf-catalog-sample")
        {
            if (args.Length != 3) throw new ArgumentException("Provide an output folder and synthetic reference-catalogue JSON path.");
            var catalogJson = await File.ReadAllTextAsync(args[2]);
            var catalogOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            var catalog = JsonSerializer.Deserialize<StudentPlanEmpowerResponse>(catalogJson, catalogOptions)
                ?? throw new ArgumentException("Provide a reference-catalogue sample.");
            foreach (var details in new[] { true, false })
            foreach (var key in new[] { true, false })
            {
                StudentPlanBodyPrintBlock block = catalog.SectionName switch {
                    "Empower Reading" or "SHES Foundations" => new(catalog.SectionName, true, (section, layout) => StudentPlanLiteracyPrintBlock.Append(section, catalog, layout, details, key, "")),
                    "RLNS Foundations" => new(catalog.SectionName, true, (section, layout) => StudentPlanRlnsPrintBlock.Append(section, catalog, layout, details, key, "")),
                    "FMCS Foundations" => new(catalog.SectionName, true, (section, layout) => StudentPlanFmcsPrintBlock.Append(section, JsonSerializer.Deserialize<StudentPlanFmcsResponse>(catalogJson, catalogOptions)!, layout, details, key, "")),
                    "Mathematics" => new(catalog.SectionName, true, (section, layout) => StudentPlanMathematicsProgressionPrintBlock.Append(section, JsonSerializer.Deserialize<StudentPlanMathematicsResponse>(catalogJson, catalogOptions)!, layout, details, key, "")),
                    _ => throw new ArgumentException("Select a supported progression module.")
                };
                var catalogResult = StudentPlanPdfCompiler.RenderBuilder(sample, compressed, [block]);
                var catalogPath = Path.Combine(args[1], $"catalog-{(compressed ? "compressed" : "full")}-dual-{details}-key-{key}.pdf");
                await File.WriteAllBytesAsync(catalogPath, catalogResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = catalogPath, bytes = catalogResult.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-orientation-sample")
        {
            foreach (var details in new[] { true, false })
            {
                var orientationBlocks = new List<StudentPlanBodyPrintBlock> {
                    new(StudentPlanCodingPrintBlock.ModuleName, false, (section, layout) => StudentPlanCodingPrintBlock.Append(section, StudentPlanOpeningPageSamples.Coding(), layout, details, ""))
                };
                foreach (var name in new[] { "Empower Reading", "SHES Foundations" })
                {
                    var progression = StudentPlanLiteracySamples.Create(name);
                    orientationBlocks.Add(new(name, false, (section, layout) => StudentPlanLiteracyPrintBlock.Append(section, progression, layout, details, name == "Empower Reading", "")));
                }
                orientationBlocks.Add(new(StudentPlanFmcsPrintBlock.ModuleName, false,
                    (section, layout) => StudentPlanFmcsPrintBlock.Append(section, StudentPlanFmcsSamples.Create(), layout, details, false, "")));
                orientationBlocks.Add(new(StudentPlanRlnsPrintBlock.ModuleName, false,
                    (section, layout) => StudentPlanRlnsPrintBlock.Append(section, StudentPlanRlnsSamples.Create(), layout, details, false, "")));
                orientationBlocks.Add(new(StudentPlanScreenersPrintBlock.ModuleName, false,
                    (section, layout) => StudentPlanScreenersPrintBlock.Append(section, StudentPlanScreenersSamples.Create(), layout, "")));
                var orientationResult = StudentPlanPdfCompiler.RenderBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, orientationBlocks);
                var orientationPath = Path.Combine(args[1], $"mixed-{(compressed ? "compressed" : "full")}-dual-{details}-{signerCount}.pdf");
                await File.WriteAllBytesAsync(orientationPath, orientationResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = orientationPath, bytes = orientationResult.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-mathematics-sample")
        {
            foreach (var details in new[] { true, false })
            foreach (var key in new[] { true, false })
            {
                var response = StudentPlanMathematicsSamples.Create();
                StudentPlanBodyPrintBlock block = new("Mathematics", false,
                    (section, layout) => StudentPlanMathematicsProgressionPrintBlock.Append(section, response, layout, details, key, ""));
                var mathematicsResult = StudentPlanPdfCompiler.RenderComposedBuilder(sample, compressed, [StudentPlanMathematicsPrintBlock.Compose([block])]);
                var mathematicsPath = Path.Combine(args[1], $"mathematics-{(compressed ? "compressed" : "full")}-dual-{details}-key-{key}.pdf");
                await File.WriteAllBytesAsync(mathematicsPath, mathematicsResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = mathematicsPath, bytes = mathematicsResult.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-curriculum-sample")
        {
            var curriculumResult = StudentPlanPdfCompiler.RenderComposedBuilder(sample, compressed, StudentPlanCurriculumSamples.Create());
            var curriculumPath = Path.Combine(args[1], $"curriculum-{(compressed ? "compressed" : "full")}.pdf");
            await File.WriteAllBytesAsync(curriculumPath, curriculumResult.Content);
            Console.WriteLine(JsonSerializer.Serialize(new { path = curriculumPath, bytes = curriculumResult.Content.Length }));
            continue;
        }
        if (args[0] == "--pdf-rlns-sample")
        {
            foreach (var details in new[] { true, false })
            foreach (var key in new[] { true, false })
            {
                var response = StudentPlanRlnsSamples.Create();
                StudentPlanBodyPrintBlock[] blocks = [new(StudentPlanRlnsPrintBlock.ModuleName, true,
                    (section, layout) => StudentPlanRlnsPrintBlock.Append(section, response, layout, details, key, ""))];
                var rlnsResult = StudentPlanPdfCompiler.RenderBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, blocks);
                var rlnsPath = Path.Combine(args[1], $"rlns-{(compressed ? "compressed" : "full")}-dual-{details}-key-{key}-{signerCount}.pdf");
                await File.WriteAllBytesAsync(rlnsPath, rlnsResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = rlnsPath, bytes = rlnsResult.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-fmcs-sample")
        {
            foreach (var details in new[] { true, false })
            foreach (var key in new[] { true, false })
            {
                var response = StudentPlanFmcsSamples.Create();
                StudentPlanBodyPrintBlock[] blocks = [new(StudentPlanFmcsPrintBlock.ModuleName, true,
                    (section, layout) => StudentPlanFmcsPrintBlock.Append(section, response, layout, details, key, ""))];
                var fmcsResult = StudentPlanPdfCompiler.RenderBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, blocks);
                var fmcsPath = Path.Combine(args[1], $"fmcs-{(compressed ? "compressed" : "full")}-dual-{details}-key-{key}-{signerCount}.pdf");
                await File.WriteAllBytesAsync(fmcsPath, fmcsResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = fmcsPath, bytes = fmcsResult.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-literacy-sample")
        {
            foreach (var name in new[] { "Empower Reading", "SHES Foundations" })
            foreach (var details in new[] { true, false })
            foreach (var key in new[] { true, false })
            {
                var response = StudentPlanLiteracySamples.Create(name);
                StudentPlanBodyPrintBlock[] blocks = [new(name, true,
                    (section, layout) => StudentPlanLiteracyPrintBlock.Append(section, response, layout, details, key, ""))];
                var literacyResult = StudentPlanPdfCompiler.RenderBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, blocks);
                var literacyPath = Path.Combine(args[1], $"literacy-{(name == "Empower Reading" ? "empower" : "shes")}-{(compressed ? "compressed" : "full")}-dual-{details}-key-{key}-{signerCount}.pdf");
                await File.WriteAllBytesAsync(literacyPath, literacyResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = literacyPath, bytes = literacyResult.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-writing-snapshot-sample")
        {
            foreach (var variant in new[] { "auto", "end", "word-only", "word-only-flow", "word-only-break", "export-filter", "export-none", "long", "empty", "image", "pdf", "missing", "unsupported", "jpeg", "file-image", "corrupt-image", "annotated", "protected", "rotated", "rotated180", "rotated270" })
            {
                var response = StudentPlanWritingSnapshotSamples.Create(variant == "long");
                if (variant == "empty") response = response with { Snapshots = [] };
                if (variant is "export-filter" or "export-none") response = response with {
                    Snapshots = response.Snapshots.Select(snapshot => snapshot with {
                        IncludeInExport = variant == "export-filter" && snapshot.CommentDate!.Value.Day is 2 or 4 or 6
                    }).ToArray()
                };
                StudentPlanWritingSnapshotContent? special = variant switch {
                    "jpeg" => new(StudentPlanWritingSnapshotSamples.Jpeg, "image/jpeg", "synthetic-image.jpg"),
                    "file-image" => new(StudentPlanWritingSnapshotSamples.Png, "application/octet-stream", "file-column-image.png"),
                    "corrupt-image" => new([137, 80, 78, 71, 13, 10, 26, 10], "image/png", "unreadable-image.png"),
                    "annotated" => new(StudentPlanWritingSnapshotSamples.AnnotatedPdf, "application/pdf", "annotated.pdf"),
                    "protected" => new(StudentPlanWritingSnapshotSamples.ProtectedPdf, "application/pdf", "protected.pdf"),
                    "rotated" => new(StudentPlanWritingSnapshotSamples.RotatedPdf, "application/pdf", "rotated.pdf"),
                    "rotated180" => new(StudentPlanWritingSnapshotSamples.Rotated180Pdf, "application/pdf", "rotated180.pdf"),
                    "rotated270" => new(StudentPlanWritingSnapshotSamples.Rotated270Pdf, "application/pdf", "rotated270.pdf"),
                    _ => null
                };
                if (special is not null) response = response with { Snapshots = [response.Snapshots.First() with {
                    HasWritingSampleImage = variant is "jpeg" or "corrupt-image", HasWritingSampleFile = variant is not ("jpeg" or "corrupt-image"),
                    WritingSampleFileName = special.FileName, Description = "<p>SYNTHETIC SPECIAL SAMPLE COMMENT</p>"
                }] };
                var day = variant switch { "image" => 1, "pdf" => 2, "missing" => 3, "unsupported" => 4, _ => 0 };
                if (day > 0) response = response with { Snapshots = response.Snapshots.Where(snapshot => snapshot.CommentDate!.Value.Day == day).ToArray() };
                var prepared = await StudentPlanWritingSnapshotMedia.PrepareAsync(response.Snapshots, variant == "end",
                    special is null ? StudentPlanWritingSnapshotSamples.Load : (_, _, _) => Task.FromResult(special), CancellationToken.None,
                    wordOnlyAtEnd: variant.StartsWith("word-only", StringComparison.Ordinal) || variant == "export-filter");
                if (variant is "pdf" or "rotated" or "rotated180" or "rotated270" && prepared.Sum(entry => entry.Pages.Count) != 2)
                    throw new InvalidOperationException("The synthetic PDF proof must retain both source pages.");
                if (variant is "image" or "jpeg" or "file-image" && prepared.Sum(entry => entry.Pages.Count) != 1)
                    throw new InvalidOperationException("The synthetic image proof must retain its inline sample.");
                if (variant is "missing" or "unsupported" or "corrupt-image" or "annotated" or "protected"
                    && prepared.Any(entry => !entry.AtEnd || entry.Pages.Count > 0))
                    throw new InvalidOperationException("The synthetic unavailable sample must have a final Attachments entry.");
                var children = new List<StudentPlanBodyPrintBlock>();
                if (variant is "word-only-flow" or "word-only-break")
                    children.Add(new("Synthetic preceding module", false,
                        (section, _) => section.AddParagraph("SYNTHETIC PRECEDING MODULE - page boundary proof only.")));
                var inline = prepared.Where(snapshot => !snapshot.AtEnd).ToArray();
                if (inline.Length > 0 || prepared.Count == 0) children.Add(new(StudentPlanWritingSnapshotPrintBlock.ModuleName, variant == "word-only-break",
                    (section, layout) => StudentPlanWritingSnapshotPrintBlock.Append(section, inline, layout, StudentPlanWritingSnapshotSamples.Description)));
                var groups = new List<StudentPlanPrintGroup>();
                if (children.Count > 0) groups.Add(StudentPlanElaPrintBlock.Compose(children));
                // Explicitly synthetic placement marker: the production Teacher
                // Comments builder is still pending and is not replaced by this.
                groups.Add(new("Synthetic comments placement proof", [new("Synthetic comments placement proof", false,
                    (section, _) => section.AddParagraph("SYNTHETIC END OF TEACHER COMMENTS AND NOTES - placement proof only."))]));
                var writingResult = StudentPlanPdfCompiler.RenderComposedBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed,
                    StudentPlanWritingSnapshotPrintBlock.WithAttachments(groups, prepared.Where(snapshot => snapshot.AtEnd).ToArray(), breakBefore: variant != "word-only-flow"));
                var writingPath = Path.Combine(args[1], $"writing-snapshot-{(compressed ? "compressed" : "full")}-{variant}.pdf");
                await File.WriteAllBytesAsync(writingPath, writingResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = writingPath, bytes = writingResult.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-word-study-sample")
        {
            foreach (var variant in new[] { "reference", "ongoing", "empty", "stress", "mixed", "flow", "break" })
            {
                var response = StudentPlanWordStudySamples.Create(variant == "stress");
                if (variant == "empty") response = response with { Records = [] };
                if (variant == "ongoing") response = response with { Records = [response.Records[0] with {
                    TermEndDate = null, FinishingLevelId = null, FinishingLevelName = null,
                    FinishingStageReference = null, FinishingExpectedGrade = null
                }] };
                StudentPlanBodyPrintBlock wordStudy = new(StudentPlanWordStudyPrintBlock.ModuleName, variant == "break",
                    (section, layout) => StudentPlanWordStudyPrintBlock.Append(section, response, layout, StudentPlanWordStudySamples.Description));
                var groups = new List<StudentPlanPrintGroup>();
                if (variant == "mixed") groups.Add(new(StudentPlanFmcsPrintBlock.ModuleName, [new(StudentPlanFmcsPrintBlock.ModuleName, true,
                    (section, layout) => StudentPlanFmcsPrintBlock.Append(section, StudentPlanFmcsSamples.Create(), layout, false, false, ""))]));
                var children = new List<StudentPlanBodyPrintBlock>();
                if (variant is "flow" or "break") children.Add(new(StudentPlanOralReadingFluencyPrintBlock.ModuleName, false,
                    (section, layout) => StudentPlanOralReadingFluencyPrintBlock.Append(section, StudentPlanOralReadingFluencySamples.Reference(), layout, StudentPlanOralReadingFluencySamples.Description)));
                children.Add(wordStudy);
                groups.Add(StudentPlanElaPrintBlock.Compose(children));
                var wordStudyResult = StudentPlanPdfCompiler.RenderComposedBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, groups);
                var wordStudyPath = Path.Combine(args[1], $"word-study-{(compressed ? "compressed" : "full")}-{variant}.pdf");
                await File.WriteAllBytesAsync(wordStudyPath, wordStudyResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = wordStudyPath, bytes = wordStudyResult.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-orf-sample")
        {
            foreach (var variant in new[] { "reference", "results", "empty", "stress", "mixed", "flow", "break" })
            {
                var response = StudentPlanOralReadingFluencySamples.Create(variant == "stress");
                if (variant == "reference") response = StudentPlanOralReadingFluencySamples.Reference();
                if (variant == "empty") response = response with { Results = [] };
                StudentPlanBodyPrintBlock orf = new(StudentPlanOralReadingFluencyPrintBlock.ModuleName, variant == "break",
                    (section, layout) => StudentPlanOralReadingFluencyPrintBlock.Append(section, response, layout, StudentPlanOralReadingFluencySamples.Description));
                var groups = new List<StudentPlanPrintGroup>();
                if (variant == "mixed") groups.Add(new(StudentPlanFmcsPrintBlock.ModuleName, [new(StudentPlanFmcsPrintBlock.ModuleName, true,
                    (section, layout) => StudentPlanFmcsPrintBlock.Append(section, StudentPlanFmcsSamples.Create(), layout, false, false, ""))]));
                var children = new List<StudentPlanBodyPrintBlock>();
                if (variant is "flow" or "break") children.Add(new("Synthetic preceding section", false,
                    (section, _) => section.AddParagraph("Synthetic preceding content for ORF page-break proof.")));
                children.Add(orf);
                groups.Add(StudentPlanElaPrintBlock.Compose(children));
                var orfResult = StudentPlanPdfCompiler.RenderComposedBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, groups);
                var orfPath = Path.Combine(args[1], $"orf-{(compressed ? "compressed" : "full")}-{variant}.pdf");
                await File.WriteAllBytesAsync(orfPath, orfResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = orfPath, bytes = orfResult.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-interventions-sample")
        {
            foreach (var details in new[] { true, false })
            foreach (var includeScreeners in new[] { true, false })
            foreach (var pageBreak in new[] { true, false })
            {
                var blocks = new List<StudentPlanBodyPrintBlock>();
                if (includeScreeners) blocks.Add(new(StudentPlanScreenersPrintBlock.ModuleName, true,
                    (section, layout) => StudentPlanScreenersPrintBlock.Append(section, StudentPlanScreenersSamples.Create(), layout, "")));
                blocks.Add(new(StudentPlanInterventionsPrintBlock.ModuleName, pageBreak,
                    (section, layout) => StudentPlanInterventionsPrintBlock.Append(section, StudentPlanInterventionsSamples.Create(), layout, details,
                        "Intervention priorities are informed by assessment results, classroom evidence and teacher observations.")));
                var interventionResult = StudentPlanPdfCompiler.RenderBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, blocks);
                var interventionPath = Path.Combine(args[1], $"interventions-{(compressed ? "compressed" : "full")}-details-{details}-screeners-{includeScreeners}-break-{pageBreak}-{signerCount}.pdf");
                await File.WriteAllBytesAsync(interventionPath, interventionResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = interventionPath, bytes = interventionResult.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-screeners-sample")
        {
            foreach (var includeCoding in new[] { true, false })
            foreach (var pageBreak in new[] { true, false })
            {
                var blocks = new List<StudentPlanBodyPrintBlock>();
                if (includeCoding) blocks.Add(new(StudentPlanCodingPrintBlock.ModuleName, true,
                    (section, layout) => StudentPlanCodingPrintBlock.Append(section, StudentPlanOpeningPageSamples.Coding(), layout, false, "")));
                blocks.Add(new(StudentPlanScreenersPrintBlock.ModuleName, pageBreak,
                    (section, layout) => StudentPlanScreenersPrintBlock.Append(section, StudentPlanScreenersSamples.Create(), layout,
                        "Standardized assessment results support planning alongside classroom observations and other evidence.")));
                var screenersResult = StudentPlanPdfCompiler.RenderBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed, blocks);
                var screenersPath = Path.Combine(args[1], $"screeners-{(compressed ? "compressed" : "full")}-coding-{includeCoding}-break-{pageBreak}-{signerCount}.pdf");
                await File.WriteAllBytesAsync(screenersPath, screenersResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = screenersPath, bytes = screenersResult.Content.Length }));
            }
            continue;
        }
        if (args[0] == "--pdf-coding-sample")
        {
            foreach (var details in new[] { true, false })
            foreach (var pageBreak in new[] { true, false })
            {
                var codingResult = StudentPlanPdfCompiler.RenderBuilder(sample with { IncludeSignatures = signerCount > 0 }, compressed,
                    StudentPlanOpeningPageSamples.Coding(), details, pageBreak, "Conditions, coding, goals and accommodations that guide the student's learning supports.");
                var codingPath = Path.Combine(args[1], $"coding-{(compressed ? "compressed" : "full")}-details-{details}-break-{pageBreak}-{signerCount}.pdf");
                await File.WriteAllBytesAsync(codingPath, codingResult.Content);
                Console.WriteLine(JsonSerializer.Serialize(new { path = codingPath, bytes = codingResult.Content.Length }));
            }
            continue;
        }
        var result = StudentPlanOpeningPage.Render(sample, compressed);
        var path = Path.Combine(args[1], $"opening-{(compressed ? "compressed" : "full")}-{signerCount}.pdf");
        await File.WriteAllBytesAsync(path, result.Content);
        Console.WriteLine(JsonSerializer.Serialize(new { path, bytes = result.Content.Length, signatories = signerCount, anchors = result.SignatureAnchors?.Count }));
    }
    return;
}
if (args.Length == 2 && args[0] == "--preview-completions-report")
{
    if (!app.Environment.IsDevelopment() || !pdfRuntime.Licensed) throw new InvalidOperationException("A licensed local development runtime is required for report layout proofs.");
    Directory.CreateDirectory(args[1]);
    var sample = CompletionsReportSamples.Create();
    await File.WriteAllBytesAsync(Path.Combine(args[1], "completions-capacity.pdf"), CompletionsReportPdf.Render(sample, TimeProvider.System.GetUtcNow()));
    await File.WriteAllBytesAsync(Path.Combine(args[1], "completions-single-period.pdf"), CompletionsReportPdf.Render(sample with { Periods = sample.Periods.Take(1).ToArray() }, TimeProvider.System.GetUtcNow()));
    await File.WriteAllBytesAsync(Path.Combine(args[1], "completions-masked.pdf"), CompletionsReportPdf.Render(sample with { ObfuscateStudents = true, Periods = sample.Periods.Take(1).ToArray() }, TimeProvider.System.GetUtcNow()));
    Console.WriteLine("Synthetic landscape completions proofs written.");
    return;
}
if (args.Length == 2 && args[0] == "--preview-screener-report")
{
    if (!app.Environment.IsDevelopment() || !pdfRuntime.Licensed) throw new InvalidOperationException("A licensed local development runtime is required for report layout proofs.");
    Directory.CreateDirectory(args[1]);
    var sample = ScreenerReportSamples.Create();
    foreach (var item in sample.Students.Select((student, index) => new { student, index }))
    foreach (var size in new[] { 9d, 7.5 })
    {
        var proofRenderer = new MigraDoc.Rendering.PdfDocumentRenderer { Document = ScreenerReportPdf.BuildStudent(sample, item.student, TimeProvider.System.GetUtcNow(), item.index + 1, size) };
        proofRenderer.RenderDocument();
        using var proof = proofRenderer.PdfDocument;
        NexusPrintChrome.DrawMasthead(proof, 0);
        var proofPath = Path.Combine(args[1], $"student-{item.index + 1}-{size.ToString(System.Globalization.CultureInfo.InvariantCulture)}.pdf");
        var proofPages = proof.PageCount;
        proof.Save(proofPath);
        Console.WriteLine(JsonSerializer.Serialize(new { sample = item.index + 1, size, pages = proofPages }));
    }
    var report = ScreenerReportPdf.Render(sample, sample.Students.Select(student => student.Id).ToArray(), TimeProvider.System.GetUtcNow());
    var reportPath = Path.Combine(args[1], "report-card-capacity.pdf");
    await File.WriteAllBytesAsync(reportPath, report);
    var fallOnlyReport = sample with { Entries = sample.Entries.Where(entry => entry.Period == 1).ToArray() };
    var fallOnlyIds = fallOnlyReport.Students.Where(student => fallOnlyReport.Entries.Any(entry => entry.StudentId == student.Id)).Select(student => student.Id).ToArray();
    await File.WriteAllBytesAsync(Path.Combine(args[1], "report-card-fall-only.pdf"), ScreenerReportPdf.Render(fallOnlyReport, fallOnlyIds, TimeProvider.System.GetUtcNow()));
    var longTeacherReport = sample with { Students = sample.Students.Take(2).ToArray(),
        Entries = sample.Entries.Where(entry => sample.Students.Take(2).Any(student => student.Id == entry.StudentId))
            .Select(entry => entry with { Teacher = ScreenerReportSamples.LongTeacherNames[entry.Period - 1] }).ToArray() };
    await File.WriteAllBytesAsync(Path.Combine(args[1], "report-card-long-teachers.pdf"), ScreenerReportPdf.Render(longTeacherReport,
        longTeacherReport.Students.Select(student => student.Id).ToArray(), TimeProvider.System.GetUtcNow()));
    Console.WriteLine(JsonSerializer.Serialize(new { path = reportPath, students = sample.Students.Count, results = sample.Entries.Count, bytes = report.Length }));
    return;
}
if (args.Length == 1 && args[0] == "--check-pdf-license")
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("PDF licence diagnostics are available only in local development.");
    if (!pdfRuntime.Licensed) throw new InvalidOperationException("Configure PdfRendering:LicenseKey in local server secrets before checking the PDF licence.");
    using var document = new PdfSharp.Pdf.PdfDocument();
    document.AddPage();
    var pageCount = document.PageCount;
    using var output = new MemoryStream();
    document.Save(output, closeStream: false);
    Console.WriteLine(JsonSerializer.Serialize(new { licensed = true, pdfSharpVersion = typeof(PdfSharp.Pdf.PdfDocument).Assembly.GetName().Version?.ToString(), migraDocVersion = typeof(MigraDoc.DocumentObjectModel.Document).Assembly.GetName().Version?.ToString(), pdfSharpPages = pageCount, pdfBytes = output.Length }));
    return;
}
// Local operator diagnostics: discovery and envelope reads with the shared client
// and configuration as the API. Never expose an arbitrary tool-call endpoint.
if ((args.Length == 1 && args[0] == "--docusign-mcp-tools")
    || (args.Length == 2 && args[0] is "--docusign-envelope-status" or "--docusign-envelope-api-status"))
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("Docusign CLI diagnostics are available only in local development.");
    try
    {
        var client = app.Services.GetRequiredService<IDocusignMcpClient>();
        if (args[0] is "--docusign-envelope-status" or "--docusign-envelope-api-status")
        {
            if (!Guid.TryParse(args[1], out var envelopeId)) throw new ArgumentException("Enter a valid envelope ID.");
            var status = args[0] == "--docusign-envelope-status"
                ? await client.GetEnvelopeStatusAsync(envelopeId, CancellationToken.None)
                : await client.GetEnvelopeStatusViaApiAsync(envelopeId, CancellationToken.None);
            Console.WriteLine(JsonSerializer.Serialize(new { transport = args[0] == "--docusign-envelope-status" ? "MCP" : "eSignature API", envelope = status }));
        }
        else
        {
            var tools = await client.ListToolsAsync(CancellationToken.None);
            Console.WriteLine(JsonSerializer.Serialize(new { connected = true, toolCount = tools.Count,
                envelopeStatusTool = tools.FirstOrDefault(tool => tool.Name == "getEnvelope") }));
        }
    }
    catch (DocusignConnectionException exception)
    {
        Console.WriteLine(JsonSerializer.Serialize(new { connected = false, error = exception.Message }));
        Environment.ExitCode = 1;
    }
    finally { await app.DisposeAsync(); }
    return;
}
app.MapDocusign();
var postAuthenticationRedirect = builder.Configuration["Frontend:BaseUrl"] ?? "/";

if (app.Environment.IsDevelopment())
{
    var frontendDistPath = Path.GetFullPath(Path.Combine(
        app.Environment.ContentRootPath,
        "..",
        "FVSDNexus.Web",
        "dist"));

    if (Directory.Exists(frontendDistPath))
    {
        app.Environment.WebRootFileProvider = new PhysicalFileProvider(frontendDistPath);
    }
}

app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (MicrosoftIdentityWebChallengeUserException exception)
        when (context.Request.Path.StartsWithSegments("/api"))
    {
        app.Logger.LogInformation(
            "A fresh delegated sign-in is required for {Path}. Error code: {ErrorCode}",
            context.Request.Path,
            exception.MsalUiRequiredException?.ErrorCode);
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new
        {
            type = "https://tools.ietf.org/html/rfc9110#section-15.5.2",
            title = "Your delegated Microsoft session needs to be reconnected.",
            status = StatusCodes.Status401Unauthorized,
            reauthorizeUrl = "/api/auth/signin"
        });
    }
});
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    context.Response.Headers.ContentSecurityPolicy =
        "default-src 'self'; frame-src 'self' blob:; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self';";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.Append("Referrer-Policy", "no-referrer");
    context.Response.Headers.Append("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
    if (context.Request.Path == "/help/index.html" && (app.Environment.IsDevelopment() || context.Request.IsHttps)
        && (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)))
    {
        try
        {
            var guide = await context.RequestServices.GetRequiredService<UserGuideAssets>().ReadHtmlAsync(context.RequestAborted);
            // Permit only the bundled guide's exact inline script and same-origin
            // embedding. The application's stricter policy remains unchanged.
            context.Response.Headers.ContentSecurityPolicy = UserGuideAssets.ContentSecurityPolicy(guide);
            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.Headers.CacheControl = "no-cache";
            if (!HttpMethods.IsHead(context.Request.Method)) await context.Response.WriteAsync(guide, context.RequestAborted);
        }
        catch (UserGuideUnavailableException)
        {
            context.Response.StatusCode = 503;
            await context.Response.WriteAsync("The User Guide is not available yet.", context.RequestAborted);
        }
        return;
    }
    await next();
});
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/health", [AllowAnonymous] () => Results.Ok(new
{
    status = "healthy",
    service = "FVSD Nexus"
}));

app.MapGet("/api/help/user-guide.pdf", async (HttpContext context, IUserGuideDocuments guides, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    try
    {
        var guide = await guides.GetPdfAsync(cancellationToken);
        return Results.File(guide.Content, "application/pdf", guide.FileName);
    }
    catch (UserGuideUnavailableException exception) { return Results.Problem(title: exception.Message, statusCode: 503); }
});

app.MapGet("/api/auth/signin", (HttpRequest request) =>
{
    var requestedRedirect = request.Query["returnUrl"].FirstOrDefault();
    var redirectUri = AuthenticationRedirects.Resolve(
        postAuthenticationRedirect,
        requestedRedirect);

    return Results.Challenge(
        new Microsoft.AspNetCore.Authentication.AuthenticationProperties
        {
            RedirectUri = redirectUri
        },
        [OpenIdConnectDefaults.AuthenticationScheme]);
})
    .AllowAnonymous();

app.MapGet("/api/auth/signout", (HttpRequest request) => Results.SignOut(
    new Microsoft.AspNetCore.Authentication.AuthenticationProperties
    {
        RedirectUri = AuthenticationRedirects.Resolve(
            postAuthenticationRedirect,
            request.Query["returnUrl"].FirstOrDefault())
    },
    [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]))
    .AllowAnonymous();

// Tenant-wide admin consent for the delegated scopes Nexus acquires silently after
// sign-in. target=copilot grants Microsoft Graph User.Read (licence check);
// target=workiq grants the Foundry delegated scope used by confirmed Work IQ actions.
// Non-administrators are stopped by Entra itself.
app.MapGet("/api/auth/admin-consent", (
    HttpContext context,
    string? target,
    IOptions<CopilotAccessOptions> copilotOptions,
    IOptions<FoundryCopilotOptions> foundryOptions) =>
{
    var scope = (target ?? "copilot").ToLowerInvariant() switch
    {
        "copilot" => copilotOptions.Value.GraphScope,
        "workiq" => foundryOptions.Value.DelegatedConsentScope,
        _ => null
    };
    if (scope is null)
    {
        return Results.BadRequest(new { error = "Unsupported admin-consent target. Use 'copilot' or 'workiq'." });
    }

    var azureAd = builder.Configuration.GetSection("AzureAd");
    var clientId = azureAd["ClientId"];
    var tenantId = azureAd["TenantId"];
    if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(tenantId))
    {
        return Results.Problem(
            title: "The Entra app registration is not configured.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    var state = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));
    context.Response.Cookies.Append(AdminConsent.StateCookieName, state, new CookieOptions
    {
        HttpOnly = true,
        Secure = context.Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = AdminConsent.CallbackPath,
        MaxAge = TimeSpan.FromMinutes(10)
    });

    var consentUri = AdminConsent.BuildConsentUri(
        azureAd["Instance"] ?? "https://login.microsoftonline.com/",
        tenantId,
        clientId,
        AdminConsent.ResolveRedirectUri(postAuthenticationRedirect, context.Request),
        [scope],
        state);
    return Results.Redirect(consentUri.AbsoluteUri);
});

app.MapGet(AdminConsent.CallbackPath, async (
    HttpContext context,
    ICopilotAccessClient copilotAccess,
    CancellationToken cancellationToken) =>
{
    var query = context.Request.Query;
    var expectedState = context.Request.Cookies[AdminConsent.StateCookieName];
    context.Response.Cookies.Delete(AdminConsent.StateCookieName, new CookieOptions { Path = AdminConsent.CallbackPath });

    string outcome;
    if (string.IsNullOrEmpty(expectedState)
        || !string.Equals(expectedState, query["state"].FirstOrDefault(), StringComparison.Ordinal))
    {
        outcome = "invalid_state";
    }
    else if (string.Equals(query["admin_consent"].FirstOrDefault(), "True", StringComparison.OrdinalIgnoreCase))
    {
        outcome = "granted";
        if (context.User.Identity?.IsAuthenticated == true)
        {
            // Replace the cached "unconfirmed" entitlement with a fresh Graph check.
            var status = await copilotAccess.GetStatusAsync(GetUserEmail(context.User), true, cancellationToken);
            app.Logger.LogInformation(
                "Admin consent granted. Copilot licence check is now {LicenseCheckStatus}.",
                status.LicenseCheckStatus);
        }
    }
    else
    {
        outcome = "failed";
        app.Logger.LogWarning(
            "Admin consent was not granted. Error: {Error}. Description: {Description}",
            query["error"].FirstOrDefault(),
            query["error_description"].FirstOrDefault());
    }

    return Results.Redirect(AuthenticationRedirects.Resolve(
        postAuthenticationRedirect,
        $"/?adminConsent={outcome}"));
})
    .AllowAnonymous();

app.MapGet("/api/me", (
    HttpContext context,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears) =>
{
    var roleContext = developmentRoles.GetContext(context);
    return Results.Ok(new
    {
        name = GetDisplayName(context.User),
        email = context.User.FindFirst("preferred_username")?.Value
            ?? context.User.FindFirst("email")?.Value,
        isDeveloper = roleContext.IsDeveloper,
        activeDevelopmentRole = roleContext.ActiveRole,
        activeDevelopmentUserEmail = roleContext.ActiveUserEmail,
        availableDevelopmentRoles = roleContext.AvailableRoles,
        rlsIdentity = roleContext.RlsIdentity,
        rlsEvaluation = roleContext.RlsEvaluation,
        currentSchoolYear = schoolYears.GetCurrentSchoolYear(context.User)
    });
});

app.MapPlanComposerPreferences();

app.MapGet("/api/dataverse/access-context", async (
    HttpContext context,
    IDataverseAccessContextClient dataverse,
    CancellationToken cancellationToken) =>
{
    var email = GetUserEmail(context.User);
    if (string.IsNullOrWhiteSpace(email))
    {
        return Results.Problem(
            title: "The signed-in account does not contain an email address.",
            statusCode: StatusCodes.Status400BadRequest);
    }

    var accessContext = await dataverse.GetAccessContextAsync(
        email,
        GetEntraObjectId(context.User),
        cancellationToken);
    return Results.Ok(accessContext);
});

app.MapGet("/api/assessments/context", async (
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null)
    {
        return Results.Problem(
            title: "The signed-in account does not contain an email address.",
            statusCode: StatusCodes.Status400BadRequest);
    }

    if (!accessContext.RoleRecordFound || !accessContext.PocEnabled || accessContext.EffectiveRole == "No Access")
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for FVSD Nexus assessment access.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        var workspaceContext = await assessments.GetWorkspaceContextAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            cancellationToken);
        return Results.Ok(workspaceContext);
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
});

app.MapGet("/api/assessments/teacher-sections", async (
    Guid schoolId,
    string sectionGroup,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for FVSD Nexus assessment access.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        var sections = await assessments.GetTeacherSectionsAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            schoolId,
            sectionGroup,
            cancellationToken);
        return Results.Ok(sections);
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapGet("/api/assessments/completion/tosrec", async (
    Guid schoolId, string sectionGroup, string? courseNumber, Guid? teacherId,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Assessment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetCompletionAsync(accessContext, role.ActiveRole, role.IsDeveloper,
            schoolId, sectionGroup, courseNumber, teacherId, schoolYears.GetCurrentSchoolYear(context.User), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapGet("/api/program-plans/class-overview", async (
    Guid? schoolId, Guid teacherId, string? sectionGroup, string? schoolYear, string? ippSection,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);

    var year = schoolYear ?? schoolYears.GetCurrentSchoolYear(context.User);
    var match = System.Text.RegularExpressions.Regex.Match(year, @"^(\d{4})\s*[-/]\s*(\d{4})$");
    if (!match.Success || int.Parse(match.Groups[2].Value) != int.Parse(match.Groups[1].Value) + 1)
        return Results.BadRequest(new { error = "Select a valid school year." });
    year = $"{match.Groups[1].Value} / {match.Groups[2].Value}";
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetEmpowerClassOverviewAsync(accessContext, role.ActiveRole,
            role.IsDeveloper, schoolId, teacherId, sectionGroup, year, cancellationToken, ippSection ?? "Empower Reading",
            schoolYears.GetCurrentSchoolYear(context.User)));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapGet("/api/program-plans/dashboard", async (
    Guid? schoolId, string? schoolYear,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);

    var year = schoolYear ?? schoolYears.GetCurrentSchoolYear(context.User);
    var yearMatch = System.Text.RegularExpressions.Regex.Match(year, @"^(\d{4})\s*[-/]\s*(\d{4})$");
    if (!yearMatch.Success
        || int.Parse(yearMatch.Groups[2].Value) != int.Parse(yearMatch.Groups[1].Value) + 1)
        return Results.BadRequest(new { error = "Select a valid school year." });
    year = $"{yearMatch.Groups[1].Value} / {yearMatch.Groups[2].Value}";

    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentProgramPlansDashboardAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, schoolId, year, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
});

app.MapGet("/api/assessments/dashboard", async (
    Guid? schoolId, string? sectionGroup, string? courseNumber, Guid? teacherId,
    string? assessmentType, int? period,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Assessment access is not enabled for this user.", statusCode: 403);

    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentScreenersDashboardAsync(
            accessContext, role.ActiveRole, role.IsDeveloper,
            schoolId, sectionGroup, courseNumber, teacherId,
            period ?? 1, schoolYears.GetCurrentSchoolYear(context.User), assessmentType, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapGet("/api/connectivity/dashboard", async (
    Guid schoolId, Guid? teacherId, int? period, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Connectivity access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.GetStudentConnectivityDashboardAsync(access, role.ActiveRole, role.IsDeveloper,
            schoolId, teacherId, period ?? 1, schoolYears.GetCurrentSchoolYear(context.User), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (ArgumentException exception) { return Results.Problem(title: exception.Message, statusCode: 400); }
});

app.MapGet("/api/class-assignments/report-options", async (Guid? schoolId, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Reporting access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        var options = await assessments.GetScreenerReportOptionsAsync(access, role.ActiveRole, role.IsDeveloper, cancellationToken);
        if (schoolId is not null)
        {
            var matrix = await assessments.GetAssessmentTestingMatrixAsync(access, role.ActiveRole, role.IsDeveloper,
                schoolId.Value, schoolYears.GetCurrentSchoolYear(context.User), cancellationToken);
            var configured = matrix.Rules.Where(rule => rule.Periods.Any(period => period.Required && period.Grades.Count > 0))
                .Select(rule => rule.AssessmentType).ToHashSet(StringComparer.OrdinalIgnoreCase);
            options = options with { AssessmentTypes = options.AssessmentTypes.Where(type => configured.Contains(type.Group)).ToArray() };
        }
        return Results.Ok(options);
    }
    catch (AssessmentWorkspaceAccessException error) { return Results.Problem(title: error.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException error) { return Results.Problem(title: error.Message, statusCode: 409); }
});

app.MapGet("/api/class-assignments/completions/options", async (Guid schoolId, string sectionGroup, Guid teacherSectionId,
    HttpContext context, IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Reporting access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.GetCompletionsReportOptionsAsync(access, role.ActiveRole, role.IsDeveloper,
            schoolId, sectionGroup, teacherSectionId, schoolYears.GetCurrentSchoolYear(context.User), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException error) { return Results.Problem(title: error.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException error) { return Results.Problem(title: error.Message, statusCode: 409); }
    catch (ArgumentException error) { return Results.Problem(title: error.Message, statusCode: 400); }
});

app.MapPost("/api/class-assignments/completions/results", async (CompletionsReportRequest request, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears, CompletionsReportSnapshots snapshots, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    try { DataverseAssessmentWorkspaceClient.ValidateCompletionsReport(request); }
    catch (ArgumentException error) { return Results.Problem(title: error.Message, statusCode: 400); }
    var currentYear = schoolYears.GetCurrentSchoolYear(context.User);
    if (!AssessmentGovernance.SameSchoolYear(request.SchoolYear, currentYear))
        return Results.Problem(title: "Completions Report is limited to the current school year.", statusCode: 400);
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Reporting access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        var result = await assessments.GetCompletionsReportAsync(access, role.ActiveRole, role.IsDeveloper, request with { SchoolYear = currentYear }, cancellationToken);
        if (result.StudentCount == 0 || result.Dataset is null)
            return Results.Problem(title: "This section has no students to report.", statusCode: 409);
        return Results.Ok(result with { ResultToken = snapshots.Create(ScreenerReportSnapshots.Owner(context.User, access, role), result.Dataset) });
    }
    catch (AssessmentWorkspaceAccessException error) { return Results.Problem(title: error.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException error) { return Results.Problem(title: error.Message, statusCode: 409); }
    catch (ArgumentException error) { return Results.Problem(title: error.Message, statusCode: 400); }
});

app.MapPost("/api/class-assignments/completions/pdf", async (CompletionsReportPdfRequest request, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears, CompletionsReportSnapshots snapshots,
    ICompletionsReportPdfRenderer renderer, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    if (string.IsNullOrWhiteSpace(request.ResultToken)) return Results.Problem(title: "Select Get Results before previewing this report.", statusCode: 400);
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Reporting access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        var data = snapshots.Get(request.ResultToken, ScreenerReportSnapshots.Owner(context.User, access, role));
        if (!AssessmentGovernance.SameSchoolYear(data.SchoolYear, schoolYears.GetCurrentSchoolYear(context.User)))
            return Results.Problem(title: "Report results have expired. Select Get Results again.", statusCode: 409);
        var roster = await assessments.GetStudentsAsync(access, role.ActiveRole, role.IsDeveloper, data.Section.Id, cancellationToken);
        if (!roster.Select(student => student.Id).ToHashSet().SetEquals(data.Students.Select(student => student.Id)))
            return Results.Problem(title: "This section's student list has changed. Select Get Results again.", statusCode: 409);
        var pdf = renderer.Render(data, cancellationToken);
        return pdf is null ? Results.Problem(title: "Report PDF generation is not available. Please try again later.", statusCode: 503)
            : Results.File(pdf, "application/pdf", "completions-" + data.SchoolYear.Replace(" / ", "-").Replace('/', '-') + ".pdf");
    }
    catch (AssessmentWorkspaceAccessException error) { return Results.Problem(title: error.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException error) { return Results.Problem(title: error.Message, statusCode: 409); }
    catch (ArgumentException error) { return Results.Problem(title: error.Message, statusCode: 400); }
});

app.MapPost("/api/class-assignments/report-card/results", async (ScreenerReportRequest request, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears, ScreenerReportSnapshots snapshots, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    try { DataverseAssessmentWorkspaceClient.ValidateScreenerReportRequest(request); }
    catch (ArgumentException error) { return Results.Problem(title: error.Message, statusCode: 400); }
    var currentYear = schoolYears.GetCurrentSchoolYear(context.User);
    if (!AssessmentGovernance.SameSchoolYear(request.SchoolYear, currentYear))
        return Results.Problem(title: "Report Card is limited to the current school year.", statusCode: 400);
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Reporting access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        var result = await assessments.GetScreenerReportResultsAsync(access, role.ActiveRole, role.IsDeveloper,
            request with { SchoolYear = currentYear, Grades = null }, cancellationToken);
        var token = result.Dataset is null ? null : snapshots.Create(ScreenerReportSnapshots.Owner(context.User, access, role), result.Dataset);
        return Results.Ok(result with { ResultToken = token });
    }
    catch (AssessmentWorkspaceAccessException error) { return Results.Problem(title: error.Message, statusCode: 403); }
    catch (ArgumentException error) { return Results.Problem(title: error.Message, statusCode: 400); }
});

app.MapPost("/api/class-assignments/report-card/pdf", async (ScreenerReportPdfRequest request, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears, ScreenerReportSnapshots snapshots,
    IScreenerReportPdfRenderer renderer, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    if (string.IsNullOrWhiteSpace(request.ResultToken) || request.StudentIds is null || request.StudentIds.Count == 0)
        return Results.Problem(title: "Select Get Results, then choose students from those results.", statusCode: 400);
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Reporting access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        var data = snapshots.Get(request.ResultToken, ScreenerReportSnapshots.Owner(context.User, access, role));
        if (!AssessmentGovernance.SameSchoolYear(data.SchoolYear, schoolYears.GetCurrentSchoolYear(context.User)))
            return Results.Problem(title: "Report results have expired. Select Get Results again.", statusCode: 409);
        if (request.StudentIds.Distinct().Count() != request.StudentIds.Count || request.StudentIds.Any(id => !data.Entries.Any(entry => entry.StudentId == id)))
            return Results.Problem(title: "Choose students from the loaded report results.", statusCode: 400);
        // Recheck current section membership without repeating assessment reads.
        var roster = await assessments.GetStudentsAsync(access, role.ActiveRole, role.IsDeveloper, data.Section.Id, cancellationToken);
        if (request.StudentIds.Any(id => !roster.Any(student => student.Id == id)))
            return Results.Problem(title: "A selected student is no longer available in this section. Select Get Results again.", statusCode: 403);
        var pdf = renderer.Render(data, request.StudentIds, cancellationToken);
        return pdf is null ? Results.Problem(title: "Report PDF generation is not available. Please try again later.", statusCode: 503)
            : Results.File(pdf, "application/pdf", "report-card-" + data.SchoolYear.Replace(" / ", "-").Replace('/', '-') + ".pdf");
    }
    catch (AssessmentWorkspaceAccessException error) { return Results.Problem(title: error.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException error) { return Results.Problem(title: error.Message, statusCode: 409); }
    catch (ArgumentException error) { return Results.Problem(title: error.Message, statusCode: 400); }
});

app.MapGet("/api/connectivity/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/history", async (
    Guid teacherSectionId, Guid studentId, HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Connectivity access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        var surveys = await assessments.GetStudentConnectivitySurveysAsync(access, role.ActiveRole, role.IsDeveloper,
            teacherSectionId, studentId, cancellationToken);
        return Results.Ok(surveys.Select(survey => new ConnectivityHistoryRecord(survey.Id, survey.SchoolYear,
            survey.Period, survey.SurveyDate, survey.GradeAtSurvey, survey.Bes)));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
});

app.MapGet("/api/connectivity/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/surveys", async (
    Guid teacherSectionId, Guid studentId, HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Connectivity access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.GetStudentConnectivitySurveysAsync(access, role.ActiveRole, role.IsDeveloper,
            teacherSectionId, studentId, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
});

app.MapGet("/api/assessments/testing-matrix/{schoolId:guid}", async (
    Guid schoolId, HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Assessment access is not enabled for this user.", statusCode: 403);
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.GetAssessmentTestingMatrixAsync(accessContext, role.ActiveRole,
            role.IsDeveloper, schoolId, schoolYears.GetCurrentSchoolYear(context.User), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
});

app.MapGet("/api/assessments/section-groups", async (
    Guid schoolId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for FVSD Nexus assessment access.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        var sectionGroups = await assessments.GetSectionGroupsAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            schoolId,
            cancellationToken);
        return Results.Ok(sectionGroups);
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
});

app.MapGet("/api/assessments/teacher-sections/{teacherSectionId:guid}/students", async (
    Guid teacherSectionId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for FVSD Nexus assessment access.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        var students = await assessments.GetStudentsAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            cancellationToken);
        return Results.Ok(students);
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
});

app.MapGet("/api/assessments/teacher-sections/{teacherSectionId:guid}/student-statuses", async (
    Guid teacherSectionId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for FVSD Nexus assessment access.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "private, max-age=30";
        var statuses = await assessments.GetStudentAssessmentStatusesAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            schoolYears.GetCurrentSchoolYear(context.User),
            cancellationToken);
        return Results.Ok(statuses);
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
});

app.MapGet("/api/assessments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/history", async (
    Guid teacherSectionId, Guid studentId, string focusArea, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "The signed-in user is not enabled for FVSD Nexus assessment access.", statusCode: StatusCodes.Status403Forbidden);
    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.GetAssessmentHistoryAsync(accessContext, developmentContext.ActiveRole,
            developmentContext.IsDeveloper, teacherSectionId, studentId, focusArea, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.MapGet("/api/assessments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/history/tosrec", async (
    Guid teacherSectionId,
    Guid studentId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for FVSD Nexus assessment access.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        var history = await assessments.GetTosrecAssessmentsAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            cancellationToken);
        return Results.Ok(history);
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans", async (
    Guid teacherSectionId,
    Guid studentId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        var plans = await assessments.GetStudentPlansAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            cancellationToken);
        return Results.Ok(plans);
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans", async (
    Guid teacherSectionId,
    Guid studentId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        var plan = await assessments.CreateStudentPlanAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            schoolYears.GetCurrentSchoolYear(context.User),
            cancellationToken);
        return Results.Created(
            $"/api/class-assignments/teacher-sections/{teacherSectionId:D}/students/{studentId:D}/plans/{plan.Id:D}",
            plan);
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/modules", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanModulesAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/screeners", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanScreenersAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            schoolYears.GetCurrentSchoolYear(context.User),
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/oral-reading-fluency", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanOralReadingFluencyAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/oral-reading-fluency/options", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanOralReadingFluencyOptionsAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/oral-reading-fluency", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    StudentPlanOralReadingFluencyCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.CreateStudentPlanOralReadingFluencyAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/oral-reading-fluency/{resultId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid resultId,
    StudentPlanOralReadingFluencyCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        var commandWithETag = command with { ETag = context.Request.Headers.IfMatch.FirstOrDefault() };
        return Results.Ok(await assessments.UpdateStudentPlanOralReadingFluencyAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, resultId,
            schoolYears.GetCurrentSchoolYear(context.User), commandWithETag, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapDelete("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/oral-reading-fluency/{resultId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid resultId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.DeleteStudentPlanOralReadingFluencyAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, resultId,
            schoolYears.GetCurrentSchoolYear(context.User),
            context.Request.Headers.IfMatch.FirstOrDefault(), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});


app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/word-study", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanWordStudyAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/word-study/options", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanWordStudyOptionsAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/word-study", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    StudentPlanWordStudyCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.CreateStudentPlanWordStudyAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/word-study/{recordId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid recordId,
    StudentPlanWordStudyCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        var commandWithETag = command with { ETag = context.Request.Headers.IfMatch.FirstOrDefault() };
        return Results.Ok(await assessments.UpdateStudentPlanWordStudyAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, recordId,
            schoolYears.GetCurrentSchoolYear(context.User), commandWithETag, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapDelete("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/word-study/{recordId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid recordId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.DeleteStudentPlanWordStudyAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, recordId,
            schoolYears.GetCurrentSchoolYear(context.User),
            context.Request.Headers.IfMatch.FirstOrDefault(), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/empower-reading", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanEmpowerAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPut("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/empower-reading/goals/{goalId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid goalId,
    StudentPlanEmpowerProgressCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        var commandWithETag = command with { ETag = context.Request.Headers.IfMatch.FirstOrDefault() };
        return Results.Ok(await assessments.SaveStudentPlanEmpowerProgressAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, goalId,
            schoolYears.GetCurrentSchoolYear(context.User), commandWithETag, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/mathematics", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanMathematicsAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPut("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/mathematics/goals/{goalId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid goalId,
    StudentPlanMathematicsProgressCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        var commandWithETag = command with { ETag = context.Request.Headers.IfMatch.FirstOrDefault() };
        return Results.Ok(await assessments.SaveStudentPlanMathematicsProgressAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, goalId,
            schoolYears.GetCurrentSchoolYear(context.User), commandWithETag, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/fmcs-foundations", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanFmcsAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/fmcs-foundations/outcomes", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    StudentPlanFmcsOutcomeCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.InitializeStudentPlanFmcsOutcomeAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPut("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/fmcs-foundations/goals/{goalId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid goalId,
    StudentPlanFmcsProgressCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        var commandWithETag = command with { ETag = context.Request.Headers.IfMatch.FirstOrDefault() };
        return Results.Ok(await assessments.SaveStudentPlanFmcsProgressAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, goalId,
            schoolYears.GetCurrentSchoolYear(context.User), commandWithETag, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/writing-snapshots", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanWritingSnapshotsAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/writing-snapshots", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var form = await ReadWritingSnapshotFormAsync(context.Request, null, cancellationToken);
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.CreateStudentPlanWritingSnapshotAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), form.Command, form.File, form.Image, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/writing-snapshots/{snapshotId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid snapshotId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var form = await ReadWritingSnapshotFormAsync(
            context.Request, context.Request.Headers.IfMatch.FirstOrDefault(), cancellationToken);
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.UpdateStudentPlanWritingSnapshotAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, snapshotId,
            schoolYears.GetCurrentSchoolYear(context.User), form.Command, form.File, form.Image, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapDelete("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/writing-snapshots/{snapshotId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid snapshotId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.DeleteStudentPlanWritingSnapshotAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, snapshotId,
            schoolYears.GetCurrentSchoolYear(context.User), context.Request.Headers.IfMatch.FirstOrDefault(), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/writing-snapshots/{snapshotId:guid}/{contentKind}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid snapshotId,
    string contentKind,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    if (contentKind is not ("file" or "image"))
        return Results.NotFound();
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        var content = await assessments.GetStudentPlanWritingSnapshotContentAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, snapshotId,
            string.Equals(contentKind, "image", StringComparison.OrdinalIgnoreCase), cancellationToken);
        context.Response.Headers.CacheControl = "private, max-age=300";
        return string.Equals(contentKind, "image", StringComparison.OrdinalIgnoreCase)
            ? Results.File(content.Content, content.ContentType, enableRangeProcessing: false)
            : Results.File(content.Content, content.ContentType, content.FileName, enableRangeProcessing: false);
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (HttpRequestException exception) when (exception.StatusCode == System.Net.HttpStatusCode.NotFound)
    {
        return Results.NotFound();
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/strengths", async (
    Guid teacherSectionId, Guid studentId, Guid planId, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanStrengthsAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, schoolYears.GetCurrentSchoolYear(context.User), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/strengths", async (
    Guid teacherSectionId, Guid studentId, Guid planId, StudentPlanStrengthCommand command,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.SaveStudentPlanStrengthAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, null,
            schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/strengths/{strengthId:guid}", async (
    Guid teacherSectionId, Guid studentId, Guid planId, Guid strengthId,
    StudentPlanStrengthCommand command, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.SaveStudentPlanStrengthAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, strengthId,
            schoolYears.GetCurrentSchoolYear(context.User),
            command with { ETag = context.Request.Headers.IfMatch.FirstOrDefault() }, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/teacher-comments", async (
    Guid teacherSectionId, Guid studentId, Guid planId, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanTeacherCommentsAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/teacher-comments", async (
    Guid teacherSectionId, Guid studentId, Guid planId, StudentPlanTeacherCommentCommand command,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.CreateStudentPlanTeacherCommentAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/teacher-comments/{commentId:guid}", async (
    Guid teacherSectionId, Guid studentId, Guid planId, Guid commentId,
    StudentPlanTeacherCommentCommand command, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.UpdateStudentPlanTeacherCommentAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, commentId,
            schoolYears.GetCurrentSchoolYear(context.User),
            command with { ETag = context.Request.Headers.IfMatch.FirstOrDefault() }, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapDelete("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/teacher-comments/{commentId:guid}", async (
    Guid teacherSectionId, Guid studentId, Guid planId, Guid commentId, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.DeleteStudentPlanTeacherCommentAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, commentId,
            schoolYears.GetCurrentSchoolYear(context.User), context.Request.Headers.IfMatch.FirstOrDefault(), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});


app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/interventions", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanInterventionsAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/interventions/options", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanInterventionOptionsAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/interventions", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    StudentPlanInterventionCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.CreateStudentPlanInterventionAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/interventions/{interventionId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid interventionId,
    StudentPlanInterventionCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        var commandWithETag = command with { ETag = context.Request.Headers.IfMatch.FirstOrDefault() };
        return Results.Ok(await assessments.UpdateStudentPlanInterventionAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            interventionId, schoolYears.GetCurrentSchoolYear(context.User), commandWithETag, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapDelete("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/interventions/{interventionId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid interventionId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.DeleteStudentPlanInterventionAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            interventionId, schoolYears.GetCurrentSchoolYear(context.User),
            context.Request.Headers.IfMatch.FirstOrDefault(), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/goals/curriculum/{level}", async (
    Guid teacherSectionId, Guid studentId, Guid planId, string level, Guid? parentId, Guid? curriculumId, int? grade,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.GetStudentPlanCurriculumAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId, level, parentId,
             cancellationToken, curriculumId, grade));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
    catch (ArgumentException exception) { return Results.BadRequest(new { title = exception.Message }); }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/external-team", async (
    Guid teacherSectionId, Guid studentId, Guid planId, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.GetStudentPlanExternalTeamAsync(access, role.ActiveRole, role.IsDeveloper,
            teacherSectionId, studentId, planId, schoolYears.GetCurrentSchoolYear(context.User), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/external-team/changes", async (
    Guid teacherSectionId, Guid studentId, Guid planId, StudentPlanExternalTeamChange command, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.ChangeStudentPlanExternalTeamAsync(access, role.ActiveRole, role.IsDeveloper,
            teacherSectionId, studentId, planId, schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
    catch (ArgumentException exception) { return Results.Problem(title: exception.Message, statusCode: 400); }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/reflection-transition", async (
    Guid teacherSectionId, Guid studentId, Guid planId,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.GetStudentPlanReflectionTransitionAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/reflection-transition/changes", async (
    Guid teacherSectionId, Guid studentId, Guid planId, StudentReflectionTransitionInput command,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.SaveStudentPlanReflectionTransitionAsync(accessContext, role.ActiveRole,
            role.IsDeveloper, teacherSectionId, studentId, planId, schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
    catch (ArgumentException exception) { return Results.BadRequest(new { title = exception.Message }); }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/behaviour-plans", async (
    Guid teacherSectionId, Guid studentId, Guid planId,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.GetStudentPlanBehaviourPlansAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/behaviour-plans/changes", async (
    Guid teacherSectionId, Guid studentId, Guid planId, StudentBehaviourPlanInput command,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.SaveStudentPlanBehaviourPlanAsync(accessContext, role.ActiveRole,
            role.IsDeveloper, teacherSectionId, studentId, planId, schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
    catch (ArgumentException exception) { return Results.BadRequest(new { title = exception.Message }); }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/crisis-management-plans/changes", async (
    Guid teacherSectionId, Guid studentId, Guid planId, StudentCrisisManagementPlanChange command,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.ChangeStudentPlanCrisisManagementPlansAsync(accessContext,
            role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
    catch (ArgumentException exception) { return Results.BadRequest(new { title = exception.Message }); }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/goals", async (
    Guid teacherSectionId, Guid studentId, Guid planId,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.GetStudentPlanGoalsAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
             cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
    catch (ArgumentException exception) { return Results.BadRequest(new { title = exception.Message }); }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/goals/changes", async (
    Guid teacherSectionId, Guid studentId, Guid planId,
    StudentPlanGoalsChange command,
    HttpContext context, IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments, IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears, CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student Program Plan access is not enabled for this user.", statusCode: 403);
    context.Response.Headers.CacheControl = "no-store";
    try
    {
        var role = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.ChangeStudentPlanGoalsAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
    catch (ArgumentException exception) { return Results.BadRequest(new { title = exception.Message }); }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/signatures", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanSignaturesAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/documents/{documentId:guid}/signature-review", async (
    Guid teacherSectionId, Guid studentId, Guid planId, Guid documentId, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDevelopmentRoleService developmentRoles,
    StudentPlanSignatureWorkflow workflow, IOptions<DocusignOptions> options, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "no-store";
    if (!DocusignEndpoints.IsSameOriginAction(context, options.Value)) return Results.BadRequest(new { title = "Open Get Signatures within the selected IPP." });
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled) return Results.Forbid();
    try
    {
        var role = developmentRoles.GetContext(context);
        if (role.ActiveUserEmail is not null || (role.ActiveRole is not null && role.ActiveRole != access.EffectiveRole))
            return Results.Problem(title: "Return to your real user and role before requesting signatures.", statusCode: 403);
        return Results.Ok(await workflow.ReviewAsync(access, role.ActiveRole, role.IsDeveloper,
            GetUserEmail(context.User) ?? throw new AssessmentWorkspaceAccessException("A signed-in user is required."),
            teacherSectionId, studentId, planId, documentId, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
    catch (ArgumentException exception) { return Results.BadRequest(new { title = exception.Message }); }
    catch (DocusignConnectionException exception) { return Results.Problem(title: exception.Message, statusCode: 503); }
    catch (HttpRequestException) { return Results.Problem(title: "The signature review service could not be reached. Try again.", statusCode: 502); }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/signatures/send", async (
    Guid teacherSectionId, Guid studentId, Guid planId, StudentPlanSignatureSendCommand command, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDevelopmentRoleService developmentRoles,
    StudentPlanSignatureWorkflow workflow, IOptions<DocusignOptions> options, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "no-store";
    if (!DocusignEndpoints.IsSameOriginAction(context, options.Value)) return Results.BadRequest(new { title = "Send signatures from the reviewed IPP request." });
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled) return Results.Forbid();
    try
    {
        var role = developmentRoles.GetContext(context);
        if (role.ActiveUserEmail is not null || (role.ActiveRole is not null && role.ActiveRole != access.EffectiveRole))
            return Results.Problem(title: "Return to your real user and role before sending signatures.", statusCode: 403);
        // Finish send/tracking even if the browser closes while the request runs.
        using var sendTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        return Results.Ok(await workflow.SendAsync(access, role.ActiveRole, role.IsDeveloper,
            GetUserEmail(context.User) ?? throw new AssessmentWorkspaceAccessException("A signed-in user is required."),
            teacherSectionId, studentId, planId, command, sendTimeout.Token));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
    catch (ArgumentException exception) { return Results.BadRequest(new { title = exception.Message }); }
    catch (DocusignConnectionException exception) { return Results.Problem(title: exception.Message, statusCode: 503); }
    catch (HttpRequestException) { return Results.Problem(title: "The request could not be confirmed. Retry from this same review to recover its envelope.", statusCode: 502); }
    catch (OperationCanceledException) { return Results.Problem(title: "The request timed out. Retry from this same review to recover its envelope without creating another.", statusCode: 504); }
});

app.MapMethods("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/signatures/envelope-status", ["GET", "POST"], async (
    Guid teacherSectionId, Guid studentId, Guid planId, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, IDocusignMcpClient docusign, TimeProvider clock, IOptions<DocusignOptions> docusignOptions,
    CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "no-store";
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        if (HttpMethods.IsPost(context.Request.Method))
        {
            if (!DocusignEndpoints.IsSameOriginAction(context, docusignOptions.Value))
                return Results.BadRequest(new { error = "Use Check status within the IPP to update signature dates." });
            return Results.Ok(await StudentPlanEnvelopeStatusChecks.SynchronizeAsync(
                token => assessments.GetStudentPlanSignaturesAsync(accessContext, role.ActiveRole, role.IsDeveloper,
                    teacherSectionId, studentId, planId, token), docusign,
                (command, token) => assessments.SaveStudentPlanSignatureTrackingAsync(accessContext, role.ActiveRole, role.IsDeveloper,
                    teacherSectionId, studentId, planId, command, token), clock, cancellationToken));
        }
        return Results.Ok(await StudentPlanEnvelopeStatusChecks.CheckAsync(
            token => assessments.GetStudentPlanSignaturesAsync(accessContext, role.ActiveRole, role.IsDeveloper,
                teacherSectionId, studentId, planId, token),
            docusign.GetEnvelopeStatusAsync, clock, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
    catch (DocusignConnectionException exception) { return Results.Problem(title: exception.Message, statusCode: 503); }
    catch (HttpRequestException) { return Results.Problem(title: "The signature status service could not be reached. Try again.", statusCode: 502); }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    { return Results.Problem(title: "The signature status check timed out. Try again.", statusCode: 504); }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/signatures/options", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanSignatureOptionsAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/signatures", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    StudentPlanSignatureCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.CreateStudentPlanSignatureAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/signatures/order", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    StudentPlanSignatureOrderCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.ReorderStudentPlanSignaturesAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            schoolYears.GetCurrentSchoolYear(context.User), command, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/signatures/{signatureId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid signatureId,
    StudentPlanSignatureCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        var commandWithETag = command with { ETag = context.Request.Headers.IfMatch.FirstOrDefault() };
        return Results.Ok(await assessments.UpdateStudentPlanSignatureAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            signatureId, schoolYears.GetCurrentSchoolYear(context.User), commandWithETag, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapDelete("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/signatures/{signatureId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid signatureId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Class Assignment access is not enabled for this user.", statusCode: 403);
    try
    {
        var role = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.DeleteStudentPlanSignatureAsync(
            accessContext, role.ActiveRole, role.IsDeveloper, teacherSectionId, studentId, planId,
            signatureId, schoolYears.GetCurrentSchoolYear(context.User),
            context.Request.Headers.IfMatch.FirstOrDefault(), cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message, title = exception.Message });
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/coding", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanCodingAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/coding", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    StudentPlanCodingCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.UpdateStudentPlanCodingAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            command,
            context.Request.Headers.IfMatch.FirstOrDefault() ?? string.Empty,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/document-preview", async (
    Guid teacherSectionId, Guid studentId, Guid planId,
    StudentPlanPreviewOptions options, HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, IStudentPlanPdfRenderer renderer, StudentPlanCompositionTicket compositions,
    CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student program plan access is not enabled for this user.", statusCode: 403);
    try
    {
        var development = developmentRoles.GetContext(context);
        var plan = await assessments.GetStudentPlanModulesAsync(accessContext, development.ActiveRole,
            development.IsDeveloper, teacherSectionId, studentId, planId, cancellationToken);
        var expectedVersion = context.Request.Headers.IfMatch.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(expectedVersion))
            return Results.Problem(title: "Reload the plan before previewing the document.", statusCode: 428);
        if (!string.Equals(expectedVersion, plan.ETag, StringComparison.Ordinal))
            return Results.Problem(title: "The plan has changed. Reload it before previewing the document.", statusCode: 409);
        var source = StudentPlanPdfSource.Create(accessContext, development.ActiveRole, development.IsDeveloper,
            teacherSectionId, studentId, plan, options);
        var document = await renderer.RenderAsync(source, cancellationToken);
        if (document is null)
            return Results.Problem(title: "PDF preview is not available yet.", statusCode: 503,
                extensions: new Dictionary<string, object?> { ["code"] = "document_preview_unavailable" });
        if (document.Content.Length < 5 || !document.Content.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
            return Results.Problem(title: "The document preview could not be generated. Please try again.", statusCode: 502);
        context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'self';";
        context.Response.Headers["X-Nexus-Preview-Scope"] = document.PreviewScope;
        if (options.BuilderPreview && !options.OpeningPageOnly && plan.DocumentIdentity is not null
            && document.ComposedAt is not null && document.Keywords is not null)
            context.Response.Headers["X-Nexus-Composition"] = compositions.Create(context.User, teacherSectionId, studentId, plan, document);
        return Results.File(document.Content, "application/pdf");
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 403);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 400);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: 409);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/documents", async (
    Guid teacherSectionId, Guid studentId, Guid planId, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, StudentPlanCompositionTicket compositions, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
        return Results.Problem(title: "Student program plan access is not enabled for this user.", statusCode: 403);
    try
    {
        var development = developmentRoles.GetContext(context);
        var plan = await assessments.GetStudentPlanModulesAsync(accessContext, development.ActiveRole,
            development.IsDeveloper, teacherSectionId, studentId, planId, cancellationToken);
        var expectedVersion = context.Request.Headers.IfMatch.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(expectedVersion))
            return Results.Problem(title: "Refresh the composed PDF before saving it.", statusCode: 428);
        if (!string.Equals(expectedVersion, plan.ETag, StringComparison.Ordinal))
            return Results.Problem(title: "The plan has changed. Reload it and refresh the preview before saving.", statusCode: 409);
        if (!context.Request.HasFormContentType)
            return Results.Problem(title: "A composed PDF and its composition receipt are required.", statusCode: 400);
        var form = await context.Request.ReadFormAsync(cancellationToken);
        var receiptText = form["composition"].Count == 1 ? form["composition"][0] : null;
        var file = form.Files.GetFile("pdf");
        if (string.IsNullOrWhiteSpace(receiptText) || file is null || form.Files.Count != 1 || file.Length is < 5 or > StudentPlanCompositionTicket.MaxPdfBytes)
            return Results.Problem(title: "A composed PDF up to 20 MB and its composition receipt are required.", statusCode: 400);
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);
        var content = buffer.ToArray();
        var receipt = compositions.Validate(receiptText, context.User, teacherSectionId, studentId, planId, plan.ETag, content);
        var saved = await assessments.SaveStudentPlanDocumentAsync(accessContext, development.ActiveRole,
            development.IsDeveloper, teacherSectionId, studentId, planId, receipt.Note(GetDisplayName(context.User), content), cancellationToken);
        return Results.Ok(saved);
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (AssessmentWorkspaceConflictException exception) { return Results.Problem(title: exception.Message, statusCode: 409); }
    catch (ArgumentException exception) { return Results.Problem(title: exception.Message, statusCode: 400); }
    catch (InvalidDataException) { return Results.Problem(title: "The composed PDF upload could not be read.", statusCode: 400); }
    catch (HttpRequestException exception)
    {
        return Results.Problem(title: exception.StatusCode == System.Net.HttpStatusCode.Forbidden
            ? "Your account does not have permission to attach a composed plan to this IPP."
            : "The plan could not be attached. Please try Save to Plan again. The same composition will not create duplicate attachments.",
            statusCode: exception.StatusCode == System.Net.HttpStatusCode.Forbidden ? 403 : 502);
    }
});

app.MapPost("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/documents/upload", async (
    Guid teacherSectionId, Guid studentId, Guid planId, HttpContext context,
    IDataverseAccessContextClient accessContextClient, IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles, CancellationToken cancellationToken) =>
{
    context.Response.Headers.CacheControl = "private, no-store";
    var access = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (access is null || !access.RoleRecordFound || !access.PocEnabled)
        return Results.Problem(title: "Student program plan access is not enabled for this user.", statusCode: 403);
    if (context.Request.Headers["X-Nexus-Document-Upload"] != "true")
        return Results.Problem(title: "Upload documents from Document Management within the selected IPP.", statusCode: 400);
    try
    {
        var development = developmentRoles.GetContext(context);
        // Verify assignment/student/IPP scope before buffering the attachment.
        await assessments.GetStudentPlanModulesAsync(access, development.ActiveRole, development.IsDeveloper,
            teacherSectionId, studentId, planId, cancellationToken);
        if (!context.Request.HasFormContentType) throw new ArgumentException("Choose a document to upload.");
        var form = await context.Request.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file");
        if (file is null || form.Files.Count != 1 || file.Length is < 1 or > StudentPlanDocumentUpload.MaxBytes)
            throw new ArgumentException("Choose one non-empty document up to 20 MB.");
        if (!Guid.TryParse(form["id"].FirstOrDefault(), out var id) || id == Guid.Empty)
            throw new ArgumentException("Reopen Upload document and try again.");
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        var upload = StudentPlanDocumentUpload.Create(id, form["title"].FirstOrDefault(), form["description"].FirstOrDefault(),
            file.FileName, buffer.ToArray());
        return Results.Ok(await assessments.UploadStudentPlanDocumentAsync(access, development.ActiveRole, development.IsDeveloper,
            teacherSectionId, studentId, planId, upload, cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception) { return Results.Problem(title: exception.Message, statusCode: 403); }
    catch (ArgumentException exception) { return Results.Problem(title: exception.Message, statusCode: 400); }
    catch (InvalidDataException) { return Results.Problem(title: "The document upload could not be read.", statusCode: 400); }
    catch (HttpRequestException exception)
    {
        return Results.Problem(title: exception.StatusCode == System.Net.HttpStatusCode.Forbidden
            ? "Your account does not have permission to attach documents to this IPP."
            : exception.StatusCode == System.Net.HttpStatusCode.BadRequest
                ? "Dataverse could not accept this attachment. Check the file type and your organisation's attachment size limit."
                : "The document could not be uploaded. Try again; retrying this upload will not create a duplicate attachment.",
            statusCode: exception.StatusCode == System.Net.HttpStatusCode.Forbidden ? 403 : 502);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/documents", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.GetStudentPlanDocumentsAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
});

app.MapGet("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/documents/{documentId:guid}/content", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid documentId,
    bool download,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        var document = await assessments.GetStudentPlanDocumentContentAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            documentId,
            cancellationToken);
        context.Response.Headers.CacheControl = "private, no-store";
        context.Response.Headers.ContentSecurityPolicy =
            "default-src 'none'; frame-ancestors 'self';";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        var pdf = string.Equals(document.MimeType, "application/pdf", StringComparison.OrdinalIgnoreCase);
        // Only PDFs are displayed inline. Other note attachments download with
        // their original names and types rather than being treated as PDFs.
        var mimeType = pdf ? "application/pdf" : "application/octet-stream";
        return Results.File(
            document.Content,
            mimeType,
            download || !pdf ? document.FileName : null,
            enableRangeProcessing: true);
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/consent-support", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    StudentPlanConsentSupportCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.UpdateStudentPlanConsentSupportAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            command,
            context.Request.Headers.IfMatch.FirstOrDefault() ?? string.Empty,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/attendance", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    StudentPlanAttendanceCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.UpdateStudentPlanAttendanceAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            command,
            context.Request.Headers.IfMatch.FirstOrDefault() ?? string.Empty,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.MapPatch("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/signature-details", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    StudentPlanSignatureDetailsCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await assessments.UpdateStudentPlanSignatureDetailsAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            command,
            context.Request.Headers.IfMatch.FirstOrDefault() ?? string.Empty,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.MapPut("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/modules/{moduleId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid moduleId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.AddStudentPlanModuleAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            moduleId,
            context.Request.Headers.IfMatch.FirstOrDefault() ?? string.Empty,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.MapDelete("/api/class-assignments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/plans/{planId:guid}/modules/{moduleId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid planId,
    Guid moduleId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for the FVSD Nexus Class Assignment workspace.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        return Results.Ok(await assessments.RemoveStudentPlanModuleAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            planId,
            moduleId,
            context.Request.Headers.IfMatch.FirstOrDefault() ?? string.Empty,
            cancellationToken));
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.MapGet("/api/assessments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/entry/tosrec/references", async (
    Guid teacherSectionId,
    Guid studentId,
    int period,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for FVSD Nexus assessment access.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        var options = await assessments.GetTosrecReferenceOptionsAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            period,
            cancellationToken);
        return Results.Ok(options);
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.MapPost("/api/assessments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/entry/tosrec", async (
    Guid teacherSectionId,
    Guid studentId,
    TosrecAssessmentCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for FVSD Nexus assessment access.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        await assessments.CreateTosrecAssessmentAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            schoolYears.GetCurrentSchoolYear(context.User),
            command,
            cancellationToken);
        return Results.NoContent();
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.MapPatch("/api/assessments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/entry/tosrec/{assessmentId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid assessmentId,
    TosrecAssessmentCommand command,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    TimeProvider timeProvider,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for FVSD Nexus assessment access.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        await assessments.UpdateTosrecAssessmentAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            assessmentId,
            schoolYears.GetCurrentSchoolYear(context.User),
            GetCurrentAssessmentPeriod(timeProvider),
            command,
            cancellationToken);
        return Results.NoContent();
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.MapDelete("/api/assessments/teacher-sections/{teacherSectionId:guid}/students/{studentId:guid}/entry/tosrec/{assessmentId:guid}", async (
    Guid teacherSectionId,
    Guid studentId,
    Guid assessmentId,
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    IDevelopmentRoleService developmentRoles,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    var accessContext = await GetDataverseAccessContextAsync(context, accessContextClient, cancellationToken);
    if (accessContext is null || !accessContext.RoleRecordFound || !accessContext.PocEnabled)
    {
        return Results.Problem(
            title: "The signed-in user is not enabled for FVSD Nexus assessment access.",
            statusCode: StatusCodes.Status403Forbidden);
    }

    try
    {
        var developmentContext = developmentRoles.GetContext(context);
        await assessments.DeleteTosrecAssessmentAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            teacherSectionId,
            studentId,
            assessmentId,
            schoolYears.GetCurrentSchoolYear(context.User),
            context.Request.Headers["If-Match"].FirstOrDefault(),
            cancellationToken);
        return Results.NoContent();
    }
    catch (AssessmentWorkspaceAccessException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status403Forbidden);
    }
    catch (AssessmentWorkspaceConflictException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status409Conflict);
    }
    catch (ArgumentException exception)
    {
        return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.MapPost("/api/development/role", (
    DevelopmentRoleChange change,
    HttpContext context,
    IDevelopmentRoleService developmentRoles) =>
{
    if (!developmentRoles.IsDeveloper(context.User))
    {
        return Results.Forbid();
    }

    if (!string.Equals(
        context.Request.Headers["X-FVSD-Development-Request"],
        "role-switcher",
        StringComparison.Ordinal))
    {
        return Results.BadRequest(new { error = "The role change must originate from the FVSD Nexus role switcher." });
    }

    var normalizedRole = DevelopmentRoleNames.Normalize(change.Role);
    if (normalizedRole is null || !developmentRoles.TrySetRole(context, normalizedRole))
    {
        return Results.BadRequest(new { error = "The selected development role is not supported." });
    }

    return Results.Ok(new
    {
        activeDevelopmentRole = normalizedRole,
        rlsIdentity = context.User.Identity?.Name ?? "Signed-in FVSD user",
        rlsEvaluation = "Fabric evaluates the signed-in Entra identity"
    });
});

app.MapPost("/api/development/user", (
    DevelopmentUserChange change,
    HttpContext context,
    IDevelopmentRoleService developmentRoles) =>
{
    if (!developmentRoles.IsDeveloper(context.User))
    {
        return Results.Forbid();
    }

    if (!string.Equals(
        context.Request.Headers["X-FVSD-Development-Request"],
        "user-switcher",
        StringComparison.Ordinal))
    {
        return Results.BadRequest(new { error = "The user change must originate from the FVSD Nexus development controls." });
    }

    if (!developmentRoles.TrySetUserEmail(context, change.Email))
    {
        return Results.BadRequest(new { error = "Enter a valid user email address." });
    }

    return Results.Ok(new { activeDevelopmentUserEmail = change.Email.Trim().ToLowerInvariant() });
});

app.MapDelete("/api/development/user", (
    HttpContext context,
    IDevelopmentRoleService developmentRoles) =>
{
    if (!developmentRoles.IsDeveloper(context.User))
    {
        return Results.Forbid();
    }

    if (!string.Equals(
        context.Request.Headers["X-FVSD-Development-Request"],
        "user-switcher",
        StringComparison.Ordinal))
    {
        return Results.BadRequest(new { error = "The user change must originate from the FVSD Nexus development controls." });
    }

    return developmentRoles.TryClearSimulation(context)
        ? Results.NoContent()
        : Results.Forbid();
});

app.MapGet("/api/development/user-context", async (
    HttpContext context,
    IDevelopmentRoleService developmentRoles,
    IDataverseAccessContextClient dataverse,
    CancellationToken cancellationToken) =>
{
    var developmentContext = developmentRoles.GetContext(context);
    if (!developmentContext.IsDeveloper)
    {
        return Results.Forbid();
    }

    if (string.IsNullOrWhiteSpace(developmentContext.ActiveUserEmail))
    {
        return Results.BadRequest(new { error = "No development user preview is active." });
    }

    var accessContext = await dataverse.GetAccessContextAsync(
        developmentContext.ActiveUserEmail,
        null,
        cancellationToken);
    return Results.Ok(accessContext);
});

app.MapGet("/api/semantic-model/status", async (
    IPowerBiSemanticModelClient semanticModel,
    CancellationToken cancellationToken) =>
{
    var status = await semanticModel.CheckConnectionAsync(cancellationToken);
    return Results.Ok(status);
});

app.MapGet("/api/copilot/access", async (
    HttpContext context,
    bool? refresh,
    ICopilotAccessClient copilotAccess,
    CancellationToken cancellationToken) =>
{
    var status = await copilotAccess.GetStatusAsync(
        GetUserEmail(context.User),
        refresh == true,
        cancellationToken);
    context.Response.Headers.CacheControl = "no-store";
    return Results.Ok(status);
});

app.MapPost("/api/copilot/chat", async (
    HttpContext context,
    FoundryCopilotChatRequest request,
    IFoundryCopilotClient copilot,
    ICopilotAccessClient copilotAccess,
    IWorkIqHandoffStore handoffs,
    IOptions<FoundryCopilotOptions> options,
    IDevelopmentRoleService developmentRoles,
    IDataverseAccessContextClient accessContextClient,
    IDataverseAssessmentWorkspaceClient assessments,
    SchoolYearSessionContext schoolYears,
    CancellationToken cancellationToken) =>
{
    if (!options.Value.Enabled)
    {
        return Results.Problem(
            title: "The Nexus assistant is not enabled.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    if (string.IsNullOrWhiteSpace(request.Prompt) || request.Prompt.Length > 4000)
    {
        return Results.BadRequest(new { error = "Enter a Copilot prompt between 1 and 4,000 characters." });
    }

    if (request.AssessmentPeriod is < 1 or > 3)
    {
        return Results.BadRequest(new { error = "The selected Assessment Period is not supported." });
    }

    var developmentContext = developmentRoles.GetContext(context);
    var accessContext = await GetDataverseAccessContextAsync(
        context,
        accessContextClient,
        cancellationToken);
    if (accessContext is null
        || !accessContext.RoleRecordFound
        || !accessContext.PocEnabled
        || string.Equals(accessContext.EffectiveRole, "No Access", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Forbid();
    }

    try
    {
        var dashboard = await assessments.GetStudentScreenersDashboardAsync(
            accessContext,
            developmentContext.ActiveRole,
            developmentContext.IsDeveloper,
            request.SchoolId,
            request.SectionGroup,
            request.CourseNumber,
            request.TeacherId,
            request.AssessmentPeriod,
            schoolYears.GetCurrentSchoolYear(context.User),
            request.AssessmentType,
            cancellationToken);
        var selectedPeriod = dashboard.Periods.FirstOrDefault(item => item.Period == request.AssessmentPeriod)
            ?? throw new ArgumentException("The selected Assessment Period is not available.");
        if (!dashboard.TestingRequirementsConfigured)
            throw new ArgumentException(dashboard.RequirementMessage ?? "Select an assessment with configured testing requirements.");
        if (!string.Equals(dashboard.AssessmentType, request.AssessmentType, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The selected assessment is not available for these sections. Refresh Student Screeners and try again.");

        const int accountabilityLimit = 50;
        const int missingStudentLimit = 100;
        var accountability = dashboard.Accountability
            .Take(accountabilityLimit)
            .Select(item => new FoundryCopilotAccountabilityContext(
                item.Label,
                item.Expected,
                item.Completed,
                item.Missing,
                item.CompletionRate))
            .ToArray();
        var missingStudents = selectedPeriod.Missing
            .Take(missingStudentLimit)
            .Select(student => new FoundryCopilotMissingStudentContext(
                request.ObfuscateStudentData
                    ? student.ObfuscatedName ?? student.Name
                    : student.Name,
                request.ObfuscateStudentData
                    ? student.ObfuscatedAsn ?? student.Asn
                    : student.Asn,
                student.Grade))
            .ToArray();
        var school = request.SchoolId is Guid selectedSchoolId
            ? dashboard.Schools.FirstOrDefault(item => item.Id == selectedSchoolId)?.Name
            : null;
        var completionRate = selectedPeriod.Expected == 0
            ? 0
            : (int)Math.Round(selectedPeriod.Completed * 100d / selectedPeriod.Expected);
        // Copilot entitlement and delegated execution always belong to the real signed-in
        // identity. A development preview user may only change the governed Nexus data scope.
        var userEmail = GetUserEmail(context.User);
        var prompt = new FoundryCopilotPrompt(
            request.Prompt,
            request.ConversationId,
            dashboard.Role,
            userEmail,
            dashboard.ScopeLabel,
            school,
            dashboard.AssessmentType,
            selectedPeriod.WindowStatus == "upcoming" ? $"{selectedPeriod.Label} (testing window not started)" : selectedPeriod.Label,
            selectedPeriod.Expected,
            selectedPeriod.Completed,
            selectedPeriod.WindowStatus == "upcoming" ? 0 : Math.Max(0, selectedPeriod.Expected - selectedPeriod.Completed),
            completionRate,
            accountability,
            missingStudents,
            Math.Max(0, dashboard.Accountability.Count - accountability.Length),
            Math.Max(0, selectedPeriod.Missing.Count - missingStudents.Length));

        if (IsWorkIqActionRequest(request.Prompt))
        {
            if (string.IsNullOrWhiteSpace(userEmail))
            {
                return Results.Forbid();
            }

            var entitlement = await copilotAccess.GetStatusAsync(userEmail, false, cancellationToken);
            if (!string.Equals(entitlement.LicenseCheckStatus, "Connected", StringComparison.OrdinalIgnoreCase))
            {
                return Results.Ok(new FoundryCopilotReply(
                    "Nexus could not confirm your Microsoft 365 Copilot entitlement at sign-in. Copilot Chat remains available, but Work IQ actions are disabled until the access check succeeds.",
                    request.ConversationId ?? Guid.NewGuid().ToString("N"),
                    null,
                    HandoffStatus: "UnableToConfirm",
                    HandoffTitle: "Work IQ access not confirmed",
                    HandoffMessage: entitlement.Message));
            }

            if (!entitlement.HasMicrosoft365Copilot)
            {
                return Results.Ok(new FoundryCopilotReply(
                    "This action requires a Microsoft 365 Copilot licence for your signed-in account. Copilot Chat remains available for questions and summaries.",
                    request.ConversationId ?? Guid.NewGuid().ToString("N"),
                    null,
                    HandoffStatus: "NotLicensed",
                    HandoffTitle: "Work IQ action unavailable",
                    HandoffMessage: entitlement.Message));
            }

            if (!entitlement.WorkIqAvailable)
            {
                return Results.Ok(new FoundryCopilotReply(
                    "Your Microsoft 365 Copilot licence is active, but Work IQ actions require an assigned Work-Based Billing policy.",
                    request.ConversationId ?? Guid.NewGuid().ToString("N"),
                    null,
                    HandoffStatus: "WorkBasedBillingPolicyRequired",
                    HandoffTitle: "Work-Based Billing policy required",
                    HandoffMessage: entitlement.Message));
            }

            var review = await copilot.SendAsync(prompt, cancellationToken);
            var proposal = handoffs.Create(userEmail, prompt, BuildWorkIqTitle(request.Prompt));
            return Results.Ok(review with
            {
                HandoffId = proposal.Id,
                HandoffStatus = "RequiresConfirmation",
                HandoffTitle = proposal.Title,
                HandoffMessage = "Everything is ready. Review the proposed Work IQ action, then confirm it to run using your signed-in Microsoft 365 account.",
                HandoffExpiresAtUtc = proposal.ExpiresAtUtc
            });
        }

        var reply = await copilot.SendAsync(prompt, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(reply);
    }
    catch (AssessmentWorkspaceAccessException)
    {
        return Results.Forbid();
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
    catch (AuthenticationFailedException exception)
    {
        app.Logger.LogWarning(exception, "Managed Foundry authentication failed for the Nexus assistant.");
        return Results.Problem(
            title: "The Nexus assistant could not authenticate to Microsoft Foundry.",
            detail: "Verify the local Azure sign-in or the App Service managed identity assignment.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (Exception exception) when (exception is HttpRequestException or JsonException)
    {
        app.Logger.LogWarning(exception, "The managed Foundry agent request failed.");
        return Results.Problem(
            title: "The Nexus assistant could not complete the request.",
            detail: "The managed Foundry service did not return a usable response.",
            statusCode: StatusCodes.Status502BadGateway);
    }
});

app.MapPost("/api/copilot/handoff/{handoffId:guid}/confirm", async (
    HttpContext context,
    Guid handoffId,
    IWorkIqHandoffStore handoffs,
    ICopilotAccessClient copilotAccess,
    IFoundryCopilotClient copilot,
    IOptions<FoundryCopilotOptions> options,
    ITokenAcquisition tokenAcquisition,
    CancellationToken cancellationToken) =>
{
    var userEmail = GetUserEmail(context.User);
    if (string.IsNullOrWhiteSpace(userEmail)
        || !handoffs.TryGet(handoffId, userEmail, out var pending)
        || pending is null)
    {
        return Results.NotFound(new { error = "This Work IQ handoff is unavailable or has expired." });
    }

    // Use the signed-in entitlement established by the opening access gate. The
    // short-lived server cache prevents every Work IQ action from repeating Graph.
    var entitlement = await copilotAccess.GetStatusAsync(userEmail, false, cancellationToken);
    if (!string.Equals(entitlement.LicenseCheckStatus, "Connected", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Json(new { error = "Microsoft 365 Copilot entitlement could not be confirmed at sign-in." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    if (!entitlement.HasMicrosoft365Copilot)
    {
        return Results.Json(new { error = "A Microsoft 365 Copilot licence is required to run this Work IQ action." }, statusCode: StatusCodes.Status403Forbidden);
    }

    if (!entitlement.WorkIqAvailable)
    {
        return Results.Json(new { error = "The Work-Based Billing policy is not assigned to your signed-in account." }, statusCode: StatusCodes.Status403Forbidden);
    }

    var delegatedToken = await tokenAcquisition.GetAccessTokenForUserAsync([options.Value.Scope]);
    if (!handoffs.TryTake(handoffId, userEmail, out var proposal) || proposal is null)
    {
        return Results.NotFound(new { error = "This Work IQ handoff is unavailable or has expired." });
    }

    var reply = await copilot.SendDelegatedAsync(
        proposal.Prompt with { ConversationId = null, AllowWorkIqExecution = true },
        delegatedToken,
        cancellationToken);
    // Never report completion from the agent's prose alone; require tool evidence.
    var completed = reply.Outcome?.HasCompletedToolEvidence == true;
    return Results.Ok(reply with
    {
        HandoffId = handoffId,
        HandoffStatus = completed ? "Completed" : "NotConfirmed",
        HandoffTitle = proposal.Title,
        HandoffMessage = completed
            ? "The confirmed Work IQ action was run as your signed-in identity."
            : "The assistant finished without evidence that the Microsoft 365 action was carried out. Check Outlook before trying again."
    });
});

app.MapPost("/api/copilot/handoff/{handoffId:guid}/cancel", (
    HttpContext context,
    Guid handoffId,
    IWorkIqHandoffStore handoffs) =>
{
    var userEmail = GetUserEmail(context.User);
    if (string.IsNullOrWhiteSpace(userEmail)
        || !handoffs.TryTake(handoffId, userEmail, out var proposal)
        || proposal is null)
    {
        return Results.NotFound(new { error = "This Work IQ handoff is unavailable or has expired." });
    }

    return Results.Ok(new
    {
        handoffId,
        handoffStatus = "Cancelled",
        handoffTitle = proposal.Title,
        message = "The Work IQ action was cancelled. No action was run."
    });
});

app.MapGet("/api/filters", async (
    IPowerBiSemanticModelClient semanticModel,
    CancellationToken cancellationToken) =>
{
    var options = await semanticModel.GetFilterOptionsAsync(cancellationToken);
    return Results.Ok(options);
});

app.MapGet("/api/executive/domains", () => Results.Ok(ExecutiveDashboardDomains.All));

app.MapGet("/api/executive/terms", async (
    IPowerBiSemanticModelClient semanticModel,
    CancellationToken cancellationToken) =>
{
    var terms = await semanticModel.GetTermDefinitionsAsync(cancellationToken);
    return Results.Ok(terms);
});

app.MapGet("/api/executive/overview", async (
    HttpRequest request,
    IPowerBiSemanticModelClient semanticModel,
    CancellationToken cancellationToken) =>
{
    if (!ExecutiveDashboardDomains.TryGet(request.Query["domain"].FirstOrDefault(), out var domain))
    {
        return Results.BadRequest(new { error = "The selected Executive Dashboard domain is not supported." });
    }

    try
    {
        var rows = await semanticModel.GetExecutiveOverviewAsync(
            domain,
            GetExecutiveDashboardFilters(request),
            cancellationToken);
        return Results.Ok(rows);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapGet("/api/executive/school-comparison", async (
    HttpRequest request,
    IPowerBiSemanticModelClient semanticModel,
    CancellationToken cancellationToken) =>
{
    if (!ExecutiveDashboardDomains.TryGet(request.Query["domain"].FirstOrDefault(), out var domain))
    {
        return Results.BadRequest(new { error = "The selected Executive Dashboard domain is not supported." });
    }

    if (!ExecutiveDashboardDomains.TryGetInstrument(
        domain,
        request.Query["assessmentGroup"].FirstOrDefault(),
        out var instrument))
    {
        return Results.BadRequest(new { error = "The selected Assessment Group is not available for this domain." });
    }

    try
    {
        var rows = await semanticModel.GetExecutiveSchoolComparisonAsync(
            instrument,
            GetExecutiveDashboardFilters(request),
            cancellationToken);
        return Results.Ok(rows);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapGet("/api/schools/comparison", async (
    HttpRequest request,
    IPowerBiSemanticModelClient semanticModel,
    CancellationToken cancellationToken) =>
{
    try
    {
        var filters = new SchoolComparisonFilters(
            GetQueryValues(request, "school"),
            GetQueryValues(request, "schoolYear"),
            GetQueryValues(request, "assessmentGroup"),
            GetQueryValues(request, "curriculum"),
            GetQueryValues(request, "grade"),
            GetQueryValues(request, "period"));
        var rows = await semanticModel.GetSchoolComparisonAsync(filters, cancellationToken);
        return Results.Ok(rows);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

app.MapFallback("/api/{**path}", () => Results.Problem(
    title: "The requested API endpoint is not available in this running version.",
    statusCode: StatusCodes.Status404NotFound)).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();

static bool IsWorkIqActionRequest(string prompt)
{
    var value = prompt.ToLowerInvariant();
    string[] actionWords = ["create", "add", "send", "schedule", "assign", "update", "delete", "cancel", "post", "publish", "submit"];
    string[] workTargets = ["task", "planner", "email", "message", "meeting", "calendar", "event", "document", "file", "team", "channel", "approval", "reminder"];
    return actionWords.Any(value.Contains) && workTargets.Any(value.Contains);
}

static string BuildWorkIqTitle(string prompt)
{
    var title = string.Join(' ', prompt.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    return title.Length <= 120 ? title : $"{title[..117]}...";
}

static string[] GetQueryValues(HttpRequest request, string name) =>
    request.Query[name]
        .Where(value => !string.IsNullOrWhiteSpace(value))
        .Select(value => value!)
        .ToArray();

static ExecutiveDashboardFilters GetExecutiveDashboardFilters(HttpRequest request) => new(
    GetQueryValues(request, "school"),
    GetQueryValues(request, "schoolYear"),
    GetQueryValues(request, "grade"),
    GetQueryValues(request, "period"));

static int? GetCurrentAssessmentPeriod(TimeProvider timeProvider)
{
    TimeZoneInfo mountainTime;
    try
    {
        mountainTime = TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton");
    }
    catch (TimeZoneNotFoundException)
    {
        mountainTime = TimeZoneInfo.FindSystemTimeZoneById("Mountain Standard Time");
    }

    var localDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), mountainTime).DateTime);
    return DataverseAssessmentWorkspaceClient.GetAssessmentPeriod(localDate);
}

static string GetDisplayName(ClaimsPrincipal user)
{
    var displayName = user.FindFirst("name")?.Value
        ?? user.FindFirst(ClaimTypes.Name)?.Value;
    if (!string.IsNullOrWhiteSpace(displayName)
        && !displayName.Contains('@', StringComparison.Ordinal))
    {
        return displayName;
    }

    var givenName = user.FindFirst("given_name")?.Value;
    var familyName = user.FindFirst("family_name")?.Value;
    var combinedName = string.Join(
        ' ',
        new[] { givenName, familyName }.Where(value => !string.IsNullOrWhiteSpace(value)));

    return !string.IsNullOrWhiteSpace(combinedName)
        ? combinedName
        : displayName ?? user.Identity?.Name ?? "FVSD user";
}

static string? GetUserEmail(ClaimsPrincipal user) =>
    user.FindFirst("preferred_username")?.Value
    ?? user.FindFirst("email")?.Value
    ?? user.FindFirst(ClaimTypes.Email)?.Value;

static Guid? GetEntraObjectId(ClaimsPrincipal user) =>
    Guid.TryParse(user.FindFirst("oid")?.Value, out var objectId)
        ? objectId
        : null;

static async Task<DataverseAccessContext?> GetDataverseAccessContextAsync(
    HttpContext context,
    IDataverseAccessContextClient accessContextClient,
    CancellationToken cancellationToken)
{
    var developmentContext = context.RequestServices
        .GetRequiredService<IDevelopmentRoleService>()
        .GetContext(context);
    var email = developmentContext.ActiveUserEmail ?? GetUserEmail(context.User);
    if (string.IsNullOrWhiteSpace(email))
    {
        return null;
    }

    var accessContext = await accessContextClient.GetAccessContextAsync(
        email,
        developmentContext.ActiveUserEmail is null ? GetEntraObjectId(context.User) : null,
        cancellationToken);

    return developmentContext.ActiveUserEmail is not null && accessContext.RoleRecordFound
        ? accessContext with { PocEnabled = true }
        : accessContext;
}

static async Task<(
    StudentPlanWritingSnapshotCommand Command,
    StudentPlanWritingSnapshotUpload? File,
    StudentPlanWritingSnapshotUpload? Image)> ReadWritingSnapshotFormAsync(
        HttpRequest request,
        string? eTag,
        CancellationToken cancellationToken)
{
    if (!request.HasFormContentType)
    {
        throw new ArgumentException("Writing Snapshot details must be submitted as form data.");
    }

    var form = await request.ReadFormAsync(cancellationToken);
    if (!DateOnly.TryParseExact(
        form["commentDate"].FirstOrDefault(),
        "yyyy-MM-dd",
        System.Globalization.CultureInfo.InvariantCulture,
        System.Globalization.DateTimeStyles.None,
        out var commentDate))
    {
        throw new ArgumentException("Enter a valid Date of Comment.");
    }

    var description = form["evidenceOfDevelopment"].FirstOrDefault() ?? string.Empty;
    var includeInExport = bool.TryParse(
        form["includeInExport"].FirstOrDefault(), out var include) && include;
    var file = await ReadWritingSnapshotUploadAsync(
        form.Files.GetFile("writingSampleFile"), 20 * 1024 * 1024, cancellationToken);
    var image = await ReadWritingSnapshotUploadAsync(
        form.Files.GetFile("writingSampleImage"), 8 * 1024 * 1024, cancellationToken);
    return (
        new StudentPlanWritingSnapshotCommand(commentDate, description, includeInExport, eTag),
        file,
        image);
}

static async Task<StudentPlanWritingSnapshotUpload?> ReadWritingSnapshotUploadAsync(
    IFormFile? file,
    long maximumBytes,
    CancellationToken cancellationToken)
{
    if (file is null)
    {
        return null;
    }
    if (file.Length <= 0 || file.Length > maximumBytes)
    {
        throw new ArgumentException(
            $"{file.FileName} must be larger than zero and no more than {maximumBytes / 1024 / 1024} MB.");
    }

    await using var stream = new MemoryStream((int)file.Length);
    await file.CopyToAsync(stream, cancellationToken);
    return new StudentPlanWritingSnapshotUpload(
        Path.GetFileName(file.FileName),
        string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
        stream.ToArray());
}

public partial class Program;
