using EquipmentBorrowing.Contracts;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace EquipmentBorrowing.Api.Support;

public enum ResultKind { Ok, Invalid, NotFound, Conflict }

public sealed record Result<T>(ResultKind Kind, T? Value, string Code, string Message);

public static class Res
{
    public static Result<T> Ok<T>(T v) => new(ResultKind.Ok, v, "", "");
    public static Result<T> Invalid<T>(string code, string msg) => new(ResultKind.Invalid, default, code, msg);
    public static Result<T> NotFound<T>(string code, string msg) => new(ResultKind.NotFound, default, code, msg);
    public static Result<T> Conflict<T>(string code, string msg) => new(ResultKind.Conflict, default, code, msg);
    public static Result<TOut> Carry<TIn, TOut>(Result<TIn> r) => new(r.Kind, default, r.Code, r.Message);
}

public interface IClock
{
    DateOnly Today { get; }
}

public sealed class AppClock(IConfiguration cfg) : IClock
{
    public DateOnly Today =>
        DateOnly.TryParse(cfg["Clock:FixedDate"], out var fixedDate)
            ? fixedDate
            : DateOnly.FromDateTime(DateTime.Now);
}

public static class DbErrors
{
    public static bool IsConflict(Exception e)
    {
        for (Exception? x = e; x is not null; x = x.InnerException)
        {
            if (x is PostgresException { SqlState: "23505" or "40001" }) return true;
        }
        return false;
    }
}

[ApiController]
[ProducesResponseType<ErrorBody>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ErrorBody>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ErrorBody>(StatusCodes.Status409Conflict)]
[ProducesResponseType<ErrorBody>(StatusCodes.Status500InternalServerError)]
public abstract class ApiBase : ControllerBase
{
    protected IActionResult Respond<T>(Result<T> r, Func<T, IActionResult>? ok = null) => r.Kind switch
    {
        ResultKind.Ok => ok is null ? Ok(r.Value) : ok(r.Value!),
        ResultKind.Invalid => BadRequest(new ErrorBody(r.Code, r.Message)),
        ResultKind.NotFound => NotFound(new ErrorBody(r.Code, r.Message)),
        ResultKind.Conflict => Conflict(new ErrorBody(r.Code, r.Message)),
        _ => StatusCode(500, new ErrorBody("server_error", "Unexpected server error."))
    };
}