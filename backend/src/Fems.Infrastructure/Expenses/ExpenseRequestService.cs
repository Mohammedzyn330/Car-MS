using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json;
using Fems.Application.Common;
using Fems.Application.Expenses;
using Fems.Application.Files;
using Fems.Application.Organization;
using Fems.Application.Settings;
using Fems.Domain.Approvals;
using Fems.Domain.Common;
using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Fems.Domain.Settings;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Approvals;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Expenses;

public sealed class ExpenseRequestService(
    FemsDbContext db, ICurrentUser currentUser, CompanyClock clock, IFileStore files, ApprovalRouter router)
    : IExpenseRequestService
{
    private const decimal LargestAmount = 999_999_999.99m;

    public async Task<IReadOnlyList<ExpenseRequestView>> ListAsync(CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken);
        return await Own(employeeId).OrderByDescending(r => r.Id).Select(ToView()).ToListAsync(cancellationToken);
    }

    public async Task<ExpenseRequestView> GetAsync(long id, CancellationToken cancellationToken) =>
        await Own(await EmployeeIdAsync(cancellationToken)).Where(r => r.Id == id).Select(ToView())
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException();

    public async Task<ExpenseChoices> ChoicesAsync(CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken);
        var vehicles = await MyVehicles(employeeId).OrderBy(v => v.PlateNumber)
            .Select(v => new Reference(v.Id, v.PlateNumber + " · " + v.Brand + " " + v.Model))
            .ToListAsync(cancellationToken);
        var categories = await SelectableCategories()
            .OrderBy(c => c.Parent == null ? c.NameEn : c.Parent.NameEn).ThenBy(c => c.NameEn)
            .Select(c => new CategoryChoice(
                c.Id, c.NameEn, c.NameAr, c.Parent == null ? null : c.Parent.NameEn,
                c.Parent == null ? null : c.Parent.NameAr, c.VatApplicableByDefault, c.RequiresSupplier,
                c.AdvanceNeedsQuotation))
            .ToListAsync(cancellationToken);
        var suppliers = await db.Set<Vendor>().Where(v => v.IsActive).OrderBy(v => v.Name)
            .Select(v => new Reference(v.Id, v.Name)).ToListAsync(cancellationToken);
        var (open, maxAmount) = await AdvanceRulesAsync(cancellationToken);
        return new ExpenseChoices(vehicles, categories, suppliers, open, maxAmount);
    }

    public async Task<ExpenseRequestView> CreateAsync(ExpenseRequestInput input, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken);
        var request = new ExpenseRequest
        {
            RequestType = input.RequestType,
            RequesterEmployeeId = employeeId,
            ActualUserEmployeeId = employeeId,
        };
        await ApplyAsync(request, input, cancellationToken);
        db.Add(request);
        await db.SaveOrExplainAsync(cancellationToken);
        return await GetAsync(request.Id, cancellationToken);
    }

    public Task<ExpenseRequestView> UpdateAsync(long id, ExpenseRequestInput input, CancellationToken cancellationToken) =>
        ChangeDraftAsync(id, async request =>
        {
            Expect(request, input.RowVersion);
            await ApplyAsync(request, input, cancellationToken);
        }, cancellationToken);

    public Task<ExpenseRequestView> SubmitAsync(long id, byte[] rowVersion, CancellationToken cancellationToken) =>
        ChangeDraftAsync(id, async request =>
        {
            Expect(request, rowVersion);
            await CheckCompleteAsync(request, cancellationToken);
            // Again: the rate may have changed since the draft was saved. From now on it is kept.
            await SplitVatAsync(request, cancellationToken);
            request.SubmittedAt = clock.UtcNow;
            if (request.RequestStatus == RequestStatus.CorrectionRequired)
            {
                await router.AddRouteAgainAsync(request, cancellationToken);
                request.RequestStatus = RequestStatus.Resubmitted;
            }
            else
            {
                await router.AddRouteAsync(request, request.CurrentVersion + 1, cancellationToken);
                request.RequestStatus = RequestStatus.Submitted;
            }

            await KeepAsSentAsync(request, cancellationToken);
        }, cancellationToken);

    public async Task<ExpenseRequestView> AnswerAsync(
        long id, AnswerInput input, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var request = await LockAsync(id, await EmployeeIdAsync(cancellationToken), cancellationToken);
        var question = await OpenQuestionAsync(request, cancellationToken)
            ?? throw new RuleException(RuleCodes.NoQuestion);
        db.Add(new ApprovalHistory
        {
            RequestId = id,
            StepId = question.StepId,
            StepOrder = question.StepOrder,
            ActorUserId = currentUser.UserId!.Value,
            Action = ApprovalAction.ProvideInformation,
            FromStatus = request.RequestStatus,
            ToStatus = request.RequestStatus,
            Remarks = input.Text.Trim(),
        });
        await db.SaveOrExplainAsync(cancellationToken);
        var view = await GetAsync(id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return view;
    }

    public async Task<IReadOnlyList<EarlierVersion>> EarlierVersionsAsync(long id, CancellationToken cancellationToken)
    {
        var request = await Own(await EmployeeIdAsync(cancellationToken)).AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken) ?? throw new NotFoundException();
        var versions = await db.Set<ExpenseRequestVersion>().AsNoTracking()
            .Where(v => v.RequestId == id && v.VersionNo < request.CurrentVersion)
            .OrderByDescending(v => v.VersionNo).ToListAsync(cancellationToken);
        return
        [
            .. versions.Select(v => (v.VersionNo, Sent: SentContent.Read(v))).Select(v => new EarlierVersion(
                v.VersionNo, v.Sent.SubmittedAt, v.Sent.VehiclePlate,
                new LookupReference(v.Sent.CategoryId, v.Sent.CategoryNameEn, v.Sent.CategoryNameAr), v.Sent.ExpenseDate,
                v.Sent.TotalAmount, v.Sent.Remarks)),
        ];
    }

    public async Task DeleteAsync(long id, byte[] rowVersion, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var request = await LockAsync(id, employeeId, cancellationToken);
        // A request that was sent once stays, also when it has to be corrected.
        if (request.RequestStatus != RequestStatus.Draft) throw new RuleException(RuleCodes.NotDraft);
        Expect(request, rowVersion);
        request.DeletedAt = clock.UtcNow;
        await db.SaveOrExplainAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task<ExpenseRequestView> AttachAsync(
        long id, AttachmentKind kind, FileUpload upload, CancellationToken cancellationToken) =>
        ChangeAsync(id, async request =>
        {
            // A question of an approver may be answered with a file; the receipt itself stays as it was sent.
            if (!IsOpen(request)
                && (kind != AttachmentKind.Support || await OpenQuestionAsync(request, cancellationToken) is null))
            {
                throw new RuleException(RuleCodes.NotDraft);
            }

            // The invoices of an advance come with its settlement.
            if (request.RequestType == ExpenseRequestType.Advance && kind == AttachmentKind.Invoice)
            {
                throw new RuleException(RuleCodes.InvoiceNotForAdvance);
            }

            var file = await files.AddAsync(upload, FileType.Documents, cancellationToken);
            if (kind == AttachmentKind.Invoice)
            {
                (request.IsInvoiceException, request.InvoiceExceptionReason) = (false, null);
            }

            db.Add(new ExpenseAttachment { RequestId = request.Id, Kind = kind, FileId = file.Id });
        }, cancellationToken);

    public Task<ExpenseRequestView> RemoveAttachmentAsync(
        long id, long attachmentId, CancellationToken cancellationToken) =>
        ChangeDraftAsync(id, async request =>
        {
            var attachment = await FindAttachmentAsync(request.Id, attachmentId, cancellationToken);
            attachment.RemovedAt = clock.UtcNow;
        }, cancellationToken);

    public async Task<FileDownload> OpenAttachmentAsync(
        long id, long attachmentId, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken);
        if (!await Own(employeeId).AnyAsync(r => r.Id == id, cancellationToken)) throw new NotFoundException();
        var attachment = await FindAttachmentAsync(id, attachmentId, cancellationToken);
        var requestNo = await db.Set<ExpenseRequest>().Where(r => r.Id == id).Select(r => r.RequestNo)
            .SingleAsync(cancellationToken);
        return await files.OpenAndLogAsync(attachment.FileId, attachment, requestNo, cancellationToken);
    }

    private Task<ExpenseRequestView> ChangeDraftAsync(
        long id, Func<ExpenseRequest, Task> change, CancellationToken cancellationToken) =>
        ChangeAsync(id, request => IsOpen(request) ? change(request) : throw new RuleException(RuleCodes.NotDraft),
            cancellationToken);

    /// <summary>The employee may still change it: it was never sent, or an approver sent it back.</summary>
    private static bool IsOpen(ExpenseRequest request) =>
        request.RequestStatus is RequestStatus.Draft or RequestStatus.CorrectionRequired;

    /// <summary>The question of an approver, as long as nobody answered it or decided after it.</summary>
    private async Task<ApprovalHistory?> OpenQuestionAsync(ExpenseRequest request, CancellationToken cancellationToken)
    {
        if (!request.RequestStatus.WaitsForApproval()) return null;
        var last = await db.Set<ApprovalHistory>().AsNoTracking().Where(h => h.RequestId == request.Id)
            .Where(h => h.Action != ApprovalAction.DecideFine).OrderByDescending(h => h.Id).FirstOrDefaultAsync(cancellationToken);
        return last?.Action == ApprovalAction.RequestInformation ? last : null;
    }

    private async Task<ExpenseRequestView> ChangeAsync(
        long id, Func<ExpenseRequest, Task> change, CancellationToken cancellationToken)
    {
        var employeeId = await EmployeeIdAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var request = await LockAsync(id, employeeId, cancellationToken);
        await change(request);
        await db.SaveOrExplainAsync(cancellationToken);
        var view = await GetAsync(id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return view;
    }

    /// <summary>
    /// Holds the row until the transaction ends, so it cannot change while it is being sent, and nobody decides
    /// while it changes.
    /// </summary>
    private async Task<ExpenseRequest> LockAsync(long id, long employeeId, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlAsync(
            $"SELECT Id FROM ExpenseRequests WITH (UPDLOCK, HOLDLOCK) WHERE Id = {id}", cancellationToken);
        return await Own(employeeId).SingleOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundException();
    }

    private void Expect(ExpenseRequest request, byte[]? rowVersion) =>
        db.Entry(request).Property(r => r.RowVersion).OriginalValue =
            rowVersion is not null && rowVersion.SequenceEqual(request.RowVersion)
                ? rowVersion
                : throw new RuleException(RuleCodes.ChangedBySomeoneElse);

    /// <summary>What must be right even in a draft.</summary>
    private async Task ApplyAsync(ExpenseRequest request, ExpenseRequestInput input, CancellationToken cancellationToken)
    {
        if (input.TotalAmount is { } amount
            && (amount <= 0 || amount > LargestAmount || decimal.Round(amount, 2) != amount))
        {
            throw new RuleException(RuleCodes.AmountWrong, "totalAmount");
        }

        CheckDate(request.RequestType, input.ExpenseDate);
        if (input.VehicleId is { } vehicleId && vehicleId != request.VehicleId
            && !await MyVehicles(request.RequesterEmployeeId).AnyAsync(v => v.Id == vehicleId, cancellationToken))
        {
            throw new RuleException(RuleCodes.VehicleNotAuthorized, "vehicleId");
        }

        if (input.CategoryId is { } categoryId && categoryId != request.CategoryId
            && !await SelectableCategories().AnyAsync(c => c.Id == categoryId, cancellationToken))
        {
            throw new RuleException(RuleCodes.UnknownReference, "categoryId");
        }

        if (input.SupplierId is { } supplierId && supplierId != request.SupplierId
            && !await db.Set<Vendor>().AnyAsync(v => v.Id == supplierId && v.IsActive, cancellationToken))
        {
            throw new RuleException(RuleCodes.UnknownReference, "supplierId");
        }

        request.VehicleId = input.VehicleId;
        request.CategoryId = input.CategoryId;
        request.ExpenseDate = input.ExpenseDate;
        request.TotalAmount = input.TotalAmount;
        // An advance has no receipt yet, and one that is attached is not missing.
        request.IsInvoiceException = input.IsInvoiceException && request.RequestType == ExpenseRequestType.Reimbursement
            && !await HasFileAsync(request.Id, AttachmentKind.Invoice, cancellationToken);
        request.InvoiceExceptionReason = request.IsInvoiceException ? Text.Clean(input.InvoiceExceptionReason) : null;
        var paid = request.RequestType == ExpenseRequestType.Reimbursement && !request.IsInvoiceException;
        // VAT is known only from the invoice (decision Q16).
        request.HasVat = paid && input.HasVat;
        request.Odometer = input.Odometer;
        request.SupplierId = input.SupplierId;
        request.SupplierName = input.SupplierId is null ? Text.Clean(input.SupplierName) : null;
        request.Remarks = Text.Clean(input.Remarks);
        if (paid && input.InvoiceDate > clock.Today)
        {
            throw new RuleException(RuleCodes.DateInFuture, "invoiceDate");
        }

        request.InvoiceNumber = paid ? Text.Clean(input.InvoiceNumber) : null;
        request.InvoiceNumberKey = request.InvoiceNumber is { } number && TextKey.Of(number) is { Length: > 0 } key
            ? key
            : null;
        request.InvoiceDate = paid ? input.InvoiceDate : null;
        await SplitVatAsync(request, cancellationToken);
    }

    /// <summary>Gives the number and keeps what was sent (BRD 7.3: previous versions are preserved).</summary>
    private async Task KeepAsSentAsync(ExpenseRequest request, CancellationToken cancellationToken)
    {
        var category = await db.Set<ExpenseCategory>().AsNoTracking()
            .SingleAsync(c => c.Id == request.CategoryId, cancellationToken);
        (request.CategoryNameEn, request.CategoryNameAr, request.CategoryPolicyVersion) =
            (category.NameEn, category.NameAr, category.PolicyVersion);
        request.CurrentVersion++;

        var vehicle = await db.Set<Vehicle>().Where(v => v.Id == request.VehicleId).Select(v => v.PlateNumber)
            .SingleAsync(cancellationToken);
        var supplier = await db.Set<Vendor>().Where(v => v.Id == request.SupplierId).Select(v => v.Name)
            .SingleOrDefaultAsync(cancellationToken);
        var attachments = await db.Set<ExpenseAttachment>()
            .Where(a => a.RequestId == request.Id && a.RemovedAt == null).OrderBy(a => a.Id)
            .Select(a => new { a.Id, Kind = a.Kind.ToString(), a.FileId, a.File!.OriginalName, a.File.Sha256 })
            .ToListAsync(cancellationToken);

        // Last, because from here on others who send wait for this transaction.
        request.RequestNo ??= await RequestNumbers.NextAsync(
            db, clock.Today.Year, clock.UtcNow, currentUser.UserId, cancellationToken);
        // After the number: two that are sent together are now one after the other, so the second sees the first.
        request.DuplicateSuspected = request.RequestType == ExpenseRequestType.Reimbursement
            && await LooksSentBeforeAsync(request, supplier ?? request.SupplierName, cancellationToken);

        db.Add(new ExpenseRequestVersion
        {
            RequestId = request.Id,
            VersionNo = request.CurrentVersion,
            Content = JsonSerializer.Serialize(new
            {
                request.RequestNo, RequestType = request.RequestType.ToString(), request.RequesterEmployeeId,
                request.ActualUserEmployeeId, request.VehicleId, VehiclePlate = vehicle, request.CategoryId,
                request.CategoryNameEn, request.CategoryNameAr, request.CategoryPolicyVersion, request.ExpenseDate,
                request.TotalAmount, request.HasVat, request.VatRate, request.TaxableAmount, request.VatAmount,
                request.Odometer, request.SupplierId, SupplierName = supplier ?? request.SupplierName,
                request.Remarks, request.SubmittedAt, request.InvoiceNumber, request.InvoiceDate,
                request.DuplicateSuspected, request.IsInvoiceException, request.InvoiceExceptionReason,
                Attachments = attachments,
            }),
        });
    }

    /// <summary>
    /// Compares with everything that was sent, by anyone. It only marks the request; nothing is refused (BRD 6.3).
    /// </summary>
    private async Task<bool> LooksSentBeforeAsync(
        ExpenseRequest request, string? supplierName, CancellationToken cancellationToken)
    {
        var sent = db.Set<ExpenseRequest>().Where(r => r.Id != request.Id && r.DeletedAt == null
            && r.RequestType == ExpenseRequestType.Reimbursement && r.RequestStatus != RequestStatus.Draft);
        var receipts = db.Set<ExpenseAttachment>()
            .Where(a => a.Kind == AttachmentKind.Invoice && a.RemovedAt == null);
        var ownFiles = receipts.Where(a => a.RequestId == request.Id).Select(a => a.File!.Sha256);
        if (await receipts.AnyAsync(
            a => ownFiles.Contains(a.File!.Sha256) && sent.Any(r => r.Id == a.RequestId), cancellationToken))
        {
            return true;
        }

        var own = new ReceiptFacts(supplierName, request.InvoiceNumberKey,
            request.InvoiceDate ?? request.ExpenseDate!.Value, request.TotalAmount!.Value);
        var candidates = await sent
            .Where(r => (own.InvoiceNumberKey != null && r.InvoiceNumberKey == own.InvoiceNumberKey)
                || (r.TotalAmount == own.Amount && (r.InvoiceDate ?? r.ExpenseDate) == own.Date))
            .Select(r => new ReceiptFacts(
                r.Supplier == null ? r.SupplierName : r.Supplier.Name, r.InvoiceNumberKey,
                (r.InvoiceDate ?? r.ExpenseDate)!.Value, r.TotalAmount!.Value))
            .ToListAsync(cancellationToken);
        return candidates.Any(own.LooksLike);
    }

    private async Task SplitVatAsync(ExpenseRequest request, CancellationToken cancellationToken)
    {
        (request.VatRate, request.TaxableAmount, request.VatAmount) = (null, null, null);
        if (request.RequestType != ExpenseRequestType.Reimbursement || request.TotalAmount is not { } total) return;

        if (request.HasVat)
        {
            var rate = await db.Set<SystemSetting>().Where(s => s.Key == SettingKeys.VatRate).Select(s => s.Value)
                .SingleAsync(cancellationToken);
            request.VatRate = decimal.Parse(rate!, CultureInfo.InvariantCulture);
        }

        var split = VatSplit.FromTotal(total, request.VatRate ?? 0);
        (request.TaxableAmount, request.VatAmount) = (split.Taxable, split.Vat);
    }

    /// <summary>Everything a request needs before others have to look at it (BRD 6.2 and 6.3).</summary>
    private async Task CheckCompleteAsync(ExpenseRequest request, CancellationToken cancellationToken)
    {
        var vehicleId = request.VehicleId ?? throw Missing("vehicleId");
        var categoryId = request.CategoryId ?? throw Missing("categoryId");
        var date = request.ExpenseDate ?? throw Missing("expenseDate");
        if (request.TotalAmount is null) throw Missing("totalAmount");
        if (request.Remarks is null) throw Missing("remarks");
        CheckDate(request.RequestType, date);

        var category = await SelectableCategories().SingleOrDefaultAsync(c => c.Id == categoryId, cancellationToken)
            ?? throw new RuleException(RuleCodes.UnknownReference, "categoryId");
        if (category.RequiresSupplier && request.SupplierId is null && request.SupplierName is null)
        {
            throw Missing("supplierId");
        }

        // In the workshop is when most is spent on a vehicle (decision Q50).
        if (!await db.Set<Vehicle>().AnyAsync(v => v.Id == vehicleId
            && (v.Status == VehicleStatus.Active || v.Status == VehicleStatus.UnderMaintenance), cancellationToken))
        {
            throw new RuleException(RuleCodes.VehicleNotActive, "vehicleId");
        }

        if (!await WasAssignedAsync(vehicleId, request.ActualUserEmployeeId, date, cancellationToken))
        {
            throw new RuleException(RuleCodes.VehicleNotAuthorized, "vehicleId");
        }

        if (request.RequestType == ExpenseRequestType.Advance)
        {
            var (open, maxAmount) = await AdvanceRulesAsync(cancellationToken);
            if (!open) throw new RuleException(RuleCodes.AdvanceNotSetUp);
            if (request.TotalAmount > maxAmount) throw new RuleException(RuleCodes.AboveAdvanceLimit, "totalAmount");
            if (category.AdvanceNeedsQuotation 
                && !await HasFileAsync(request.Id, AttachmentKind.Support, cancellationToken))
            {
                throw new RuleException(RuleCodes.QuotationNeeded, "quotation");
            }

            return;
        }

        if (await HasFileAsync(request.Id, AttachmentKind.Invoice, cancellationToken)) return;
        // The route then has a step of someone who may allow it (decision Q18).
        if (!request.IsInvoiceException) throw new RuleException(RuleCodes.InvoiceNeeded, "invoice");
        if (request.InvoiceExceptionReason is null) throw Missing("invoiceExceptionReason");
    }

    private Task<bool> HasFileAsync(long requestId, AttachmentKind kind, CancellationToken cancellationToken) =>
        db.Set<ExpenseAttachment>().AnyAsync(
            a => a.RequestId == requestId && a.Kind == kind && a.RemovedAt == null, cancellationToken);

    /// <summary>A reimbursement was already paid; an advance is for what is still to come.</summary>
    private void CheckDate(ExpenseRequestType type, DateOnly? date)
    {
        if (type == ExpenseRequestType.Advance && date < clock.Today)
        {
            throw new RuleException(RuleCodes.DateInPast, "expenseDate");
        }

        if (type == ExpenseRequestType.Reimbursement && date > clock.Today)
        {
            throw new RuleException(RuleCodes.DateInFuture, "expenseDate");
        }
    }

    /// <summary>Advances are open once both numbers of decision Q2 are set.</summary>
    private async Task<(bool Open, decimal? MaxAmount)> AdvanceRulesAsync(CancellationToken cancellationToken)
    {
        var values = await db.Set<SystemSetting>().AsNoTracking()
            .Where(s => s.Key == SettingKeys.AdvanceMaxAmount || s.Key == SettingKeys.AdvanceSettlementDays)
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        decimal? maxAmount = values.GetValueOrDefault(SettingKeys.AdvanceMaxAmount) is { } text
            ? decimal.Parse(text, CultureInfo.InvariantCulture)
            : null;
        return (maxAmount is not null && values.GetValueOrDefault(SettingKeys.AdvanceSettlementDays) is not null, maxAmount);
    }

    private static RuleException Missing(string field) => new(RuleCodes.NeededToSubmit, field);

    /// <summary>On the day of the expense, not today. An assignment that was stopped counts up to that day.</summary>
    private async Task<bool> WasAssignedAsync(
        long vehicleId, long employeeId, DateOnly date, CancellationToken cancellationToken)
    {
        var ends = await db.Set<VehicleAssignment>()
            .Where(a => a.VehicleId == vehicleId && a.EmployeeId == employeeId
                && a.ValidFrom <= date && (a.ValidTo == null || a.ValidTo >= date))
            .Select(a => a.EndedAt).ToListAsync(cancellationToken);
        return ends.Any(ended => ended is null || date <= clock.DateOf(ended.Value));
    }

    /// <summary>The employee of the signed-in user. Without one there is nobody to pay.</summary>
    private async Task<long> EmployeeIdAsync(CancellationToken cancellationToken) =>
        await db.Users.Where(u => u.Id == currentUser.UserId && db.Set<Employee>().Any(
                e => e.Id == u.EmployeeId && e.EmploymentStatus != EmploymentStatus.Left))
            .Select(u => u.EmployeeId).SingleOrDefaultAsync(cancellationToken)
        ?? throw new RuleException(RuleCodes.NoEmployee);

    private IQueryable<ExpenseRequest> Own(long employeeId) =>
        db.Set<ExpenseRequest>().Where(r => r.RequesterEmployeeId == employeeId && r.DeletedAt == null);

    /// <summary>Every vehicle that was ever assigned to the employee: the expense may be from last month.</summary>
    private IQueryable<Vehicle> MyVehicles(long employeeId) => db.Set<Vehicle>().Where(v =>
        db.Set<VehicleAssignment>().Any(a => a.VehicleId == v.Id && a.EmployeeId == employeeId));

    /// <summary>Switched on, in a group that is switched on, and with nothing to choose below it.</summary>
    private IQueryable<ExpenseCategory> SelectableCategories() => db.Set<ExpenseCategory>().Where(c =>
        c.IsActive && (c.Parent == null || c.Parent.IsActive)
        && !db.Set<ExpenseCategory>().Any(child => child.ParentId == c.Id && child.IsActive));

    private Task<ExpenseAttachment> FindAttachmentAsync(long requestId, long id, CancellationToken cancellationToken) =>
        FindAsync(db.Set<ExpenseAttachment>().Where(a => a.Id == id && a.RequestId == requestId && a.RemovedAt == null),
            cancellationToken);

    private static async Task<T> FindAsync<T>(IQueryable<T> records, CancellationToken cancellationToken) =>
        await records.SingleOrDefaultAsync(cancellationToken) ?? throw new NotFoundException();

    private Expression<Func<ExpenseRequest, ExpenseRequestView>> ToView() => r => new ExpenseRequestView(
        r.Id, r.RequestNo, r.RequestType, r.RequestStatus,
        r.Vehicle == null ? null
            : new Reference(r.Vehicle.Id, r.Vehicle.PlateNumber + " · " + r.Vehicle.Brand + " " + r.Vehicle.Model),
        r.Category == null ? null
            : new LookupReference(
                r.Category.Id, r.CategoryNameEn ?? r.Category.NameEn, r.CategoryNameAr ?? r.Category.NameAr),
        r.ExpenseDate, r.TotalAmount, r.HasVat, r.VatRate, r.TaxableAmount, r.VatAmount, r.Odometer,
        r.Supplier == null ? null : new Reference(r.Supplier.Id, r.Supplier.Name),
        r.SupplierName, r.Remarks,
        db.Set<ExpenseAttachment>().Where(a => a.RequestId == r.Id && a.RemovedAt == null).OrderBy(a => a.Id)
            .Select(a => new AttachmentView(a.Id, a.Kind, a.File!.OriginalName)).ToList(),
        r.CreatedAt, r.SubmittedAt, r.RowVersion,
        r.InvoiceNumber, r.InvoiceDate, r.DuplicateSuspected,
        (from h in db.Set<ApprovalHistory>()
            join u in db.Users on h.ActorUserId equals u.Id
            where h.RequestId == r.Id
            orderby h.Id
            select new RequestDecision(
                h.Action, u.Employee == null ? u.Email : u.Employee.Name, h.Remarks, h.CreatedAt,
                h.FineLiability)).ToList(),
        r.CurrentVersion, r.IsInvoiceException, r.InvoiceExceptionReason, r.FineLiability);
}
