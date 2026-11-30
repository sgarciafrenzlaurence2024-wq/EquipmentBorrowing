using EquipmentBorrowing.Contracts;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;

namespace EquipmentBorrowing.Desktop.Services;

public enum ApiFailureKind { Unreachable, UnknownOutcome, BadRequest, NotFound, Conflict, ServerError, Other }

public sealed class ApiException(ApiFailureKind kind, int? status, string message) : Exception(message)
{
    public ApiFailureKind Kind { get; } = kind;
    public int? StatusCode { get; } = status;   // null means NO HTTP response was received

    public string UserMessage => Kind switch
    {
        ApiFailureKind.Unreachable => "Cannot reach the server. Check that the API is running and the address is correct.",
        ApiFailureKind.UnknownOutcome => "The connection was lost while saving, so the result is unknown. The list was refreshed. Check it before trying again.",
        ApiFailureKind.ServerError => "The server reported an error. Nothing was confirmed. Please try again later.",
        _ => Message
    };
}

public sealed class ApiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Equipment
    public Task<List<EquipmentDto>> GetEquipmentAsync(bool? availableOnly = null, CancellationToken ct = default)
        => Send<List<EquipmentDto>>(HttpMethod.Get, "api/v1/equipment" + (availableOnly is null ? "" : $"?available={availableOnly.ToString()!.ToLowerInvariant()}"), null, false, ct);
    public Task<EquipmentDto> CreateEquipmentAsync(EquipmentWriteRequest r, CancellationToken ct = default)
        => Send<EquipmentDto>(HttpMethod.Post, "api/v1/equipment", r, true, ct);
    public Task<EquipmentDto> UpdateEquipmentAsync(int id, EquipmentWriteRequest r, CancellationToken ct = default)
        => Send<EquipmentDto>(HttpMethod.Put, $"api/v1/equipment/{id}", r, true, ct);
    public Task<List<BorrowingDto>> GetEquipmentBorrowingsAsync(int id, CancellationToken ct = default)
        => Send<List<BorrowingDto>>(HttpMethod.Get, $"api/v1/equipment/{id}/borrowings", null, false, ct);

    // Students
    public Task<List<StudentDto>> GetStudentsAsync(string? search = null, CancellationToken ct = default)
        => Send<List<StudentDto>>(HttpMethod.Get, "api/v1/students" + (string.IsNullOrWhiteSpace(search) ? "" : $"?search={Uri.EscapeDataString(search)}"), null, false, ct);
    public Task<StudentDto> CreateStudentAsync(StudentWriteRequest r, CancellationToken ct = default)
        => Send<StudentDto>(HttpMethod.Post, "api/v1/students", r, true, ct);
    public Task<StudentDto> UpdateStudentAsync(int id, StudentWriteRequest r, CancellationToken ct = default)
        => Send<StudentDto>(HttpMethod.Put, $"api/v1/students/{id}", r, true, ct);
    public Task<StudentDto> SetEligibilityAsync(int id, bool eligible, CancellationToken ct = default)
        => Send<StudentDto>(HttpMethod.Patch, $"api/v1/students/{id}/eligibility", new EligibilityRequest(eligible), true, ct);
    public Task<List<BorrowingDto>> GetStudentBorrowingsAsync(int id, CancellationToken ct = default)
        => Send<List<BorrowingDto>>(HttpMethod.Get, $"api/v1/students/{id}/borrowings", null, false, ct);

    // Borrowings
    public Task<List<BorrowingDto>> GetBorrowingsAsync(string? search = null, string status = "All",
        string sort = "borrowedDate", string direction = "asc", CancellationToken ct = default)
        => Send<List<BorrowingDto>>(HttpMethod.Get,
            $"api/v1/borrowings?search={Uri.EscapeDataString(search ?? "")}&status={status}&sort={sort}&direction={direction}", null, false, ct);
    public Task<BorrowingDto> CreateBorrowingAsync(CreateBorrowingRequest r, CancellationToken ct = default)
        => Send<BorrowingDto>(HttpMethod.Post, "api/v1/borrowings", r, true, ct);
    public Task<CheckoutResponse> CheckoutAsync(CheckoutRequest r, CancellationToken ct = default)
        => Send<CheckoutResponse>(HttpMethod.Post, "api/v1/checkout-requests", r, true, ct);
    public Task<BorrowingDto> ReturnAsync(int id, CancellationToken ct = default)
        => Send<BorrowingDto>(HttpMethod.Post, $"api/v1/borrowings/{id}/return", new { }, true, ct);

    private async Task<T> Send<T>(HttpMethod method, string url, object? body, bool isMutation, CancellationToken ct)
    {
        HttpResponseMessage resp;
        try
        {
            using var req = new HttpRequestMessage(method, url);
            if (body is not null) req.Content = JsonContent.Create(body, options: Json);
            resp = await http.SendAsync(req, ct);
        }
        catch (HttpRequestException e)
        {
            // Connection refused / host not found: the request never reached the server.
            var neverSent = e.InnerException is SocketException
            { SocketErrorCode: SocketError.ConnectionRefused or SocketError.HostNotFound or SocketError.NetworkUnreachable or SocketError.TryAgain };
            throw (isMutation && !neverSent)
                ? new ApiException(ApiFailureKind.UnknownOutcome, null, "Connection lost during save.")
                : new ApiException(ApiFailureKind.Unreachable, null, "API unreachable.");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw isMutation
                ? new ApiException(ApiFailureKind.UnknownOutcome, null, "Timed out during save.")
                : new ApiException(ApiFailureKind.Unreachable, null, "Request timed out.");
        }

        using (resp)
        {
            if (resp.IsSuccessStatusCode)
                return (await resp.Content.ReadFromJsonAsync<T>(Json, ct))!;

            ErrorBody? err = null;
            try { err = await resp.Content.ReadFromJsonAsync<ErrorBody>(Json, ct); } catch { }
            var msg = err?.Message ?? "The request could not be completed.";
            var kind = resp.StatusCode switch
            {
                HttpStatusCode.BadRequest => ApiFailureKind.BadRequest,
                HttpStatusCode.NotFound => ApiFailureKind.NotFound,
                HttpStatusCode.Conflict => ApiFailureKind.Conflict,
                >= HttpStatusCode.InternalServerError => ApiFailureKind.ServerError,
                _ => ApiFailureKind.Other
            };
            throw new ApiException(kind, (int)resp.StatusCode, msg);
        }
    }
}