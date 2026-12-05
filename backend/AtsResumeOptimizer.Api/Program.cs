using AtsResumeOptimizer.Api.Agents;
using AtsResumeOptimizer.Api.Config;
using AtsResumeOptimizer.Api.Models;
using AtsResumeOptimizer.Api.Rag;
using AtsResumeOptimizer.Api.Tools;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

builder.Services.AddSingleton<SpecLoader>();
builder.Services.AddSingleton<RedisStackClient>();
builder.Services.AddSingleton<SecurityGuard>();
builder.Services.AddSingleton<DocumentParser>();
builder.Services.AddSingleton<DocxValidator>();
builder.Services.AddSingleton<HybridRagRetriever>();
builder.Services.AddSingleton<JobAggregator>();
builder.Services.AddSingleton<RagMatcherAgent>();
builder.Services.AddSingleton<TempVaultStore>();
builder.Services.AddSingleton<OrchestratorAgent>();

var app = builder.Build();
app.UseCors();

app.MapGet("/health", (RedisStackClient redis) => Results.Ok(new
{
    status = "ok",
    service = "ats-resume-optimizer-dotnet8",
    redis_connected = redis.IsAvailable()
}));

app.MapPost("/api/v1/optimize", async (OptimizeBatchRequest req, OrchestratorAgent orchestrator) =>
{
    try
    {
        var summary = await orchestrator.ExecuteBatch1NAsync(req);
        return Results.Ok(summary);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { detail = ex.Message });
    }
});

app.MapGet("/api/v1/sessions/{sessionId}/artifacts/{jobId}", (string sessionId, string jobId, bool? download, TempVaultStore vault) =>
{
    var record = vault.GetArtifact(sessionId, jobId);
    if (record is null)
        return Results.NotFound(new { detail = "Artefato não encontrado ou expirado (TTL LGPD)." });

    if (download == true)
    {
        if (!File.Exists(record.DocxPath))
            return Results.NotFound(new { detail = "Arquivo DOCX indisponível no disco." });

        return Results.File(
            record.DocxPath,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            Path.GetFileName(record.DocxPath));
    }

    return Results.Ok(record);
});

app.Run();
