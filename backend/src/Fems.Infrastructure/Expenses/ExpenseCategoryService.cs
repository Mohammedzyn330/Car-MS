using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Expenses;
using Fems.Domain.Expenses;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Expenses;

/// <summary>Categories hold for the whole company, so only an admin with the scope All changes them.</summary>
public sealed class ExpenseCategoryService(FemsDbContext db, IAccessService access)
    : MasterDataService<ExpenseCategory, ExpenseCategoryInput, ExpenseCategoryView>(db, access)
{
    protected override string[] ViewPermissions => [PermissionKeys.AdminCategoriesManage];

    protected override string EditPermission => PermissionKeys.AdminCategoriesManage;

    /// <summary>An item cannot be used when its group is switched off.</summary>
    protected override Expression<Func<ExpenseCategory, bool>> IsActive =>
        c => c.IsActive && (c.Parent == null || c.Parent.IsActive);

    protected override Expression<Func<ExpenseCategory, ExpenseCategoryView>> ToView => c => new ExpenseCategoryView(
        c.Id, c.NameEn, c.NameAr, c.Description,
        c.Parent == null ? null : new LookupReference(c.Parent.Id, c.Parent.NameEn, c.Parent.NameAr),
        c.VatApplicableByDefault, c.RequiresSupplier, c.AdvanceNeedsQuotation, c.IsFine, c.PolicyVersion, c.IsActive,
        c.Parent == null || c.Parent.IsActive, c.RowVersion);

    protected override IQueryable<ExpenseCategory> InScope(DataScope scope) => Db.Set<ExpenseCategory>();

    protected override IQueryable<ExpenseCategory> Editable(DataScope scope) => OnlyWithFullScope(scope);

    /// <summary>The name of a group also finds its items.</summary>
    protected override IQueryable<ExpenseCategory> Search(IQueryable<ExpenseCategory> categories, string text) =>
        categories.Where(c => c.NameEn.Contains(text) || c.NameAr.Contains(text)
            || (c.Parent != null && (c.Parent.NameEn.Contains(text) || c.Parent.NameAr.Contains(text))));

    /// <summary>Each group, followed by its items.</summary>
    protected override IOrderedQueryable<ExpenseCategory> Sort(IQueryable<ExpenseCategory> categories) => categories
        .OrderBy(c => c.Parent == null ? c.NameEn : c.Parent.NameEn)
        .ThenBy(c => c.ParentId == null ? 0 : 1)
        .ThenBy(c => c.NameEn);

    protected override async Task ApplyAsync(
        ExpenseCategory category, ExpenseCategoryInput input, CancellationToken cancellationToken)
    {
        var parent = input.ParentId is null ? null : await Db.Set<ExpenseCategory>().SingleOrDefaultAsync(
            c => c.Id == input.ParentId && (c.IsActive || c.Id == category.ParentId), cancellationToken)
            ?? throw new RuleException(RuleCodes.UnknownReference, "parentId");

        category.NameEn = input.NameEn.Trim();
        category.NameAr = input.NameAr.Trim();
        category.Description = Text.Clean(input.Description);
        category.ParentId = input.ParentId;
        category.VatApplicableByDefault = input.VatApplicableByDefault;
        category.RequiresSupplier = input.RequiresSupplier;
        category.AdvanceNeedsQuotation = input.AdvanceNeedsQuotation;
        category.IsFine = parent?.IsFine ?? input.IsFine;
        category.IsActive = input.IsActive;
        if (category.Id == 0) return;

        foreach (var item in await Db.Set<ExpenseCategory>()
            .Where(c => c.ParentId == category.Id && c.IsFine != category.IsFine).ToListAsync(cancellationToken))
        {
            item.IsFine = category.IsFine;
            item.PolicyVersion++;
        }

        if (Db.Entry(category).State == EntityState.Modified) category.PolicyVersion++;
    }

    /// <summary>Checked after saving, so two admins at the same moment cannot build a third level either.</summary>
    protected override async Task CheckSavedAsync(ExpenseCategory category, CancellationToken cancellationToken)
    {
        if (category.ParentId is not null && await Db.Set<ExpenseCategory>().AnyAsync(
            c => c.ParentId == category.Id || (c.Id == category.ParentId && c.ParentId != null), cancellationToken))
        {
            throw new RuleException(RuleCodes.OnlyTwoLevels, "parentId");
        }
    }
}
