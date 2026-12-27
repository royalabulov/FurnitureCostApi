using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;

namespace FurnitureCostApi.Validators;

/// <summary>Turns a ValidationException into a 400 response that lists the errors by field.</summary>
public class ValidationExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ValidationException validation)
            return false;

        var errors = validation.Errors
            .GroupBy(error => error.PropertyName)
            .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray());

        await Results.ValidationProblem(errors).ExecuteAsync(context);
        return true;
    }
}
