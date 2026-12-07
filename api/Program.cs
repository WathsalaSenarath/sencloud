using System.Text.Json.Serialization;
using k8s;
using Microsoft.EntityFrameworkCore;
using SenCloud.Api.Data;
using SenCloud.Api.Endpoints;
using SenCloud.Api.Services;
using SenCloud.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddDbContext<SenCloudDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("SenCloud")));

// Send enums as text in JSON ("Pending") instead of numbers (0)
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Kubernetes client: reads ~/.kube/config (the same file kubectl uses)
builder.Services.AddSingleton<IKubernetes>(_ =>
    new Kubernetes(KubernetesClientConfiguration.BuildDefaultConfig()));
builder.Services.AddScoped<KubernetesDeployer>();

// Building apps from Git: run commands, build images, queue and background worker
builder.Services.AddSingleton<CommandRunner>();
builder.Services.AddScoped<ImageBuilder>();
builder.Services.AddSingleton<BuildQueue>();
builder.Services.AddHostedService<BuildWorker>();
// Every error response uses the RFC 9110 ProblemDetails format, without stack traces
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<KubernetesExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapAppEndpoints();
app.MapDeploymentEndpoints();

app.Run();