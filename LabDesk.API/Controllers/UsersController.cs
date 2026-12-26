using LabDesk.API.Contracts;
using LabDesk.API.Security;
using LabDesk.Application.Abstractions;
using LabDesk.Application.Common;
using LabDesk.Application.Users;
using LabDesk.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LabDesk.API.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class UsersController(
    IUserDirectory users,
    SetUserActiveCommandHandler setUserActiveHandler) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<UserSummary>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<UserSummary>>> List(
        [FromQuery] string? role,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await users.ListAsync(role, new PageRequest(page, pageSize), cancellationToken).ConfigureAwait(false));
    }

    [HttpPost]
    [ProducesResponseType(typeof(UserSummary), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        if (request.Role is not (Roles.Lecturer or Roles.Technician))
        {
            throw new BusinessRuleException("Chỉ Admin mới được tạo tài khoản Lecturer hoặc Technician.");
        }

        var user = await users.CreateAsync(request.Email, request.Password, request.FullName, request.Role, cancellationToken)
            .ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, user);
    }

    [HttpPatch("{id:guid}")]
    [ProducesResponseType(typeof(UserSummary), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserSummary>> SetActive(
        Guid id,
        UpdateUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        var user = await setUserActiveHandler
            .HandleAsync(new SetUserActiveCommand(id, request.IsActive), cancellationToken)
            .ConfigureAwait(false);
        return user is null ? NotFound() : Ok(user);
    }
}
