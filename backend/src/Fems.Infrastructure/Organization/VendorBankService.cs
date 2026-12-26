using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Domain.Organization;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Organization;

public sealed class VendorBankService(FemsDbContext db) : IVendorBankService
{
    public async Task<VendorBankView?> GetAsync(long vendorId, CancellationToken cancellationToken)
    {
        await EnsureVendorExistsAsync(vendorId, cancellationToken);
        var details = await FindAsync(vendorId, cancellationToken);
        return details is null ? null : ToView(details);
    }

    public async Task<VendorBankView> SaveAsync(
        long vendorId, VendorBankInput input, CancellationToken cancellationToken)
    {
        await EnsureVendorExistsAsync(vendorId, cancellationToken);
        var iban = Iban.Clean(input.Iban);
        if (!Iban.IsValid(iban)) throw new RuleException(RuleCodes.InvalidIban, "iban");

        var details = await FindAsync(vendorId, cancellationToken);
        if (details is null)
        {
            details = new VendorBankDetails { VendorId = vendorId };
            db.Add(details);
        }
        else
        {
            db.Entry(details).Property(d => d.RowVersion).OriginalValue =
                input.RowVersion ?? throw new RuleException(RuleCodes.ChangedBySomeoneElse);
        }

        details.BankName = input.BankName.Trim();
        details.AccountName = input.AccountName.Trim();
        details.Iban = iban;
        await db.SaveOrExplainAsync(cancellationToken);
        return ToView(details);
    }

    private static VendorBankView ToView(VendorBankDetails d) => new(d.BankName, d.AccountName, d.Iban, d.RowVersion);

    private Task<VendorBankDetails?> FindAsync(long vendorId, CancellationToken cancellationToken) =>
        db.Set<VendorBankDetails>().SingleOrDefaultAsync(d => d.VendorId == vendorId, cancellationToken);

    private async Task EnsureVendorExistsAsync(long vendorId, CancellationToken cancellationToken)
    {
        if (!await db.Set<Vendor>().AnyAsync(v => v.Id == vendorId, cancellationToken)) throw new NotFoundException();
    }
}
