using Travel_Agency_Api;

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

var app = builder.Build();

app.UseCors(b => b
    .AllowAnyOrigin()
    .AllowAnyMethod()
    .AllowAnyHeader());

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// the entry point of the integration tests (WebApplicationFactory<Program>)
public partial class Program;
