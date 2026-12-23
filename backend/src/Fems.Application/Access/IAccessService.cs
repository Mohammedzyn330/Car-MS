namespace Fems.Application.Access;

/// <summary>What the signed-in user may do today. Read from the database for each request.</summary>
public interface IAccessService
{
    /// <summary>The records the user may touch with one of these permissions, or null when the user has none of them.</summary>
    Task<DataScope?> FindScopeAsync(IReadOnlyCollection<string> anyOf, CancellationToken cancellationToken);

    /// <summary>All permissions the user has today. The frontend uses them to build the menu.</summary>
    Task<IReadOnlyList<string>> ListPermissionsAsync(CancellationToken cancellationToken);
}
