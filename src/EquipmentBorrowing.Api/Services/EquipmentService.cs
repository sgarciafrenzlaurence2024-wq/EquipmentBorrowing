using EquipmentBorrowing.Api.Support;
using EquipmentBorrowing.Contracts;
using EquipmentBorrowing.Domain;
using EquipmentBorrowing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EquipmentBorrowing.Api.Services;

public sealed class EquipmentService(EquipmentBorrowingDbContext db)
{
    public static EquipmentDto ToDto(Equipment e) =>
        new(e.Id, e.Code, e.Name, e.Description, e.IsAvailable);

    private static string? Validate(EquipmentWriteRequest r) =>
        string.IsNullOrWhiteSpace(r.EquipmentCode) ? "equipmentCode is required." :
        string.IsNullOrWhiteSpace(r.Name) ? "name is required." :
        r.EquipmentCode.Trim().Length > 64 ? "equipmentCode must be at most 64 characters." :
        r.Name.Trim().Length > 200 ? "name must be at most 200 characters." :
        (r.Description?.Trim().Length ?? 0) > 500 ? "description must be at most 500 characters." : null;

    // API-01
    public async Task<Result<List<EquipmentDto>>> ListAsync(bool? available, CancellationToken ct)
    {
        var q = db.Equipment.AsNoTracking();
        if (available is { } a) q = q.Where(e => e.IsAvailable == a);
        var rows = await q.OrderBy(e => e.Id).ToListAsync(ct);
        return Res.Ok(rows.Select(ToDto).ToList());
    }

    // API-07
    public async Task<Result<EquipmentDto>> GetAsync(int id, CancellationToken ct)
    {
        var e = await db.Equipment.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return e is null ? Res.NotFound<EquipmentDto>("equipment_not_found", "Equipment not found.") : Res.Ok(ToDto(e));
    }

    // API-08
    public async Task<Result<EquipmentDto>> CreateAsync(EquipmentWriteRequest r, CancellationToken ct)
    {
        if (Validate(r) is { } err) return Res.Invalid<EquipmentDto>("invalid_equipment", err);

        var code = r.EquipmentCode!.Trim();
        var key = Equipment.NormalizeCode(code);
        if (await db.Equipment.AnyAsync(x => x.NormalizedCode == key, ct))
            return Res.Conflict<EquipmentDto>("duplicate_equipment_code", $"Equipment code '{code}' already exists.");

        var e = new Equipment(code, r.Name!, r.Description);   // starts available
        db.Equipment.Add(e);
        try { await db.SaveChangesAsync(ct); }
        catch (Exception ex) when (DbErrors.IsConflict(ex))
        { return Res.Conflict<EquipmentDto>("duplicate_equipment_code", $"Equipment code '{code}' already exists."); }
        return Res.Ok(ToDto(e));
    }

    // API-09  (IsAvailable is never touched here)
    public async Task<Result<EquipmentDto>> UpdateAsync(int id, EquipmentWriteRequest r, CancellationToken ct)
    {
        if (Validate(r) is { } err) return Res.Invalid<EquipmentDto>("invalid_equipment", err);

        var e = await db.Equipment.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return Res.NotFound<EquipmentDto>("equipment_not_found", "Equipment not found.");

        var code = r.EquipmentCode!.Trim();
        var key = Equipment.NormalizeCode(code);
        if (await db.Equipment.AnyAsync(x => x.Id != id && x.NormalizedCode == key, ct))
            return Res.Conflict<EquipmentDto>("duplicate_equipment_code", $"Equipment code '{code}' already exists.");

        e.SetCode(code);
        e.SetName(r.Name!);
        e.SetDescription(r.Description);
        try { await db.SaveChangesAsync(ct); }
        catch (Exception ex) when (DbErrors.IsConflict(ex))
        { return Res.Conflict<EquipmentDto>("duplicate_equipment_code", $"Equipment code '{code}' already exists."); }
        return Res.Ok(ToDto(e));
    }
}