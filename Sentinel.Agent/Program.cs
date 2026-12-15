using Sentinel.Agent;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<SentinelOptions>(builder.Configuration.GetSection("Sentinel"));
builder.Services.AddSingleton<StatusCache>();

if (builder.Environment.IsDevelopment())
    builder.Services.AddSingleton<IUpdateChecker, FakeUpdateChecker>();
else
    builder.Services.AddSingleton<IUpdateChecker, AptUpdateChecker>();

builder.Services.AddHostedService<UpdateWorker>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/status", (StatusCache cache) => cache.Current);

app.Run();