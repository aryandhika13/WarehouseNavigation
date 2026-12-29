using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Domain.Entities;

public class AppUser
{
    public Guid Id { get; private set; }
    public Guid? DefaultWarehouseId { get; private set; }
    public string Username { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; private set; }

    public Warehouse? DefaultWarehouse { get; private set; }

    private AppUser() { }

    public AppUser(Guid id, Guid? defaultWarehouseId, string username, string fullName, string passwordHash, UserRole role, bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(username)) throw new ArgumentException("Username wajib diisi.", nameof(username));
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("FullName wajib diisi.", nameof(fullName));
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("PasswordHash wajib diisi.", nameof(passwordHash));

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        DefaultWarehouseId = defaultWarehouseId;
        Username = username.Trim().ToLowerInvariant();
        FullName = fullName.Trim();
        PasswordHash = passwordHash;
        Role = role;
        IsActive = isActive;
        CreatedAt = DateTimeOffset.UtcNow;
    }
}