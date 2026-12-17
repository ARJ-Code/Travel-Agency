using System.Text.Json;
using Microsoft.AspNetCore.OutputCaching;
using TravelAgency.Api.Controllers;
using TravelAgency.Api;
using TravelAgency.Api.Core;
using TravelAgency.Api.Infrastructure;
using FluentValidation;
using Scalar.AspNetCore;
using TravelAgency.Core;
using TravelAgency.Logic.Validation;

var builder = WebApplication.CreateBuilder(args);

// appsettings.json, appsettings.{Environment}.json, user secrets (Development)
// and environment variables (Jwt__Key, ConnectionStrings__DefaultConnection...)
var configuration = builder.Configuration;

// structured logs: readable in development, one JSON object per line elsewhere (for a log collector)
if (!builder.Environment.IsDevelopment())
    builder.Logging.AddJsonConsole();

// Add services to the container.
builder.Services.AddControllers(options =>
    {
        options.Filters.Add<AgencyApprovalFilter>();
        options.Filters.Add<ValidationFilter>();
    })
    // the responses with $select or $expand are dictionaries: camelCase keys, like every other response
    .AddJsonOptions(options => options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase);
builder.Services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>();
// the validation messages in the language of the request: the built-in ones of FluentValidation follow
// CurrentUICulture, and the names of the fields come from the resources of the messages
ValidatorOptions.Global.DisplayNameResolver = (_, member, _) => member is null ? null : Messages.Field(member.Name);
builder.Services.AddLocalization();
builder.Services.AddOutputCache();
builder.Services.AddDataBase(configuration);
builder.Services.AddAllServices(configuration);
builder.Services.AddMyAuthentication(configuration);
builder.Services.ConfigureOdata();
builder.Services.ConfigurePolicies();
// the titles of the errors in the language of the request (the messages go in detail)
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Title = Messages.Title(context.ProblemDetails.Status) ?? context.ProblemDetails.Title);
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
builder.Services.AddAuthRateLimiting(configuration);
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
    .AllowAnyMethod()
    .AllowAnyHeader()
    .WithExposedHeaders(TravelAgencyController.TotalCountHeader, "Content-Disposition")));

var app = builder.Build();

// English (by default) or Spanish, from ?culture=, the cookie of ASP.NET Core or Accept-Language; first,
// so that the errors of the middlewares below are also in that language
app.UseRequestLocalization(options => options
    .SetDefaultCulture("en")
    .AddSupportedCultures("en", "es")
    .AddSupportedUICultures("en", "es"));

// errors as ProblemDetails: unhandled exceptions (500, without internal details) and empty error
// responses such as the 401 and 403 of the authorization middleware
app.UseExceptionHandler();
app.UseStatusCodePages();

// only the origins of Cors:Origins (the client)
app.UseCors();

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.UseRateLimiter();

app.UseOutputCache();
// Changes to prices, inventory, services, agency status and reactions all affect public search.
app.Use(async (context, next) =>
{
    await next();
    if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) &&
        !HttpMethods.IsOptions(context.Request.Method) && context.Response.StatusCode is >= 200 and < 300)
        await context.RequestServices.GetRequiredService<IOutputCacheStore>()
            .EvictByTagAsync(SearchController.CacheTag, CancellationToken.None);
});

app.MapControllers();

// the OpenAPI document (/openapi/v1.json), its reference (/scalar) and the health of the API
app.MapOpenApi();
app.MapScalarApiReference(options => options.WithTitle("Travel Agency API"));
app.MapHealthChecks("/health");

app.Run();

// the entry point of the integration tests (WebApplicationFactory<Program>)
public partial class Program;
