using System.Data;
using EquipmentBorrowing.Api.Support;
using EquipmentBorrowing.Contracts;
using EquipmentBorrowing.Domain;
using EquipmentBorrowing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EquipmentBorrowing.Api.Services;

public sealed class BorrowingService(
    EquipmentBorrowingDbContext db, IClock clock, IConfiguration cfg, IHostEnvironment env)
{
    public const int MaxActive = 3;   // T05: 2 active + 1 new is allowed, 2 + 2 is rejected

    private static DateTime Utc(DateOnly d) =>
        DateTime.SpecifyKind(d.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

    private static BorrowingDto ToDto(Borrowing b, Student s, Equipment e) => new(
        b.Id, b.StudentId, b.EquipmentId,
        DateOnly.FromDateTime(b.BorrowedDate),
        DateOnly.FromDateTime(b.ExpectedReturnDate),
        b.ActualReturnDate is null ? null : DateOnly.FromDateTime(b.ActualReturnDate.Value),
        b.Status == BorrowingStatus.Active ? "Active" : "Returned",
        s.Name, s.StudentNumber, e.Name, e.Code);

    private static BorrowingDto ToDto(Borrowing b) => ToDto(b, b.Student!, b.Equipment!);

    // API-10
    public async Task<Result<BorrowingDto>> CreateAsync(CreateBorrowingRequest r, CancellationToken ct)
    {
        if (r.StudentId is null || r.EquipmentId is null)
            return Res.Invalid<BorrowingDto>("invalid_request", "studentId and equipmentId are required.");

        var res = await CheckoutCoreAsync(r.StudentId.Value, [r.EquipmentId.Value], r.ExpectedReturnDate, ct);
        return res.Kind == ResultKind.Ok ? Res.Ok(res.Value![0]) : Res.Carry<List<BorrowingDto>, BorrowingDto>(res);
    }

    // API-11
    public async Task<Result<CheckoutResponse>> CheckoutAsync(CheckoutRequest r, CancellationToken ct)
    {
        if (r.StudentId is null) return Res.Invalid<CheckoutResponse>("invalid_request", "studentId is required.");
        if (r.EquipmentIds is null || r.EquipmentIds.Count < 2)
            return Res.Invalid<CheckoutResponse>("too_few_items", "A multi-item checkout needs at least two items.");

        var res = await CheckoutCoreAsync(r.StudentId.Value, r.EquipmentIds, r.ExpectedReturnDate, ct);
        return res.Kind == ResultKind.Ok
            ? Res.Ok(new CheckoutResponse(res.Value!))
            : Res.Carry<List<BorrowingDto>, CheckoutResponse>(res);
    }

    private async Task<Result<List<BorrowingDto>>> CheckoutCoreAsync(
        int studentId, List<int> ids, DateOnly? due, CancellationToken ct)
    {
        // Cheap validation before any transaction: invalid requests never touch the database.
        if (due is null)
            return Res.Invalid<List<BorrowingDto>>("invalid_date", "expectedReturnDate is required (YYYY-MM-DD).");
        var today = clock.Today;
        if (due.Value <= today)
            return Res.Invalid<List<BorrowingDto>>("invalid_date", $"expectedReturnDate must be later than {today:yyyy-MM-dd}.");
        if (ids.Count != ids.Distinct().Count())
            return Res.Invalid<List<BorrowingDto>>("duplicate_items", "The same equipment appears more than once.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            // Everything is re-read INSIDE the transaction, so stale client data is never trusted.
            var student = await db.Students.FirstOrDefaultAsync(s => s.Id == studentId, ct);
            if (student is null) return Res.NotFound<List<BorrowingDto>>("student_not_found", "Student not found.");

            var items = await db.Equipment.Where(e => ids.Contains(e.Id)).ToListAsync(ct);
            if (items.Count != ids.Count)
                return Res.NotFound<List<BorrowingDto>>("equipment_not_found", "One or more equipment items were not found.");

            if (!student.IsAllowedToBorrow)
                return Res.Conflict<List<BorrowingDto>>("student_ineligible", "Student is not eligible to borrow equipment.");

            var active = await db.Borrowings.CountAsync(
                b => b.StudentId == studentId && b.Status == BorrowingStatus.Active, ct);
            if (active + ids.Count > MaxActive)
                return Res.Conflict<List<BorrowingDto>>("limit_exceeded",
                    $"Student has {active} active borrowing(s); the maximum is {MaxActive}.");

            var unavailable = items.Where(e => !e.IsAvailable).Select(e => e.Code).ToList();
            if (unavailable.Count > 0)
                return Res.Conflict<List<BorrowingDto>>("equipment_unavailable",
                    $"Unavailable equipment: {string.Join(", ", unavailable)}.");

            // Early returns above never commit, so the transaction rolls back automatically.
            var created = new List<Borrowing>();
            foreach (var id in ids)
            {
                var item = items.First(e => e.Id == id);
                item.MarkAsBorrowed();
                var b = new Borrowing(studentId, id, Utc(today), Utc(due.Value));
                db.Borrowings.Add(b);
                created.Add(b);

                if (created.Count == 1)
                {
                    await db.SaveChangesAsync(ct);   // a real write reaches PostgreSQL...
                    ThrowIfFaultInjected();          // ...then the test fault fires (T05 step 4)
                }
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return Res.Ok(created.Select(b => ToDto(b, student, items.First(e => e.Id == b.EquipmentId))).ToList());
        }
        catch (Exception e) when (DbErrors.IsConflict(e))
        {
            return Res.Conflict<List<BorrowingDto>>("concurrent_change",
                "The data changed while processing. Nothing was saved. Refresh and try again.");
        }
        // Any other exception propagates -> safe 500; the transaction is rolled back on dispose.
    }

    private void ThrowIfFaultInjected()
    {
        if (env.IsDevelopment() && cfg.GetValue<bool>("Testing:FailAfterFirstWrite"))
            throw new InvalidOperationException("Injected test fault after first write.");
    }

    // API-12
    public async Task<Result<BorrowingDto>> ReturnAsync(int id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var b = await db.Borrowings.Include(x => x.Student).Include(x => x.Equipment)
                                       .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (b is null) return Res.NotFound<BorrowingDto>("borrowing_not_found", "Borrowing not found.");
            if (b.Status == BorrowingStatus.Returned)
                return Res.Conflict<BorrowingDto>("already_returned", "This borrowing was already returned.");

            var returnedAt = Utc(clock.Today);
            if (returnedAt < b.BorrowedDate) returnedAt = b.BorrowedDate;   // MarkReturned rejects earlier dates

            b.MarkReturned(returnedAt);
            b.Equipment!.MarkAsReturned();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Res.Ok(ToDto(b));
        }
        catch (Exception e) when (DbErrors.IsConflict(e))
        {
            return Res.Conflict<BorrowingDto>("concurrent_change", "The data changed while processing. Refresh and try again.");
        }
    }

    // API-13
    public async Task<Result<BorrowingDto>> GetAsync(int id, CancellationToken ct)
    {
        var b = await db.Borrowings.AsNoTracking().Include(x => x.Student).Include(x => x.Equipment)
                                   .FirstOrDefaultAsync(x => x.Id == id, ct);
        return b is null ? Res.NotFound<BorrowingDto>("borrowing_not_found", "Borrowing not found.") : Res.Ok(ToDto(b));
    }

    // API-14
    public Task<Result<List<BorrowingDto>>> ListAsync(
        string? search, string? status, string? sort, string? direction, CancellationToken ct)
        => QueryAsync(null, null, search, status, sort, direction, ct);

    // API-15
    public async Task<Result<List<BorrowingDto>>> ForStudentAsync(int studentId, CancellationToken ct)
    {
        if (!await db.Students.AnyAsync(s => s.Id == studentId, ct))
            return Res.NotFound<List<BorrowingDto>>("student_not_found", "Student not found.");
        return await QueryAsync(studentId, null, null, null, null, null, ct);
    }

    // API-16
    public async Task<Result<List<BorrowingDto>>> ForEquipmentAsync(int equipmentId, CancellationToken ct)
    {
        if (!await db.Equipment.AnyAsync(e => e.Id == equipmentId, ct))
            return Res.NotFound<List<BorrowingDto>>("equipment_not_found", "Equipment not found.");
        return await QueryAsync(null, equipmentId, null, null, null, null, ct);
    }

    private async Task<Result<List<BorrowingDto>>> QueryAsync(
        int? studentId, int? equipmentId, string? search, string? status, string? sort, string? direction, CancellationToken ct)
    {
        var st = string.IsNullOrWhiteSpace(status) ? "all" : status.Trim().ToLowerInvariant();
        var so = string.IsNullOrWhiteSpace(sort) ? "borroweddate" : sort.Trim().ToLowerInvariant();
        var di = string.IsNullOrWhiteSpace(direction) ? "asc" : direction.Trim().ToLowerInvariant();

        if (st is not ("all" or "active" or "returned"))
            return Res.Invalid<List<BorrowingDto>>("invalid_status", "status must be Active, Returned or All.");
        if (so is not ("borroweddate" or "expectedreturndate"))
            return Res.Invalid<List<BorrowingDto>>("invalid_sort", "sort must be borrowedDate or expectedReturnDate.");
        if (di is not ("asc" or "desc"))
            return Res.Invalid<List<BorrowingDto>>("invalid_direction", "direction must be asc or desc.");

        var q = db.Borrowings.AsNoTracking().Include(b => b.Student).Include(b => b.Equipment).AsQueryable();
        if (studentId is { } sid) q = q.Where(b => b.StudentId == sid);
        if (equipmentId is { } eid) q = q.Where(b => b.EquipmentId == eid);
        if (st == "active") q = q.Where(b => b.Status == BorrowingStatus.Active);
        if (st == "returned") q = q.Where(b => b.Status == BorrowingStatus.Returned);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var p = $"%{search.Trim()}%";
            q = q.Where(b => EF.Functions.ILike(b.Student!.Name, p)
                          || EF.Functions.ILike(b.Student!.StudentNumber, p)
                          || EF.Functions.ILike(b.Equipment!.Name, p));
        }

        var byExpected = so == "expectedreturndate";
        var desc = di == "desc";
        IOrderedQueryable<Borrowing> ordered = (byExpected, desc) switch
        {
            (false, false) => q.OrderBy(b => b.BorrowedDate),
            (false, true) => q.OrderByDescending(b => b.BorrowedDate),
            (true, false) => q.OrderBy(b => b.ExpectedReturnDate),
            _ => q.OrderByDescending(b => b.ExpectedReturnDate)
        };
        var rows = await ordered.ThenBy(b => b.Id).ToListAsync(ct);   // stable tie-break
        return Res.Ok(rows.Select(ToDto).ToList());
    }
}