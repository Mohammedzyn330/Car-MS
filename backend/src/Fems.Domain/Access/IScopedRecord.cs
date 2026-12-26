namespace Fems.Domain.Access;

/// <summary>A record that belongs to a branch or department, so users only see it inside their scope.</summary>
public interface IScopedRecord
{
    long? BranchId { get; }

    long? DepartmentId { get; }
}
