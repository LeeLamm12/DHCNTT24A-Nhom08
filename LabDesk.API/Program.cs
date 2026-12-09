using LabDesk.Application;
using LabDesk.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.MapControllers();
app.Run();
app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));

public partial class Program { }