namespace EquipmentBorrowing.Contracts;

public record ErrorBody(string Code, string Message);

public record StudentDto(int Id, string StudentNumber, string FullName, string? Contact, bool IsEligible);

public record EquipmentDto(int Id, string EquipmentCode, string Name, string? Description, bool IsAvailable);

public record BorrowingDto(
    int Id, int StudentId, int EquipmentId,
    DateOnly BorrowedDate, DateOnly ExpectedReturnDate, DateOnly? ReturnedDate,
    string Status,
    string StudentName, string StudentNumber,
    string EquipmentName, string EquipmentCode);

public record CheckoutResponse(List<BorrowingDto> Borrowings);

public record StudentWriteRequest(string? StudentNumber, string? FullName, string? Contact);

public record EligibilityRequest(bool? IsEligible);

public record EquipmentWriteRequest(string? EquipmentCode, string? Name, string? Description);

public record CreateBorrowingRequest(int? StudentId, int? EquipmentId, DateOnly? ExpectedReturnDate);

public record CheckoutRequest(int? StudentId, List<int>? EquipmentIds, DateOnly? ExpectedReturnDate);