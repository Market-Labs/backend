using System.ComponentModel.DataAnnotations;
using marketgo_backend.Iam.Application.Internal.OutboundServices;
using marketgo_backend.Iam.Domain.Model.ValueObjects;
using marketgo_backend.Shared.Domain.Repositories;
using marketgo_backend.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
using Microsoft.EntityFrameworkCore;
using marketgo_backend.Iam.Application.CommandServices;
using marketgo_backend.Iam.Application.QueryServices;
using marketgo_backend.Iam.Domain.Model.Aggregates;
using marketgo_backend.Iam.Domain.Model.Queries;
using marketgo_backend.Iam.Infrastructure.Pipeline.Middleware.Attributes;
using marketgo_backend.Iam.Interfaces.Rest.Resources;
using marketgo_backend.Iam.Interfaces.Rest.Transform;
using marketgo_backend.Shared.Interfaces.Rest.ProblemDetails;
using Microsoft.AspNetCore.Mvc;

namespace marketgo_backend.Iam.Interfaces.Rest;

[Authorize]
[ApiController]
[Route("api/v1/users")]
[Tags("IAM - Users")]
public sealed class UsersController(IUserCommandService commands, IUserQueryService queries,
    ProblemDetailsFactory problems, AppDbContext database, IUnitOfWork unitOfWork, IHashingService hashing) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthenticatedUserResource), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateUser(SignUpResource resource, CancellationToken cancellationToken)
    {
        var result = await commands.Handle(SignUpCommandFromResourceAssembler.ToCommandFromResource(resource), cancellationToken);
        return IamActionResultAssembler.ToActionResultFromSignUpResult(this, result, problems,
            value => StatusCode(StatusCodes.Status201Created,
                AuthenticatedUserResourceFromEntityAssembler.ToResourceFromEntity(value.user, value.token)));
    }

    public sealed record CreateMemberRequest([Required, MaxLength(160)] string Name,
        [Required, EmailAddress, MaxLength(254)] string Email,
        [Required, StringLength(128, MinimumLength = 8)] string Password,
        [Required, RegularExpression("^(administrator|collaborator)$")] string AccessLevel);

    public sealed record UpdateMemberRequest(
        [Required, RegularExpression("^(administrator|collaborator)$")] string AccessLevel,
        [Required, RegularExpression("^(active|inactive)$")] string Status);

    [HttpPost("members")]
    public async Task<IActionResult> AddMember(CreateMemberRequest request, CancellationToken ct)
    {
        var caller = (User)HttpContext.Items["User"]!;
        if (caller.Role is not ("owner" or "administrator")) return StatusCode(403);
        var normalized = request.Email.Trim().ToUpperInvariant();
        var users = database.Set<User>();
        if (await users.AnyAsync(u => u.NormalizedEmail == normalized, ct)) return Conflict();
        var member = Domain.Model.Aggregates.User.CreateMember(caller, request.Name, request.Email,
            hashing.HashPassword(request.Password), request.AccessLevel);
        users.Add(member);
        try
        {
            await unitOfWork.CompleteAsync(ct);
        }
        catch (DbUpdateException) when (!ct.IsCancellationRequested)
        {
            if (await users.AnyAsync(u => u.NormalizedEmail == normalized, ct)) return Conflict();
            throw;
        }
        return CreatedAtAction(nameof(GetUserById), new { id = member.Id.Value },
            UserResourceFromEntityAssembler.ToResourceFromEntity(member));
    }

    [HttpPatch("members/{id:int}")]
    public async Task<IActionResult> UpdateMember(int id, UpdateMemberRequest request, CancellationToken ct)
    {
        var caller = (User)HttpContext.Items["User"]!;
        if (caller.Role is not ("owner" or "administrator")) return StatusCode(403);
        var member = await database.Set<User>().AsTracking().FirstOrDefaultAsync(u =>
            u.OrganizationId == caller.OrganizationId && u.Id == new UserId(id), ct);
        if (member is null) return NotFound();
        if (member.Role == "owner" || id == caller.Id.Value) return StatusCode(403);
        member.UpdateMembership(request.AccessLevel, request.Status == "active");
        await unitOfWork.CompleteAsync(ct);
        return Ok(UserResourceFromEntityAssembler.ToResourceFromEntity(member));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(UserResource), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserById(int id, CancellationToken cancellationToken)
    {
        var caller = (User)HttpContext.Items["User"]!;
        var user = await queries.Handle(new GetUserByIdQuery(id), cancellationToken);
        if (user is null || user.OrganizationId != caller.OrganizationId) return NotFound();
        return Ok(UserResourceFromEntityAssembler.ToResourceFromEntity(user));
    }

    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<UserResource>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllUsers(CancellationToken cancellationToken)
    {
        var caller = (User)HttpContext.Items["User"]!;
        var users = await queries.Handle(new GetAllUsersQuery(caller.OrganizationId), cancellationToken);
        return Ok(users.Select(UserResourceFromEntityAssembler.ToResourceFromEntity));
    }
}
