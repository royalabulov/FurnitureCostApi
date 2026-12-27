using FluentValidation;
using FurnitureCostApi.Contracts;

namespace FurnitureCostApi.Validators;

/// <summary>Checks the request on its own. PlanService checks it against the saved materials.</summary>
public class CreatePlanRequestValidator : AbstractValidator<CreatePlanRequest>
{
    public CreatePlanRequestValidator()
    {
        RuleFor(p => p.Name).ValidName();
        RuleFor(p => p.MarkupPercent).InclusiveBetween(0, 1_000);
        RuleFor(p => p.LabourHours).InclusiveBetween(0, 10_000);
        RuleFor(p => p.LabourRate).InclusiveBetween(0, 10_000);
        RuleFor(p => p.KerfMm).InclusiveBetween(0, 20);
        RuleFor(p => p.TrimMm).InclusiveBetween(0, 100);

        RuleFor(p => p.Parts).NotEmpty().When(p => p.Cabinets is null or []).WithMessage("Add at least one cabinet or part.");
        RuleFor(p => p.Parts).Must(parts => parts is not { Count: > 500 }).WithMessage("A plan can have at most 500 different parts.");
        RuleForEach(p => p.Parts).NotNull().ChildRules(part =>
        {
            part.RuleFor(p => p.Name).ValidName();
            part.RuleFor(p => p.WidthMm).GreaterThan(0);
            part.RuleFor(p => p.LengthMm).GreaterThan(0);
            part.RuleFor(p => p.Quantity).InclusiveBetween(1, 2_000);
            part.RuleFor(p => p.EdgedWidthSides).InclusiveBetween(0, 2);
            part.RuleFor(p => p.EdgedLengthSides).InclusiveBetween(0, 2);
        });

        RuleFor(p => p.Cabinets).Must(cabinets => cabinets is not { Count: > 50 }).WithMessage("A plan can have at most 50 different cabinets.");
        RuleForEach(p => p.Cabinets).NotNull().ChildRules(cabinet =>
        {
            cabinet.RuleFor(c => c.Name).ValidName();
            cabinet.RuleFor(c => c.WidthMm).InclusiveBetween(1, 10_000);
            cabinet.RuleFor(c => c.HeightMm).InclusiveBetween(1, 10_000);
            cabinet.RuleFor(c => c.DepthMm).InclusiveBetween(1, 10_000);
            cabinet.RuleFor(c => c.Shelves).InclusiveBetween(0, 20);
            cabinet.RuleFor(c => c.Doors).InclusiveBetween(0, 6);
            cabinet.RuleFor(c => c.Quantity).InclusiveBetween(1, 100);
        });

        RuleFor(p => p.Hardware).Must(hardware => hardware is not { Count: > 500 }).WithMessage("A plan can have at most 500 kinds of hardware.");
        RuleForEach(p => p.Hardware).NotNull().ChildRules(item => item.RuleFor(h => h.Quantity).InclusiveBetween(1, 100_000));
    }
}
