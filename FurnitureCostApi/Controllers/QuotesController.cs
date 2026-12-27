using System.ComponentModel.DataAnnotations;
using FurnitureCostApi.Contracts;
using FurnitureCostApi.Models;
using FurnitureCostApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace FurnitureCostApi.Controllers;

[ApiController]
[Route("api/quotes")]
public class QuotesController(QuoteService quotes) : ControllerBase
{
    /// <summary>Newest first.</summary>
    [HttpGet]
    public Task<List<QuoteSummary>> List(
        CancellationToken cancellationToken,
        [Range(1, 1_000_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20)
        => quotes.ListAsync(page, pageSize, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Quote>> Get(int id, CancellationToken cancellationToken)
        => await quotes.FindAsync(id, cancellationToken) is { } quote ? quote : NotFound();

    [HttpPost]
    public async Task<ActionResult<Quote>> Create(CreateQuoteRequest request, CancellationToken cancellationToken)
    {
        var quote = await quotes.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = quote.Id }, quote);
    }
}
