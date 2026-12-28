using System.ComponentModel.DataAnnotations;
using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Application.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

[ApiController]
[Route("api/pick-lists")]
public sealed class PickListsController(IPickListService lists) : ControllerBase
{
    /// <summary>Branch and department names are not secret inside the company.</summary>
    [HttpGet("branches")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<Reference>>> Branches(
        [MaxLength(100)] string? search, CancellationToken cancellationToken) =>
        Ok(await lists.BranchesAsync(search, cancellationToken));

    [HttpGet("departments")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<Reference>>> Departments(
        [MaxLength(100)] string? search, long? branchId, CancellationToken cancellationToken) =>
        Ok(await lists.DepartmentsAsync(search, branchId, cancellationToken));

    [HttpGet("employees")]
    [RequirePermission(
        PermissionKeys.AdminMastersManage, PermissionKeys.AdminUsersManage,
        PermissionKeys.VehicleAssign, PermissionKeys.VehicleDocumentsManage)]
    public async Task<ActionResult<IReadOnlyList<EmployeeReference>>> Employees(
        [MaxLength(100)] string? search, CancellationToken cancellationToken) =>
        Ok(await lists.EmployeesAsync(search, cancellationToken));

    [HttpGet("roles")]
    [RequirePermission(PermissionKeys.AdminUsersManage)]
    public async Task<ActionResult<IReadOnlyList<Reference>>> Roles(
        [MaxLength(100)] string? search, CancellationToken cancellationToken) =>
        Ok(await lists.RolesAsync(search, cancellationToken));

    [HttpGet("users")]
    [RequirePermission(PermissionKeys.AdminUsersManage)]
    public async Task<ActionResult<IReadOnlyList<Reference>>> Users(
        [MaxLength(100)] string? search, CancellationToken cancellationToken) =>
        Ok(await lists.UsersAsync(search, cancellationToken));

    [HttpGet("vehicle-types")]
    [RequirePermission(PermissionKeys.VehicleManage)]
    public async Task<ActionResult<IReadOnlyList<LookupReference>>> VehicleTypes(
        [MaxLength(100)] string? search, CancellationToken cancellationToken) =>
        Ok(await lists.VehicleTypesAsync(search, cancellationToken));

    [HttpGet("companies")]
    [RequirePermission(PermissionKeys.VehicleManage)]
    public async Task<ActionResult<IReadOnlyList<LookupReference>>> Companies(
        [MaxLength(100)] string? search, CancellationToken cancellationToken) =>
        Ok(await lists.CompaniesAsync(search, cancellationToken));

    [HttpGet("vehicle-assignment-types")]
    [RequirePermission(PermissionKeys.VehicleAssign)]
    public async Task<ActionResult<IReadOnlyList<AssignmentTypeReference>>> VehicleAssignmentTypes(
        [MaxLength(100)] string? search, CancellationToken cancellationToken) =>
        Ok(await lists.VehicleAssignmentTypesAsync(search, cancellationToken));

    [HttpGet("expense-category-groups")]
    [RequirePermission(PermissionKeys.AdminCategoriesManage)]
    public async Task<ActionResult<IReadOnlyList<LookupReference>>> ExpenseCategoryGroups(
        [MaxLength(100)] string? search, CancellationToken cancellationToken) =>
        Ok(await lists.ExpenseCategoryGroupsAsync(search, cancellationToken));
}
