using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Expenses;
using Fems.Application.Settings;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

[Route("api/expense-categories")]
[RequirePermission(PermissionKeys.AdminCategoriesManage)]
public sealed class ExpenseCategoriesController(IMasterDataService<ExpenseCategoryInput, ExpenseCategoryView> service)
    : MasterDataController<ExpenseCategoryInput, ExpenseCategoryView>(service);

[ApiController]
[Route("api/settings")]
[RequirePermission(PermissionKeys.AdminSettingsManage)]
public sealed class SettingsController(ISettingsService settings) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SettingView>>> List(CancellationToken cancellationToken) =>
        Ok(await settings.ListAsync(cancellationToken));

    [HttpPut("{key}")]
    public async Task<ActionResult<SettingView>> Change(
        string key, SettingInput input, CancellationToken cancellationToken) =>
        Ok(await settings.ChangeAsync(key, input, cancellationToken));
}
