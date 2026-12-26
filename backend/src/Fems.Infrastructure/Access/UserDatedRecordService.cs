using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Domain.Common;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Access;

/// <summary>Dated records of a user. Like the accounts, they need an admin with the scope All.</summary>
public abstract class UserDatedRecordService<TRecord, TInput, TView>(
    FemsDbContext db, CompanyClock clock, IAccessService access) : DatedRecordService<TRecord, TInput, TView>(db, clock)
    where TRecord : DatedRecord
{
    protected override async Task CheckOwnerAsync(long ownerId, CancellationToken cancellationToken)
    {
        var scope = await access.FindScopeAsync([PermissionKeys.AdminUsersManage], cancellationToken);
        if (scope is not { All: true }) throw new AccessDeniedException();
        if (!await Db.Users.AnyAsync(u => u.Id == ownerId, cancellationToken)) throw new NotFoundException();
    }
}
