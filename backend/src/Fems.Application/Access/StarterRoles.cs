using static Fems.Application.Access.PermissionKeys;

namespace Fems.Application.Access;

public sealed record StarterRole(string Name, IReadOnlyList<string> Permissions);

/// <summary>Roles created in an empty database (docs/Permissions.md §2 and §3). The admin can change them afterwards.</summary>
public static class StarterRoles
{
    private static readonly string[] HighLevelApproval = [ExpenseApprove, ExpenseViewScope, VehicleView];

    public static IReadOnlyList<StarterRole> All { get; } =
    [
        new("Employee",
        [
            VehicleView, ExpenseCreate, ExpenseViewOwn, ExpenseCancelOwn, PaymentConfirmOwn, MaintenanceView,
        ]),
        new("Approver",
        [
            VehicleView, ExpenseCreate, ExpenseViewOwn, ExpenseViewScope, ExpenseApprove, MaintenanceView,
            PaymentConfirmOwn,
        ]),
        new("Accountant",
        [
            FinanceQueueView, FinanceVerify, FinancePaymentPrepare, FinancePaymentRecord, FinanceAdvanceReconcile,
            VendorBankManage, ExpenseViewScope, ReportView, ReportExport, VehicleView,
        ]),
        new("Admin",
        [
            AdminUsersManage, AdminRolesManage, AdminMastersManage, AdminCategoriesManage, AdminWorkflowsManage,
            AdminSettingsManage, VehicleView, VehicleManage, VehicleAssign, VehicleDocumentsManage, MaintenanceView,
            MaintenanceManage, AuditView,
        ]),
        new("Management", [DashboardManagement, ReportView, ReportExport, ExpenseViewScope, VehicleView, ExpenseApprove]),
        new("Finance Manager",
        [
            ExpenseApprove, ExpenseApproveExceptionInvoice, ExpenseViewScope, ReportView, ReportExport,
            VendorBankManage, FinanceQueueView, FinancePaymentAdjust, FinanceFineDecide,
        ]),
        new("General Manager", HighLevelApproval),
        new("Authorized Executive", HighLevelApproval),
    ];
}
