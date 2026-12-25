using CloudVault.Application.Folders.DTOs;
using CloudVault.Domain.Common;
using FluentValidation;

namespace CloudVault.Application.Folders.Validators;

public sealed class CreateFolderRequestValidator : AbstractValidator<CreateFolderRequest>
{
    public CreateFolderRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Folder name is required.")
            .MaximumLength(DomainConstants.MaxFolderNameLength);
    }
}

public sealed class UpdateFolderRequestValidator : AbstractValidator<UpdateFolderRequest>
{
    public UpdateFolderRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Folder name is required.")
            .MaximumLength(DomainConstants.MaxFolderNameLength);
    }
}
