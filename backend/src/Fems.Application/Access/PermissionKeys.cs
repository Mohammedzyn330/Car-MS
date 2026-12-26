namespace Fems.Application.Access;

public sealed record PermissionInfo(string Key, string Module, string Description);

/// <summary>Every permission in the system (docs/Permissions.md §1). Endpoints check these keys, never role names.</summary>
public static class PermissionKeys
{
    public const string AdminUsersManage = "admin.users.manage";
    public const string AdminRolesManage = "admin.roles.manage";
    public const string AdminMastersManage = "admin.masters.manage";
    public const string AdminCategoriesManage = "admin.categories.manage";
    public const string AdminWorkflowsManage = "admin.workflows.manage";
    public const string AdminSettingsManage = "admin.settings.manage";
    public const string VendorBankManage = "vendor.bank.manage";
    public const string VehicleView = "vehicle.view";
    public const string VehicleManage = "vehicle.manage";
    public const string VehicleAssign = "vehicle.assign";
    public const string ExpenseCreate = "expense.create";
    public const string ExpenseViewOwn = "expense.view.own";
    public const string ExpenseViewScope = "expense.view.scope";
    public const string ExpenseCancelOwn = "expense.cancel.own";
    public const string ExpenseApprove = "expense.approve";
    public const string ExpenseApproveExceptionInvoice = "expense.approve.exception.invoice";
    public const string FinanceQueueView = "finance.queue.view";
    public const string FinanceVerify = "finance.verify";
    public const string FinancePaymentPrepare = "finance.payment.prepare";
    public const string FinancePaymentRecord = "finance.payment.record";
    public const string FinancePaymentAdjust = "finance.payment.adjust";
    public const string FinanceAdvanceReconcile = "finance.advance.reconcile";
    public const string FinanceFineDecide = "finance.fine.decide";
    public const string PaymentConfirmOwn = "payment.confirm.own";
    public const string ReportView = "report.view";
    public const string ReportExport = "report.export";
    public const string DashboardManagement = "dashboard.management";
    public const string MaintenanceView = "maintenance.view";
    public const string MaintenanceManage = "maintenance.manage";
    public const string VehicleDocumentsManage = "vehicle.documents.manage";
    public const string AuditView = "audit.view";

    /// <summary>
    /// To approve, pay or administer. A role with one of these works only after a second admin confirmed it
    /// (decision Q47). Bank details are here because they decide where money goes.
    /// </summary>
    public static IReadOnlyList<string> Important { get; } =
    [
        AdminUsersManage, AdminRolesManage, AdminMastersManage, AdminCategoriesManage, AdminWorkflowsManage,
        AdminSettingsManage, VendorBankManage, ExpenseApprove, ExpenseApproveExceptionInvoice, FinanceVerify,
        FinancePaymentPrepare, FinancePaymentRecord, FinancePaymentAdjust, FinanceAdvanceReconcile, FinanceFineDecide,
    ];

    public static IReadOnlyList<PermissionInfo> All { get; } =
    [
        new(AdminUsersManage, "Admin", "Create users, set language, assign roles with scope and dates"),
        new(AdminRolesManage, "Admin", "Create and rename roles, edit role permissions"),
        new(AdminMastersManage, "Admin", "Branches, departments, employees, vendors"),
        new(AdminCategoriesManage, "Admin", "Expense categories and subcategories"),
        new(AdminWorkflowsManage, "Admin", "Build approval routes (versioned)"),
        new(AdminSettingsManage, "Admin", "Thresholds, VAT rate, advance limits and deadlines"),
        new(VendorBankManage, "Vendors", "See and edit vendor bank details"),
        new(VehicleView, "Vehicles", "See vehicles"),
        new(VehicleManage, "Vehicles", "Create and edit vehicles, change status"),
        new(VehicleAssign, "Vehicles", "Create dated vehicle assignments"),
        new(ExpenseCreate, "Expense", "Submit reimbursement and advance requests"),
        new(ExpenseViewOwn, "Expense", "See own requests"),
        new(ExpenseViewScope, "Expense", "See requests inside own branch, department or category scope"),
        new(ExpenseCancelOwn, "Expense", "Cancel own requests before approval"),
        new(ExpenseApprove, "Approval", "Approve, reject, request correction or information (within scope, amount authority and workflow level)"),
        new(ExpenseApproveExceptionInvoice, "Approval", "Approve a missing-invoice exception"),
        new(FinanceQueueView, "Finance", "See the accountant work queue"),
        new(FinanceVerify, "Finance", "Verify approved requests before payment"),
        new(FinancePaymentPrepare, "Finance", "Prepare a payment"),
        new(FinancePaymentRecord, "Finance", "Record a payment transaction with proof"),
        new(FinancePaymentAdjust, "Finance", "Adjust a payment (original kept, reason required)"),
        new(FinanceAdvanceReconcile, "Finance", "Reconcile advances and settlements"),
        new(FinanceFineDecide, "Finance", "Decide traffic-fine liability"),
        new(PaymentConfirmOwn, "Receipt", "Confirm own cash or reimbursement receipt"),
        new(ReportView, "Reports", "See reports (scoped to viewer)"),
        new(ReportExport, "Reports", "Export Excel/PDF (same access rules)"),
        new(DashboardManagement, "Reports", "See management dashboard"),
        new(MaintenanceView, "Maintenance", "See maintenance history and reminders"),
        new(MaintenanceManage, "Maintenance", "Create maintenance plans and records"),
        new(VehicleDocumentsManage, "Maintenance", "Manage vehicle documents (Istimara, Fahas, insurance)"),
        new(AuditView, "Audit", "Read the audit log"),
    ];
}
