namespace StokPlus.Api.Authorization;

/// <summary>Role hierarchy Admin &gt; Manager &gt; Staff. Any authenticated user satisfies the fallback policy.</summary>
public static class Policies
{
    public const string ManagerOrAbove = nameof(ManagerOrAbove);
    public const string AdminOnly = nameof(AdminOnly);
}
