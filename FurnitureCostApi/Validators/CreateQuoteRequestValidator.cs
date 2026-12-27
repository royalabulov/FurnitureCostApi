using FluentValidation;
using FurnitureCostApi.Contracts;

namespace FurnitureCostApi.Validators;

/// <summary>Checks the request on its own. QuoteService checks it against the saved materials.</summary>
public class CreateQuoteRequestValidator : AbstractValidator<CreateQuoteRequest>
{
    public CreateQuoteRequestValidator()
    {
        RuleFor(q => q.ProductName).NotEmpty().MaximumLength(100);
        RuleFor(q => q.WastePercent).InclusiveBetween(0, 100);
        RuleFor(q => q.MarkupPercent).InclusiveBetween(0, 1_000);
        RuleFor(q => q.LabourHours).InclusiveBetween(0, 10_000);
        RuleFor(q => q.LabourRate).InclusiveBetween(0, 10_000);

        RuleFor(q => q.Parts).NotEmpty().Must(parts => parts.Count <= 500).WithMessage("A quote can have at most 500 parts.");
        RuleForEach(q => q.Parts).NotNull().ChildRules(part =>
        {
            part.RuleFor(p => p.Name).NotEmpty().MaximumLength(100);
            part.RuleFor(p => p.WidthMm).GreaterThan(0);
            part.RuleFor(p => p.LengthMm).GreaterThan(0);
            part.RuleFor(p => p.Quantity).InclusiveBetween(1, 10_000);
            part.RuleFor(p => p.EdgedWidthSides).InclusiveBetween(0, 2);
            part.RuleFor(p => p.EdgedLengthSides).InclusiveBetween(0, 2);
        });

        RuleForEach(q => q.Hardware).NotNull().ChildRules(item => item.RuleFor(h => h.Quantity).InclusiveBetween(1, 100_000));

        RuleFor(q => q.EdgeBandMaterialId).NotNull()
            .When(q => q.Parts.Any(part => part is { EdgedWidthSides: > 0 } or { EdgedLengthSides: > 0 }))
            .WithMessage("Choose an edge band material, because some parts have edged sides.");
    }
}
