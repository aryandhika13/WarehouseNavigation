using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using WarehouseNav.Application.Features.Auth;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(ISender sender) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request, CancellationToken ct)
    {
        var result = await sender.Send(new LoginCommand(request.Username, request.Password), ct);
        if (result is null)
            return Unauthorized(new { message = "Username atau password salah." });

        return Ok(result);
    }

    [HttpGet("me")]
    [Authorize(Roles = "Admin,Supervisor,Operator")]
    public IActionResult Me()
    {
        return Ok(new
        {
            UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
            Username = User.FindFirstValue(ClaimTypes.Name),
            FullName = User.FindFirstValue("full_name"),
            Role = User.FindFirstValue(ClaimTypes.Role),
            WarehouseId = User.FindFirstValue("warehouse_id")
        });
    }
}