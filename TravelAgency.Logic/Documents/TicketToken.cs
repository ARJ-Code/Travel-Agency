using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace TravelAgency.Logic.Documents;

// The opaque token of the QR of a ticket: the id of the reserve signed with a key of the API (derived from
// Jwt:Key), so a ticket cannot be forged or changed. "t1.{id}.{signature}" in base64url.
public class TicketToken
{
    private const string Prefix = "t1";
    private readonly byte[] _key;

    public TicketToken(IConfiguration configuration)
    {
        _key = SHA256.HashData(Encoding.UTF8.GetBytes("tickets:" + configuration["Jwt:Key"]));
    }

    public string Create(Guid reserveId)
    {
        var id = reserveId.ToString("N");
        return $"{Prefix}.{id}.{Sign(id)}";
    }

    // the reserve of a valid token, or null for a forged or changed one
    public Guid? Read(string? token)
    {
        var parts = token?.Trim().Split('.');
        if (parts is not { Length: 3 } || parts[0] != Prefix || !Guid.TryParseExact(parts[1], "N", out var id))
            return null;

        var expected = Encoding.ASCII.GetBytes(Sign(parts[1]));
        return CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(parts[2])) ? id : null;
    }

    private string Sign(string id) =>
        Convert.ToBase64String(HMACSHA256.HashData(_key, Encoding.ASCII.GetBytes($"{Prefix}.{id}")))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
