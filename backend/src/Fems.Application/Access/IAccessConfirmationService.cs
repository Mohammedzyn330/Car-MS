using System.ComponentModel.DataAnnotations;
using Fems.Domain.Access;

namespace Fems.Application.Access;

public enum AccessRequestKind
{
    Role,
    Password,
}

/// <summary>Something that has no effect until a second admin confirms it (decision Q47).</summary>
/// <param name="Id">Of the role of the user, or of the user for a password.</param>
/// <param name="User">Who gets the role or the password.</param>
/// <param name="Area">The branch or department, if the role is only for that.</param>
/// <param name="AskedBy">Null when it came from the server.</param>
/// <param name="IsMine">The signed-in admin asked for it.</param>
/// <param name="MayConfirm">Not for the admin who asked, and not for the person who gets it.</param>
public sealed record WaitingAccess(
    AccessRequestKind Kind, long Id, string User, string? Role, ScopeType? ScopeType, string? Area, DateOnly? ValidFrom,
    DateOnly? ValidTo, string? AskedBy, DateTime AskedAt, bool IsMine, bool MayConfirm, byte[] RowVersion);

/// <param name="Confirm">False refuses it, or takes it back.</param>
public sealed record AccessDecisionInput([Required] bool? Confirm, [Required] byte[]? RowVersion);

public interface IAccessConfirmationService
{
    /// <summary>Oldest first.</summary>
    Task<IReadOnlyList<WaitingAccess>> ListAsync(CancellationToken cancellationToken);

    Task DecideAsync(
        AccessRequestKind kind, long id, AccessDecisionInput input, CancellationToken cancellationToken);

    /// <summary>
    /// For someone with access to the server, when no second admin can sign in. Confirms all that waits for this
    /// user and returns what it was. Null when there is no such user.
    /// </summary>
    Task<IReadOnlyList<string>?> ConfirmFromServerAsync(string email, CancellationToken cancellationToken);
}
