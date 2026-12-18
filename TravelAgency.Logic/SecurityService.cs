using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using TravelAgency.Core;

namespace TravelAgency.Logic;

public static class MyClaims
{
    public const string Id = "id";
    public const string Name = "name";

    public const string Role = "role";

    // the SessionVersion of the user when the token was issued
    public const string SessionVersion = "sv";
}

public class SecurityService
{
    private readonly IConfiguration _configuration;

    public SecurityService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public string JwtAuth(Guid id, string name, string role, int sessionVersion = 0)
    {
        var claims = new[]
        {
            new Claim(MyClaims.Id, id.ToString()),
            new Claim(MyClaims.Name, name),
            new Claim(MyClaims.Role, role),
            new Claim(MyClaims.SessionVersion, sessionVersion.ToString(), ClaimValueTypes.Integer32)
        };

        var expires = DateTime.UtcNow.AddHours(2);

        return Jwt(expires, claims);
    }
    
    private string Jwt(DateTime expires, IEnumerable<Claim> claims)
    {
        var issuer = _configuration["Jwt:Issuer"];
        var audience = _configuration["Jwt:Audience"];
        var key = Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!);
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expires,
            Issuer = issuer,
            Audience = audience,
            SigningCredentials =
                new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha512Signature)
        };
        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);
        var jwtToken = tokenHandler.WriteToken(token);

        return jwtToken;
    }

    public static UserBasic? User(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true) return null;

        var id = principal.FindFirstValue(MyClaims.Id);
        var name = principal.FindFirstValue(MyClaims.Name);
        var role = principal.FindFirstValue(MyClaims.Role);

        if (!Guid.TryParse(id, out var userId) || name is null || role is null) return null;

        return new UserBasic(userId, name, role);
    }

    // the session version of the token (0 for the tokens issued before it existed)
    public static int SessionVersion(ClaimsPrincipal principal) =>
        int.TryParse(principal.FindFirstValue(MyClaims.SessionVersion), out var version) ? version : 0;

    // the admin of the app is configured (Admin:User, Admin:Password), it is not in the database
    public static readonly Guid AdminId = new("00000000-0000-0000-0000-000000000001");

    public static bool SameSecret(string expected, string actual) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(actual));

    public (string user, string password) AdminCredentials()
    {
        var user = _configuration["Admin:User"];
        var password = _configuration["Admin:Password"];

        return (user!, password!);
    }
    
    public static string EncryptPassword(string password)
    {
        var sal = new byte[16];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(sal);
        }

        var hash = Rfc2898DeriveBytes.Pbkdf2(password, sal, 10000, HashAlgorithmName.SHA256, 20);

        var hashBytes = new byte[36];
        Array.Copy(sal, 0, hashBytes, 0, 16);
        Array.Copy(hash, 0, hashBytes, 16, 20);

        return Convert.ToBase64String(hashBytes);
    }

    public static bool CheckPassword(string password, string current)
    {
        var hashBytes = Convert.FromBase64String(password);

        var sal = new byte[16];
        Array.Copy(hashBytes, 0, sal, 0, 16);
        var hash = new byte[20];
        Array.Copy(hashBytes, 16, hash, 0, 20);

        var hashPass = Rfc2898DeriveBytes.Pbkdf2(current, sal, 10000, HashAlgorithmName.SHA256, 20);

        return CryptographicOperations.FixedTimeEquals(hash, hashPass);
    }

    public static string RandomPassword()
    {
        var alphabet = new List<string>(26 * 2 + 10);

        for (var i = 0; i < 25; i++)
        {
            alphabet.Add(((char)('A' + i)).ToString());
            alphabet.Add(((char)('a' + i)).ToString());
        }

        for (var i = 0; i < 10; i++) alphabet.Add(i.ToString());

        var result = "";
        var rnd = new Random();

        for (var i = 0; i < 8; i++) result += alphabet[rnd.Next(alphabet.Count)];

        return result;
    }
}