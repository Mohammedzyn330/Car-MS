using System.Text.Json.Serialization;
using Fems.Api.Authentication;
using Fems.Api.Commands;
using Fems.Api.ErrorHandling;
using Fems.Api.Services;
using Fems.Application.Common;
using Fems.Infrastructure.Access;
using Fems.Infrastructure.Audit;
using Fems.Infrastructure.Approvals;
using Fems.Infrastructure.Expenses;
using Fems.Infrastructure.Files;
using Fems.Infrastructure.Logging;
using Fems.Infrastructure.Organization;
using Fems.Infrastructure.Persistence;
using Fems.Infrastructure.Settings;
using Fems.Infrastructure.Users;
using Fems.Infrastructure.Vehicles;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFemsLogging(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddFemsDatabase(builder.Configuration);
builder.Services.AddFemsUsers();
builder.Services.AddFemsAccess(builder.Configuration);
builder.Services.AddFemsOrganization();
builder.Services.AddFemsFiles();
builder.Services.AddFemsVehicles();
builder.Services.AddFemsApprovals();
builder.Services.AddFemsExpenses();
builder.Services.AddFemsSettings();
builder.Services.AddFemsAudit();
builder.Services.AddFemsAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddProblemDetails();
builder.Services.Configure<ProblemDetailsOptions>(options => options.CustomizeProblemDetails = SupportReference.AddTo);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

var app = builder.Build();

switch (args)
{
    case [CreateUserCommand.Name, var email]: return await CreateUserCommand.RunAsync(app.Services, email);
    case [ConfirmAccessCommand.Name, var email]: return await ConfirmAccessCommand.RunAsync(app.Services, email);
    case [MakeAdminCommand.Name, var email]: return await MakeAdminCommand.RunAsync(app.Services, email);
}

app.UseSerilogRequestLogging(options => options.Logger = app.Services.GetRequiredService<Serilog.ILogger>());
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // Shows the error handling in a demo. Never mapped outside development.
    app.MapGet("/api/dev/error", IResult () =>
        throw new InvalidOperationException("Demo failure. Server=demo;Password=not-a-real-secret;Database=demo"))
        .AllowAnonymous();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapFallback("{**path}", () => Results.NotFound()).RequireAuthorization();

app.Run();
return 0;

/// <summary>Visible to the integration tests.</summary>
public partial class Program;
