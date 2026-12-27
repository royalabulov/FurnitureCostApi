using FluentValidation;
using FurnitureCostApi.Contracts;
using FurnitureCostApi.Models;

namespace FurnitureCostApi.Validators;

public class MaterialRequestValidator : AbstractValidator<MaterialRequest>
{
    public MaterialRequestValidator()
    {
        RuleFor(m => m.Name).NotEmpty().MaximumLength(100);
        RuleFor(m => m.Price).GreaterThan(0).LessThanOrEqualTo(1_000_000);

        When(m => m.Type == MaterialType.Sheet, () =>
        {
            RuleFor(m => m.SheetWidthMm).NotNull().InclusiveBetween(1, 10_000);
            RuleFor(m => m.SheetLengthMm).NotNull().InclusiveBetween(1, 10_000);
        }).Otherwise(() =>
        {
            RuleFor(m => m.SheetWidthMm).Null();
            RuleFor(m => m.SheetLengthMm).Null();
        });
    }
}
