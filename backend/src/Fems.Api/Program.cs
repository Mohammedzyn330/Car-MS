using Fems.Api.ErrorHandling;
using Fems.Api.Services;
using Fems.Application.Common;
using Fems.Infrastructure.Logging;
using Fems.Infrastructure.Persistence;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFemsLogging(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddFemsDatabase(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.Configure<ProblemDetailsOptions>(options => options.CustomizeProblemDetails = SupportReference.AddTo);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddControllers();

var app = builder.Build();

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // Shows the error handling in a demo. Never mapped outside development.
    app.MapGet("/api/dev/error", IResult () =>
        throw new InvalidOperationException("Demo failure. Server=demo;Password=not-a-real-secret;Database=demo"));
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.MapControllers();

app.Run();

/// <summary>Visible to the integration tests.</summary>
public partial class Program;
