using Microsoft.AspNetCore.Mvc;
using SupportTickets.Api.Models;
using SupportTickets.Api.Services;
using SupportTickets.Api.Services.Importers;

namespace SupportTickets.Api.Controllers;

[ApiController]
public sealed class TicketsController : ControllerBase
{
    private readonly ITicketService _ticketService;
    private readonly IBulkImportService _bulkImportService;

    public TicketsController(ITicketService ticketService, IBulkImportService bulkImportService)
    {
        _ticketService = ticketService;
        _bulkImportService = bulkImportService;
    }

    [HttpGet("health")]
    public IActionResult Health()
    {
        return Ok(new { status = "ok", timestamp = DateTime.UtcNow });
    }

    [HttpPost("tickets")]
    public IActionResult Create([FromBody] CreateTicketRequest? request, [FromQuery(Name = "auto_classify")] bool autoClassify = false)
    {
        if (request is null)
        {
            return BadRequest(new ApiErrorResponse { Error = "Request body is required." });
        }

        var (ticket, validation) = _ticketService.Create(request, autoClassify);
        if (!validation.IsValid || ticket is null)
        {
            return BadRequest(new ApiErrorResponse
            {
                Error = "Validation failed.",
                Details = validation.Errors
            });
        }

        return CreatedAtAction(nameof(GetById), new { id = ticket.Id }, ticket);
    }

    [HttpPost("tickets/import")]
    public async Task<IActionResult> Import(
        [FromQuery(Name = "format")] string? format = null,
        [FromQuery(Name = "auto_classify")] bool autoClassify = false,
        [FromQuery(Name = "allow_duplicates")] bool allowDuplicates = false,
        CancellationToken cancellationToken = default)
    {
        var idempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault();

        Stream sourceStream;
        string? fileName = null;
        string? contentType = Request.ContentType;
        IFormFile? uploadedFile = null;

        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(cancellationToken);
            uploadedFile = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (uploadedFile is null)
            {
                return BadRequest(new ApiErrorResponse { Error = "No file was uploaded in multipart form data." });
            }

            fileName = uploadedFile.FileName;
            contentType = uploadedFile.ContentType;
            sourceStream = uploadedFile.OpenReadStream();
        }
        else
        {
            sourceStream = Request.Body;
        }

        await using var disposableStream = uploadedFile is not null ? sourceStream : null;

        var execution = await _bulkImportService.ImportAsync(
            sourceStream,
            fileName,
            contentType,
            format,
            autoClassify,
            allowDuplicates,
            idempotencyKey,
            cancellationToken);

        if (execution.IsConflict)
        {
            return Conflict(new ApiErrorResponse
            {
                Error = execution.ConflictMessage ?? "Import with this Idempotency-Key is already in progress."
            });
        }

        if (execution.Result.IdempotentReplay)
        {
            Response.Headers["X-Idempotent-Replay"] = "true";
        }

        return Ok(execution.Result);
    }

    [HttpGet("tickets")]
    public IActionResult GetAll(
        [FromQuery] string? category = null,
        [FromQuery] string? priority = null,
        [FromQuery] string? status = null,
        [FromQuery(Name = "assigned_to")] string? assignedTo = null,
        [FromQuery] string? search = null)
    {
        var query = new TicketFilterQuery
        {
            Category = category,
            Priority = priority,
            Status = status,
            AssignedTo = assignedTo,
            Search = search
        };

        var (tickets, validation) = _ticketService.GetAll(query);
        if (!validation.IsValid)
        {
            return BadRequest(new ApiErrorResponse
            {
                Error = "Invalid filter parameters.",
                Details = validation.Errors
            });
        }

        return Ok(tickets);
    }

    [HttpGet("tickets/{id}")]
    public IActionResult GetById(string id)
    {
        if (!Guid.TryParse(id, out var ticketId))
        {
            return BadRequest(new ApiErrorResponse { Error = $"Invalid ticket ID format '{id}'." });
        }

        var ticket = _ticketService.GetById(ticketId);
        if (ticket is null)
        {
            return NotFound(new ApiErrorResponse { Error = $"Ticket '{ticketId}' was not found." });
        }

        return Ok(ticket);
    }

    [HttpPut("tickets/{id}")]
    public IActionResult Update(string id, [FromBody] UpdateTicketRequest? request)
    {
        if (!Guid.TryParse(id, out var ticketId))
        {
            return BadRequest(new ApiErrorResponse { Error = $"Invalid ticket ID format '{id}'." });
        }

        if (request is null)
        {
            return BadRequest(new ApiErrorResponse { Error = "Request body is required." });
        }

        var (ticket, validation, notFound) = _ticketService.Update(ticketId, request);
        if (notFound)
        {
            return NotFound(new ApiErrorResponse { Error = $"Ticket '{ticketId}' was not found." });
        }

        if (!validation.IsValid || ticket is null)
        {
            return BadRequest(new ApiErrorResponse
            {
                Error = "Validation failed.",
                Details = validation.Errors
            });
        }

        return Ok(ticket);
    }

    [HttpDelete("tickets/{id}")]
    public IActionResult Delete(string id)
    {
        if (!Guid.TryParse(id, out var ticketId))
        {
            return BadRequest(new ApiErrorResponse { Error = $"Invalid ticket ID format '{id}'." });
        }

        if (!_ticketService.Delete(ticketId))
        {
            return NotFound(new ApiErrorResponse { Error = $"Ticket '{ticketId}' was not found." });
        }

        return NoContent();
    }

    [HttpPost("tickets/{id}/auto-classify")]
    public IActionResult AutoClassify(string id)
    {
        if (!Guid.TryParse(id, out var ticketId))
        {
            return BadRequest(new ApiErrorResponse { Error = $"Invalid ticket ID format '{id}'." });
        }

        var result = _ticketService.AutoClassify(ticketId);
        if (result is null)
        {
            return NotFound(new ApiErrorResponse { Error = $"Ticket '{ticketId}' was not found." });
        }

        return Ok(result);
    }
}
