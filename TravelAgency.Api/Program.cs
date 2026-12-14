using System.Text.Json;
using TravelAgency.Api;
using TravelAgency.Api.Core;
using TravelAgency.Api.Infrastructure;
using FluentValidation;
using Scalar.AspNetCore;
using TravelAgency.Logic.Validation;

var builder = WebApplication.CreateBuilder(args);

// appsettings.json, appsettings.{Environment}.json, user secrets (Development)
// and environment variables (Jwt__Key, ConnectionStrings__DefaultConnection...)
var configuration = builder.Configuration;

// structured logs: readable in development, one JSON object per line elsewhere (for a log collector)
if (!builder.Environment.IsDevelopment())
    builder.Logging.AddJsonConsole();

// Add services to the container.
builder.Services.AddControllers(options => options.Filters.Add<ValidationFilter>())
    // the responses with $select or $expand are dictionaries: camelCase keys, like every other response
    .AddJsonOptions(options => options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase);
builder.Services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>();
builder.Services.AddDataBase(configuration);
builder.Services.AddAllServices(configuration);
builder.Services.AddMyAuthentication(configuration);
builder.Services.ConfigureOdata();
builder.Services.ConfigurePolicies();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
builder.Services.AddAuthRateLimiting(configuration);
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
    .AllowAnyMethod()
    .AllowAnyHeader()
    .WithExposedHeaders(TravelAgencyController.TotalCountHeader)));

var app = builder.Build();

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

app.MapControllers();

// the OpenAPI document (/openapi/v1.json), its reference (/scalar) and the health of the API
app.MapOpenApi();
app.MapScalarApiReference(options => options.WithTitle("Travel Agency API"));
app.MapHealthChecks("/health");

app.Run();

// the entry point of the integration tests (WebApplicationFactory<Program>)
public partial class Program;
