using EquipmentBorrowing.Api.Support;
using EquipmentBorrowing.Contracts;
using EquipmentBorrowing.Domain;
using EquipmentBorrowing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EquipmentBorrowing.Api.Services;

public sealed class StudentService(EquipmentBorrowingDbContext db)
{
    public static StudentDto ToDto(Student s) =>
        new(s.Id, s.StudentNumber, s.Name, s.ContactInfo, s.IsAllowedToBorrow);

    private static string? Validate(StudentWriteRequest r) =>
        string.IsNullOrWhiteSpace(r.StudentNumber) ? "studentNumber is required." :
        string.IsNullOrWhiteSpace(r.FullName) ? "fullName is required." :
        r.StudentNumber.Trim().Length > 64 ? "studentNumber must be at most 64 characters." :
        r.FullName.Trim().Length > 200 ? "fullName must be at most 200 characters." :
        (r.Contact?.Trim().Length ?? 0) > 200 ? "contact must be at most 200 characters." : null;

    // API-02
    public async Task<Result<List<StudentDto>>> ListAsync(string? search, CancellationToken ct)
    {
        var q = db.Students.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var p = $"%{search.Trim()}%";
            q = q.Where(s => EF.Functions.ILike(s.Name, p) || EF.Functions.ILike(s.StudentNumber, p));
        }
        var rows = await q.OrderBy(s => s.Id).ToListAsync(ct);
        return Res.Ok(rows.Select(ToDto).ToList());
    }

    // API-03
    public async Task<Result<StudentDto>> GetAsync(int id, CancellationToken ct)
    {
        var s = await db.Students.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return s is null ? Res.NotFound<StudentDto>("student_not_found", "Student not found.") : Res.Ok(ToDto(s));
    }

    // API-04
    public async Task<Result<StudentDto>> CreateAsync(StudentWriteRequest r, CancellationToken ct)
    {
        if (Validate(r) is { } err) return Res.Invalid<StudentDto>("invalid_student", err);

        var number = r.StudentNumber!.Trim();
        var key = Student.NormalizeCode(number);
        if (await db.Students.AnyAsync(x => x.NormalizedStudentNumber == key, ct))
            return Res.Conflict<StudentDto>("duplicate_student_number", $"Student number '{number}' already exists.");

        var s = new Student(number, r.FullName!, r.Contact);   // starts eligible (IsAllowedToBorrow = true)
        db.Students.Add(s);
        try { await db.SaveChangesAsync(ct); }
        catch (Exception e) when (DbErrors.IsConflict(e))
        { return Res.Conflict<StudentDto>("duplicate_student_number", $"Student number '{number}' already exists."); }
        return Res.Ok(ToDto(s));
    }

    // API-05
    public async Task<Result<StudentDto>> UpdateAsync(int id, StudentWriteRequest r, CancellationToken ct)
    {
        if (Validate(r) is { } err) return Res.Invalid<StudentDto>("invalid_student", err);

        var s = await db.Students.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null) return Res.NotFound<StudentDto>("student_not_found", "Student not found.");

        var number = r.StudentNumber!.Trim();
        var key = Student.NormalizeCode(number);
        if (await db.Students.AnyAsync(x => x.Id != id && x.NormalizedStudentNumber == key, ct))
            return Res.Conflict<StudentDto>("duplicate_student_number", $"Student number '{number}' already exists.");

        s.SetStudentNumber(number);
        s.SetName(r.FullName!);
        s.SetContactInfo(r.Contact);          // null clears the optional field
        try { await db.SaveChangesAsync(ct); }
        catch (Exception e) when (DbErrors.IsConflict(e))
        { return Res.Conflict<StudentDto>("duplicate_student_number", $"Student number '{number}' already exists."); }
        return Res.Ok(ToDto(s));
    }

    // API-06
    public async Task<Result<StudentDto>> SetEligibilityAsync(int id, EligibilityRequest r, CancellationToken ct)
    {
        if (r.IsEligible is null) return Res.Invalid<StudentDto>("invalid_eligibility", "isEligible must be true or false.");

        var s = await db.Students.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null) return Res.NotFound<StudentDto>("student_not_found", "Student not found.");

        if (s.IsAllowedToBorrow != r.IsEligible.Value)   // same value = no-op, still 200
        {
            s.IsAllowedToBorrow = r.IsEligible.Value;
            await db.SaveChangesAsync(ct);
        }
        return Res.Ok(ToDto(s));
    }
}