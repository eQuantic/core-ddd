using eQuantic.Core.Application;
using eQuantic.Core.Data.Repository;
using eQuantic.Core.Domain.Entities;

// The types the README speaks of and leaves to its reader. They have no namespace, so that a snippet which names one
// needs no using line for it.

public sealed class Product
{
    public string Name { get; set; } = "";
    public decimal Total { get; set; }
}

public sealed class ProductData : IEntity<Guid>, IEntityTimeMark
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    public bool IsLate() => false;
    public Guid GetKey() => Id;
    public void SetKey(Guid key) => Id = key;
}

public sealed class Country
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class MyApplicationContext : IApplicationContext
{
    public const string UserId = "ada";

    public DateTime LastUpdate => default;
    public string? Version => null;
    public string? LocalPath => null;
    public Task<string> GetCurrentUserIdAsync() => Task.FromResult(UserId);
    public Task<string[]> GetCurrentUserRolesAsync() => Task.FromResult<string[]>([]);
    public Task<bool> CurrentUserIsInRoleAsync(string role) => Task.FromResult(false);
}
