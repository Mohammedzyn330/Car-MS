namespace Fems.Application.Access;

/// <summary>What the signed-in user may do today. Read from the database for each request.</summary>
public interface IAccessService
{
    /// <summary>The records the user may touch with this permission, or null when the user does not have it.</summary>
    Task<DataScope?> FindScopeAsync(string permissionKey, CancellationToken cancellationToken);
}
