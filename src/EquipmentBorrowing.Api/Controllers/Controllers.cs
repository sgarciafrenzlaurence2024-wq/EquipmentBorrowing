using EquipmentBorrowing.Api.Services;
using EquipmentBorrowing.Api.Support;
using EquipmentBorrowing.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace EquipmentBorrowing.Api.Controllers;

[Route("api/v1/equipment")]
public sealed class EquipmentController(EquipmentService equipment, BorrowingService borrowings) : ApiBase
{
    [HttpGet]
    [ProducesResponseType<List<EquipmentDto>>(200)]
    public async Task<IActionResult> List([FromQuery] bool? available, CancellationToken ct)
        => Respond(await equipment.ListAsync(available, ct));

    [HttpGet("{id:int}")]
    [ProducesResponseType<EquipmentDto>(200)]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => Respond(await equipment.GetAsync(id, ct));

    [HttpPost]
    [ProducesResponseType<EquipmentDto>(201)]
    public async Task<IActionResult> Create([FromBody] EquipmentWriteRequest req, CancellationToken ct)
        => Respond(await equipment.CreateAsync(req, ct),
                   e => CreatedAtAction(nameof(Get), new { id = e.Id }, e));

    [HttpPut("{id:int}")]
    [ProducesResponseType<EquipmentDto>(200)]
    public async Task<IActionResult> Update(int id, [FromBody] EquipmentWriteRequest req, CancellationToken ct)
        => Respond(await equipment.UpdateAsync(id, req, ct));

    [HttpGet("{id:int}/borrowings")]
    [ProducesResponseType<List<BorrowingDto>>(200)]
    public async Task<IActionResult> History(int id, CancellationToken ct)
        => Respond(await borrowings.ForEquipmentAsync(id, ct));
}

[Route("api/v1/students")]
public sealed class StudentsController(StudentService students, BorrowingService borrowings) : ApiBase
{
    [HttpGet]
    [ProducesResponseType<List<StudentDto>>(200)]
    public async Task<IActionResult> List([FromQuery] string? search, CancellationToken ct)
        => Respond(await students.ListAsync(search, ct));

    [HttpGet("{id:int}")]
    [ProducesResponseType<StudentDto>(200)]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => Respond(await students.GetAsync(id, ct));

    [HttpPost]
    [ProducesResponseType<StudentDto>(201)]
    public async Task<IActionResult> Create([FromBody] StudentWriteRequest req, CancellationToken ct)
        => Respond(await students.CreateAsync(req, ct),
                   s => CreatedAtAction(nameof(Get), new { id = s.Id }, s));

    [HttpPut("{id:int}")]
    [ProducesResponseType<StudentDto>(200)]
    public async Task<IActionResult> Update(int id, [FromBody] StudentWriteRequest req, CancellationToken ct)
        => Respond(await students.UpdateAsync(id, req, ct));

    [HttpPatch("{id:int}/eligibility")]
    [ProducesResponseType<StudentDto>(200)]
    public async Task<IActionResult> SetEligibility(int id, [FromBody] EligibilityRequest req, CancellationToken ct)
        => Respond(await students.SetEligibilityAsync(id, req, ct));

    [HttpGet("{id:int}/borrowings")]
    [ProducesResponseType<List<BorrowingDto>>(200)]
    public async Task<IActionResult> History(int id, CancellationToken ct)
        => Respond(await borrowings.ForStudentAsync(id, ct));
}

[Route("api/v1/borrowings")]
public sealed class BorrowingsController(BorrowingService borrowings) : ApiBase
{
    [HttpGet]
    [ProducesResponseType<List<BorrowingDto>>(200)]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] string? sort, [FromQuery] string? direction, CancellationToken ct)
        => Respond(await borrowings.ListAsync(search, status, sort, direction, ct));

    [HttpGet("{id:int}")]
    [ProducesResponseType<BorrowingDto>(200)]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
        => Respond(await borrowings.GetAsync(id, ct));

    [HttpPost]
    [ProducesResponseType<BorrowingDto>(201)]
    public async Task<IActionResult> Create([FromBody] CreateBorrowingRequest req, CancellationToken ct)
        => Respond(await borrowings.CreateAsync(req, ct),
                   b => CreatedAtAction(nameof(Get), new { id = b.Id }, b));

    [HttpPost("{id:int}/return")]
    [ProducesResponseType<BorrowingDto>(200)]
    public async Task<IActionResult> Return(int id, CancellationToken ct)
        => Respond(await borrowings.ReturnAsync(id, ct));
}

[Route("api/v1/checkout-requests")]
public sealed class CheckoutRequestsController(BorrowingService borrowings) : ApiBase
{
    [HttpPost]
    [ProducesResponseType<CheckoutResponse>(201)]
    public async Task<IActionResult> Checkout([FromBody] CheckoutRequest req, CancellationToken ct)
        => Respond(await borrowings.CheckoutAsync(req, ct), r => StatusCode(201, r));
}