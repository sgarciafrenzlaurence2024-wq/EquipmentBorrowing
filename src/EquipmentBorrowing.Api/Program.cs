using System.Text.Json.Serialization;
using EquipmentBorrowing.Api.Services;
using EquipmentBorrowing.Api.Support;
using EquipmentBorrowing.Contracts;
using EquipmentBorrowing.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        // Unknown fields (e.g. "isAvailable" in PUT equipment) are rejected with 400.
        o.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    })
    .ConfigureApiBehaviorOptions(o =>
    {
        o.InvalidModelStateResponseFactory = _ => new BadRequestObjectResult(
            new ErrorBody("invalid_request", "The request is malformed or contains invalid or unknown fields."));
    });

builder.Services.AddOpenApi();

var cs = builder.Configuration.GetConnectionString("Default")
         ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured (use dotnet user-secrets).");

// MigrationsAssembly is REQUIRED: your migrations live in the Infrastructure project, not in Api.
builder.Services.AddDbContext<EquipmentBorrowingDbContext>(o =>
    o.UseNpgsql(cs, x => x.MigrationsAssembly("EquipmentBorrowing.Infrastructure")));

builder.Services.AddSingleton<IClock, AppClock>();
builder.Services.AddScoped<StudentService>();
builder.Services.AddScoped<EquipmentService>();
builder.Services.AddScoped<BorrowingService>();

var app = builder.Build();

// Safe 500: details are logged server-side only; the client never sees stack traces or SQL.
app.UseExceptionHandler(errApp => errApp.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Unhandled")
        .LogError(ex, "Unhandled exception for {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
    ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await ctx.Response.WriteAsJsonAsync(new ErrorBody("server_error",
        "The server could not complete the request. Please try again."));
}));

app.MapOpenApi();
app.MapControllers();

app.Run();