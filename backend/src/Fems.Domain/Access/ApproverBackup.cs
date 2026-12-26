using Fems.Domain.Common;

namespace Fems.Domain.Access;

/// <summary>Who approves instead of a user during leave, and approves the top approver's own requests (decision Q14).</summary>
public sealed class ApproverBackup : DatedRecord
{
    public required long UserId { get; init; }

    public required long BackupUserId { get; init; }
}
