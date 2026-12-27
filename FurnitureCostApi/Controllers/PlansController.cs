using System.ComponentModel.DataAnnotations;
using FurnitureCostApi.Contracts;
using FurnitureCostApi.Planning;
using FurnitureCostApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace FurnitureCostApi.Controllers;

[ApiController]
[Route("api/plans")]
public class PlansController(PlanService plans, PlanQueue queue) : ControllerBase
{
    /// <summary>Newest first.</summary>
    [HttpGet]
    public Task<List<PlanSummary>> List(
        CancellationToken cancellationToken,
        [Range(1, 1_000_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20)
        => plans.ListAsync(page, pageSize, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PlanDetails>> Get(int id, CancellationToken cancellationToken)
        => await plans.FindAsync(id, cancellationToken) is { } plan ? PlanDetails.From(plan) : NotFound();

    /// <summary>Queues a plan. Read it again until its status is Completed.</summary>
    [HttpPost]
    [ProducesResponseType<PlanDetails>(StatusCodes.Status202Accepted)]
    public async Task<ActionResult<PlanDetails>> Create(CreatePlanRequest request, CancellationToken cancellationToken)
    {
        var plan = await plans.CreateAsync(request, cancellationToken);
        return AcceptedAtAction(nameof(Get), new { id = plan.Id }, PlanDetails.From(plan));
    }

    /// <summary>Cancels a plan that has not finished yet.</summary>
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        if (await queue.CancelAsync(id, cancellationToken))
            return NoContent();

        return await plans.FindAsync(id, cancellationToken) is { } plan
            ? Problem($"The plan is already {plan.Status}.", statusCode: StatusCodes.Status409Conflict)
            : NotFound();
    }

    /// <summary>The cutting plan of one sheet as an SVG drawing. Sheets are numbered from 1.</summary>
    [HttpGet("{id:int}/sheets/{number:int}")]
    [Produces("image/svg+xml")]
    public async Task<IActionResult> Drawing(int id, int number, CancellationToken cancellationToken)
    {
        var plan = await plans.FindAsync(id, cancellationToken);
        if (plan?.Result?.Sheets is not { } sheets || number < 1 || number > sheets.Count)
            return NotFound();

        var sheet = sheets[number - 1];
        return Content(SheetDrawing.ToSvg(sheet, $"{plan.Name}, sheet {number} of {sheets.Count}, {sheet.Material}"), "image/svg+xml");
    }
}
