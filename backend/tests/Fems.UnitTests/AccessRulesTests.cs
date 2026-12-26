using Fems.Application.Access;
using Fems.Application.Common;
using Microsoft.Extensions.Options;
using static Fems.Application.Access.PermissionKeys;

namespace Fems.UnitTests;

public class AccessRulesTests
{
    private sealed class FixedClock(string utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.Parse(utc);
    }

    [Theory]
    [InlineData("2026-01-10T20:59:59Z", 10)]
    [InlineData("2026-01-10T21:00:00Z", 11)]
    public void Today_InRiyadh_ChangesAt21Utc(string utc, int expectedDay) =>
        new CompanyClock(new FixedClock(utc), Options.Create(new CompanySettings { TimeZone = "Asia/Riyadh" }))
            .Today.Day.Should().Be(expectedDay);

    [Fact]
    public void Permissions_AreTheThirtyOneApprovedKeys() =>
        All.Select(p => p.Key).Should().HaveCount(31).And.OnlyHaveUniqueItems();

    [Fact]
    public void Accountant_CannotApproveAdjustOrDecideFines() =>
        PermissionsOf("Accountant").Should().NotContain([ExpenseApprove, FinancePaymentAdjust, FinanceFineDecide]);

    [Fact]
    public void Admin_HasNoFinanceApprovalOrBankAccess() =>
        PermissionsOf("Admin").Should().NotContain(
            key => key.StartsWith("finance.") || key.StartsWith("expense.") || key.StartsWith("report.") || key == VendorBankManage);

    [Theory]
    [InlineData(FinancePaymentAdjust)]
    [InlineData(FinanceFineDecide)]
    [InlineData(ExpenseApproveExceptionInvoice)]
    public void SensitiveFinancePermission_IsOnlyForTheFinanceManager(string key) =>
        StarterRoles.All.Where(r => r.Permissions.Contains(key)).Should().ContainSingle().Which.Name.Should().Be("Finance Manager");

    private static IReadOnlyList<string> PermissionsOf(string role) => StarterRoles.All.Single(r => r.Name == role).Permissions;
}
