using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Users;
using TravelAgency.Logic.Auth;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Tourists;

public class TouristService : ITouristService
{
    private readonly TravelAgencyContext _context;

    private readonly SecurityService _securityService;

    private readonly AccountStatus _accountStatus;

    private readonly ILogger<TouristService> _logger;

    public TouristService(TravelAgencyContext context, SecurityService securityService, AccountStatus accountStatus,
        ILogger<TouristService> logger)
    {
        _context = context;
        _securityService = securityService;
        _accountStatus = accountStatus;
        _logger = logger;
    }

    public async Task<ApiResponse<TouristProfileResponse>> GetProfile(UserBasic user)
    {
        var tourist = await Tourist(user);
        if (tourist is null) return new Forbidden<TouristProfileResponse>(Messages.NoPermission);

        return new ApiResponse<TouristProfileResponse>(Profile(tourist));
    }

    // a new email needs the current password and ends the other sessions; the answer has a new token
    public async Task<ApiResponse<TouristProfileResponse>> UpdateProfile(TouristProfileRequest request,
        UserBasic user)
    {
        var tourist = await Tourist(user);
        if (tourist is null) return new Forbidden<TouristProfileResponse>(Messages.NoPermission);

        var newEmail = request.Email != tourist.Email;
        if (newEmail)
        {
            if (request.CurrentPassword is null ||
                !SecurityService.CheckPassword(tourist.Password, request.CurrentPassword))
                return new BadRequest<TouristProfileResponse>(Messages.IncorrectPassword);

            if (await _context.Users.AnyAsync(u => u.Email == request.Email))
                return new Conflict<TouristProfileResponse>(Messages.UserExists);
        }

        var identity = await Helpers.ChangeTouristIdentity(tourist, request.UserIdentity, _context);
        if (!identity.Ok) return identity.ConvertApiResponse<TouristProfileResponse>();

        tourist.Name = request.Name;
        tourist.Email = request.Email;
        if (newEmail) tourist.SessionVersion++;
        await _context.SaveChangesAsync();
        if (newEmail) _accountStatus.ForgetUser(tourist.Id);

        _logger.LogInformation("Tourist {UserId} edited their profile", tourist.Id);

        var profile = Profile(tourist);
        profile.Token = _securityService.JwtAuth(tourist.Id, tourist.Name, tourist.Role, tourist.SessionVersion);
        return new ApiResponse<TouristProfileResponse>(profile);
    }

    public async Task<ApiResponse<IdResponse>> CreateTraveler(UserIdentityRequest request, UserBasic user)
    {
        if (user.Role != Roles.Tourist) return new Forbidden<IdResponse>(Messages.NoPermission);

        if (await Saved(request, user, null)) return new Conflict<IdResponse>(Messages.TravelerExists);

        var traveler = new Traveler(user.Id, request.Name, request.IdentityDocument, request.NationalityCode);
        _context.Travelers.Add(traveler);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Traveler {TravelerId} saved by tourist {UserId}", traveler.Id, user.Id);

        return new ApiResponse<IdResponse>(new IdResponse { Id = traveler.Id });
    }

    public async Task<ApiResponse> UpdateTraveler(Guid id, UserIdentityRequest request, UserBasic user)
    {
        var traveler = await _context.Travelers.FirstOrDefaultAsync(t => t.Id == id && t.TouristId == user.Id);
        if (traveler is null) return new NotFound(Messages.TravelerNotFound);

        if (await Saved(request, user, id)) return new Conflict(Messages.TravelerExists);

        traveler.Name = request.Name;
        traveler.IdentityDocument = request.IdentityDocument;
        traveler.NationalityCode = request.NationalityCode;
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse> DeleteTraveler(Guid id, UserBasic user)
    {
        var traveler = await _context.Travelers.FirstOrDefaultAsync(t => t.Id == id && t.TouristId == user.Id);
        if (traveler is null) return new NotFound(Messages.TravelerNotFound);

        _context.Travelers.Remove(traveler);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    // the tourist of the user (null for the other roles), with their identity
    private Task<Tourist?> Tourist(UserBasic user) => user.Role != Roles.Tourist
        ? Task.FromResult<Tourist?>(null)
        : _context.Tourists.Include(t => t.UserIdentity).FirstOrDefaultAsync(t => t.Id == user.Id);

    // whether the tourist already saved another traveler with the same document
    private Task<bool> Saved(UserIdentityRequest request, UserBasic user, Guid? except) =>
        _context.Travelers.AnyAsync(t => t.TouristId == user.Id && t.Id != except &&
                                         t.IdentityDocument == request.IdentityDocument &&
                                         t.NationalityCode == request.NationalityCode);

    private static TouristProfileResponse Profile(Tourist tourist) => new()
    {
        Id = tourist.Id, Name = tourist.Name, Email = tourist.Email,
        UserIdentity = new IdentityResponse(tourist.UserIdentity.Id, tourist.UserIdentity.Name,
            tourist.UserIdentity.IdentityDocument, tourist.UserIdentity.NationalityCode)
    };
}
