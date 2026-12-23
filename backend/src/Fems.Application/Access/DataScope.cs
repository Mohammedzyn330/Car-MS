using System.Linq.Expressions;
using Fems.Domain.Access;

namespace Fems.Application.Access;

/// <summary>Which records a user may touch with one permission. Combines all of the user's roles.</summary>
public sealed record DataScope(
    bool All, bool Own, IReadOnlyList<long> BranchIds, IReadOnlyList<long> DepartmentIds)
{
    public static DataScope From(IReadOnlyCollection<Grant> grants) => new(
        grants.Any(g => g.ScopeType == ScopeType.All),
        grants.Any(g => g.ScopeType == ScopeType.Own),
        [.. grants.Where(g => g.ScopeType == ScopeType.Branch).Select(g => g.BranchId!.Value).Distinct()],
        [.. grants.Where(g => g.ScopeType == ScopeType.Department).Select(g => g.DepartmentId!.Value).Distinct()]);
}

/// <summary>A permission the user holds today, and for which data.</summary>
public sealed record Grant(string PermissionKey, ScopeType ScopeType, long? BranchId, long? DepartmentId);

public static class DataScopeExtensions
{
    /// <summary>
    /// Keeps only the records inside the scope. Use it on every list and on every single record, so a record
    /// outside the scope is "not found" and the user cannot learn that it exists.
    /// </summary>
    /// <param name="isOwn">When a record counts as the user's own; used for the scope Own.</param>
    public static IQueryable<T> WhereInScope<T>(
        this IQueryable<T> records, DataScope scope, Expression<Func<T, bool>> isOwn) where T : IScopedRecord
    {
        if (scope.All) return records;

        Expression<Func<T, bool>> inPlace = r =>
            (r.BranchId != null && scope.BranchIds.Contains(r.BranchId.Value))
            || (r.DepartmentId != null && scope.DepartmentIds.Contains(r.DepartmentId.Value));
        if (!scope.Own) return records.Where(inPlace);

        var own = new ReplaceParameter(isOwn.Parameters[0], inPlace.Parameters[0]).Visit(isOwn.Body);
        return records.Where(Expression.Lambda<Func<T, bool>>(Expression.OrElse(inPlace.Body, own), inPlace.Parameters));
    }

    private sealed class ReplaceParameter(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}
