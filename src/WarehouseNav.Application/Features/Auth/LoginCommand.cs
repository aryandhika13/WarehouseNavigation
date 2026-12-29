using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Shared.DTOs;

namespace WarehouseNav.Application.Features.Auth;

public sealed record LoginCommand(string Username, string Password) : IRequest<LoginResponseDto?>;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Username).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(6);
    }
}

public sealed class LoginCommandHandler(
    IWarehouseNavDbContext dbContext,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator) : IRequestHandler<LoginCommand, LoginResponseDto?>
{
    public async Task<LoginResponseDto?> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var normalizedUsername = request.Username.Trim().ToLowerInvariant();

        var user = await dbContext.AppUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == normalizedUsername && u.IsActive, cancellationToken);

        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
            return null;

        var (token, expiresAt) = jwtTokenGenerator.GenerateToken(user);

        return new LoginResponseDto(
            AccessToken: token,
            ExpiresAt: expiresAt,
            UserId: user.Id,
            Username: user.Username,
            FullName: user.FullName,
            Role: user.Role,
            DefaultWarehouseId: user.DefaultWarehouseId);
    }
}