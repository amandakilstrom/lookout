using Lookout.Desktop;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<LookoutOptions>(builder.Configuration.GetSection("Lookout"));
builder.Services.AddHttpClient("health", c => c.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddSingleton<INotifier, NotifySendNotifier>();
builder.Services.AddSingleton<StatusStore>();
builder.Services.AddHostedService<Worker>();

builder.Build().Run();