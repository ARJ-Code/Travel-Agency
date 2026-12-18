using System.Text.Json;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Audit;
using TravelAgency.Logic.Core;

namespace TravelAgency.Logic.Audit;

public class AuditLog : IAuditLog
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly TravelAgencyContext _context;

    public AuditLog(TravelAgencyContext context)
    {
        _context = context;
    }

    public void Record(UserBasic user, string action, string targetType, Guid targetId, Guid? agencyId = null,
        object? before = null, object? after = null)
    {
        _context.AuditEntries.Add(new AuditEntry(user.Id, user.Role, action, targetType, targetId)
        {
            AgencyId = agencyId,
            Data = before is null && after is null ? null : JsonSerializer.Serialize(new { before, after }, Json)
        });
    }

    // the properties of the first that differ from the second, camelCase (the before or after of an edit)
    public static Dictionary<string, object?> Changes(object first, object second) =>
        first.GetType().GetProperties()
            .Where(p => !Equals(p.GetValue(first), p.GetValue(second)))
            .ToDictionary(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name), p => p.GetValue(first));
}
