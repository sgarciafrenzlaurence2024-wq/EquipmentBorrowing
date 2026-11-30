using EquipmentBorrowing.Contracts;
using System;

namespace EquipmentBorrowing.Desktop.Models;

public enum BorrowingStatus { Active, Returned }

public sealed class StudentItem
{
    public int Id { get; init; }
    public string StudentNumber { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? ContactInfo { get; init; }
    public bool IsAllowedToBorrow { get; init; }

    public static StudentItem From(StudentDto d) => new()
    {
        Id = d.Id,
        StudentNumber = d.StudentNumber,
        Name = d.FullName,
        ContactInfo = d.Contact,
        IsAllowedToBorrow = d.IsEligible
    };

    public override string ToString() => $"{Name} ({StudentNumber})";
}

public sealed class EquipmentItem
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public bool IsAvailable { get; init; }

    public static EquipmentItem From(EquipmentDto d) => new()
    {
        Id = d.Id,
        Code = d.EquipmentCode,
        Name = d.Name,
        Description = d.Description,
        IsAvailable = d.IsAvailable
    };

    public override string ToString() => $"{Name} ({Code})";
}

public sealed class BorrowingItem
{
    public int Id { get; init; }
    public int StudentId { get; init; }
    public int EquipmentId { get; init; }
    public StudentItem? Student { get; init; }
    public EquipmentItem? Equipment { get; init; }
    public DateTime BorrowedDate { get; init; }
    public DateTime ExpectedReturnDate { get; init; }
    public DateTime? ActualReturnDate { get; init; }
    public BorrowingStatus Status { get; init; }

    public static BorrowingItem From(BorrowingDto d) => new()
    {
        Id = d.Id,
        StudentId = d.StudentId,
        EquipmentId = d.EquipmentId,
        Student = new StudentItem { Id = d.StudentId, StudentNumber = d.StudentNumber, Name = d.StudentName },
        Equipment = new EquipmentItem { Id = d.EquipmentId, Code = d.EquipmentCode, Name = d.EquipmentName },
        BorrowedDate = d.BorrowedDate.ToDateTime(TimeOnly.MinValue),
        ExpectedReturnDate = d.ExpectedReturnDate.ToDateTime(TimeOnly.MinValue),
        ActualReturnDate = d.ReturnedDate?.ToDateTime(TimeOnly.MinValue),
        Status = d.Status == "Returned" ? BorrowingStatus.Returned : BorrowingStatus.Active
    };
}