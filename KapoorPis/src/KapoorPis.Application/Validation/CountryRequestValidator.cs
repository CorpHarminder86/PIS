using FluentValidation;
using KapoorPis.Domain.Masters;

namespace KapoorPis.Application.Validation;

public sealed class CountryRequestValidator : AbstractValidator<CountryRequest>
{
    public CountryRequestValidator()
    {
        RuleFor(x => x.CounCode)
            .NotEmpty().WithMessage("Country code is required.")
            .MaximumLength(10);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Country name is required.")
            .MaximumLength(100);

        RuleFor(x => x.Nationality)
            .MaximumLength(100);
    }
}
