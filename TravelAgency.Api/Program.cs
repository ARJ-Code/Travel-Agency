using TravelAgency.Api;
using TravelAgency.Api.Core;

var builder = WebApplication.CreateBuilder(args);

// appsettings.json, appsettings.{Environment}.json, user secrets (Development)
// and environment variables (Jwt__Key, ConnectionStrings__DefaultConnection...)
var configuration = builder.Configuration;

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddDataBase(configuration);
builder.Services.AddAllServices();
builder.Services.AddMyAuthentication(configuration);
builder.Services.ConfigureOdata();
builder.Services.ConfigurePolicies();
builder.Services.AddProblemDetails();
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

app.MapControllers();

app.Run();

// the entry point of the integration tests (WebApplicationFactory<Program>)
public partial class Program;
