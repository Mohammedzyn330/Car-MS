using Fems.Application.Common;
using Fems.Application.Expenses;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.Infrastructure.Expenses;

public static class ExpensesExtensions
{
    public static IServiceCollection AddFemsExpenses(this IServiceCollection services) => services
        .AddScoped<IMasterDataService<ExpenseCategoryInput, ExpenseCategoryView>, ExpenseCategoryService>()
        .AddScoped<IExpenseRequestService, ExpenseRequestService>();
}
