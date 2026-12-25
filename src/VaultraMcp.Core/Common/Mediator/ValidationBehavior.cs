using System.Reflection;
using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace VaultraMcp.Core.Common.Mediator;

public sealed class ValidationBehavior<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validators) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private static readonly MethodInfo? ResultFailureMethod = ResolveResultFailureMethod();

    public async Task<TResponse> HandleAsync(
        TRequest request,
        Func<CancellationToken, Task<TResponse>> next,
        CancellationToken ct)
    {
        var validatorArray = validators as IValidator<TRequest>[] ?? validators.ToArray();
        if (validatorArray.Length == 0)
        {
            return await next(ct).ConfigureAwait(false);
        }

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(validatorArray.Select(v => v.ValidateAsync(context, ct))).ConfigureAwait(false);
        var failures = results
            .SelectMany(r => r.Errors)
            .Where(e => e is not null)
            .ToArray();

        if (failures.Length == 0)
        {
            return await next(ct).ConfigureAwait(false);
        }

        var errorMap = failures
            .GroupBy(f => string.IsNullOrWhiteSpace(f.PropertyName) ? "_" : f.PropertyName)
            .ToDictionary(
                g => g.Key,
                g => g.Select(f => f.ErrorMessage).Distinct().ToArray(),
                StringComparer.Ordinal);

        var summary = string.Join("; ", failures.Select(f => f.ErrorMessage).Distinct());
        var appError = new AppError(
            VaultraConstants.ErrorCodes.ValidationFailed,
            summary,
            StatusCodes.Status400BadRequest,
            errorMap);

        if (ResultFailureMethod is not null)
        {
            return (TResponse)ResultFailureMethod.Invoke(null, [appError])!;
        }

        throw new ValidationException(failures);
    }

    private static MethodInfo? ResolveResultFailureMethod()
    {
        var responseType = typeof(TResponse);
        if (!responseType.IsGenericType || responseType.GetGenericTypeDefinition() != typeof(Result<>))
        {
            return null;
        }

        return responseType.GetMethod(
            nameof(Result<object>.Failure),
            BindingFlags.Public | BindingFlags.Static,
            [typeof(AppError)]);
    }
}
