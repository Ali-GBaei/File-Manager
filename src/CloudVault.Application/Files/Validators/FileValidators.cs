using CloudVault.Application.Files.DTOs;
using CloudVault.Domain.Common;
using FluentValidation;

namespace CloudVault.Application.Files.Validators;

public sealed class RenameFileRequestValidator : AbstractValidator<RenameFileRequest>
{
    public RenameFileRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("File name is required.")
            .MaximumLength(DomainConstants.MaxFileNameLength);
    }
}

public sealed class CopyFileRequestValidator : AbstractValidator<CopyFileRequest>
{
    public CopyFileRequestValidator()
    {
        RuleFor(x => x.NewName)
            .MaximumLength(DomainConstants.MaxFileNameLength)
            .When(x => x.NewName is not null);
    }
}

public sealed class FileListQueryValidator : AbstractValidator<FileListQuery>
{
    private static readonly string[] AllowedSortFields = ["name", "size", "createdAt", "updatedAt"];

    public FileListQueryValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100);

        RuleFor(x => x.SortBy)
            .Must(s => AllowedSortFields.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage("SortBy must be one of: name, size, createdAt, updatedAt.");

        RuleFor(x => x.Search)
            .MaximumLength(200)
            .When(x => x.Search is not null);
    }
}
