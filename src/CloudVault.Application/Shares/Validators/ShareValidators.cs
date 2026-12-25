using CloudVault.Application.Shares.DTOs;
using FluentValidation;

namespace CloudVault.Application.Shares.Validators;

public sealed class CreateShareRequestValidator : AbstractValidator<CreateShareRequest>
{
    public CreateShareRequestValidator()
    {
        RuleFor(x => x.FileItemId)
            .NotEmpty().WithMessage("FileItemId is required.");

        RuleFor(x => x.Password)
            .MinimumLength(4).WithMessage("Share password must be at least 4 characters.")
            .MaximumLength(128)
            .When(x => !string.IsNullOrEmpty(x.Password));

        RuleFor(x => x.MaxAccessCount)
            .GreaterThan(0).WithMessage("MaxAccessCount must be greater than zero.")
            .When(x => x.MaxAccessCount.HasValue);

        RuleFor(x => x.Permission)
            .IsInEnum();
    }
}
