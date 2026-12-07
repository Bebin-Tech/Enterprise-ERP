using FluentValidation;

namespace BebinEnterprise.Application.Contracts;

public sealed record ReadinessOptions(int TimeoutSeconds = 5);

public sealed class ReadinessOptionsValidator : AbstractValidator<ReadinessOptions>
{
    public ReadinessOptionsValidator() => RuleFor(options => options.TimeoutSeconds).InclusiveBetween(1, 15);
}
