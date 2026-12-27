using FluentValidation;
using FurnitureCostApi.Contracts;
using FurnitureCostApi.Models;

namespace FurnitureCostApi.Validators;

public class MaterialRequestValidator : AbstractValidator<MaterialRequest>
{
    public MaterialRequestValidator()
    {
        RuleFor(m => m.Name).ValidName();
        RuleFor(m => m.Price).GreaterThan(0).LessThanOrEqualTo(1_000_000);

        When(m => m.Type == MaterialType.Sheet, () =>
        {
            RuleFor(m => m.SheetWidthMm).NotNull().InclusiveBetween(1, 10_000);
            RuleFor(m => m.SheetLengthMm).NotNull().InclusiveBetween(1, 10_000);
            RuleFor(m => m.ThicknessMm).NotNull().InclusiveBetween(1, 100);
        }).Otherwise(() =>
        {
            RuleFor(m => m.SheetWidthMm).Null();
            RuleFor(m => m.SheetLengthMm).Null();
            RuleFor(m => m.ThicknessMm).Null();
            RuleFor(m => m.HasGrain).Equal(false).WithMessage("Only sheets can have a grain.");
        });
    }
}
